namespace SolarEditor;

// Everything in a trial belongs to that run. In particular no synthetic panel,
// battery ID, changed thermostat, breaker trip or playback time is saved.
sealed record TrialChange(int BatteryId=0,int Batteries=0,int FeedId=0,int Panels=0,
    int AirId=0,int TargetF=0,bool IgnoreTimers=false,int TimerId=0,int StartMinute=0)
{
    internal PowerBoard Prepare(PowerBoard board)
    {
        if(Batteries is <0 or >12 || Panels is <0 or >24)
            throw new ArgumentException("Choose up to 12 batteries or 24 panels.");
        if(AirId!=0)
        {
            var unit=board.Part(AirId);
            var target=AirControl.For(unit) with {TargetF=TargetF};
            if(!target.Valid(unit) || target.Mode==AirMode.Fan || !unit.On)
                throw new ArgumentException("Choose a running cooling or heating unit.");
            board=board.Replace(unit with {Climate=target});
        }
        if(TimerId!=0)
        {
            var load=board.Part(TimerId);
            if(!load.On || load.Schedule==null || IgnoreTimers)
                throw new ArgumentException("Choose a switched-on appliance with a schedule.");
            board=board.Replace(load with {Schedule=load.Schedule.ShiftTo(StartMinute)});
        }
        if(IgnoreTimers)
            board=board with {Parts=board.Parts.Select(p=>p with {Schedule=null}).ToArray()};
        return board;
    }
}

record TrialBank(int Pack,int Inverter,int Count,float Kwh);
record TrialString(int Feed,int Inverter,int Count,double Volts,float ExtraVolts,double Minimum,double Limit);
record TrialOptions(TrialBank[] Banks,TrialString[] Strings);

static partial class EnergySimulation
{
    // Offer changes only on banks and strings found by the actual cable solver.
    internal static TrialOptions Options(Project site,PowerBoard board)
    {
        List<TrialString> strings=[];
        var groups=Resolve(site,board,[],extensions:strings);
        TrialBank[] banks=groups.SelectMany(g=>g.Packs.GroupBy(p=>board.Part(p.Id).Model)
            .Select(ps=>new TrialBank(ps.First().Id,g.Inverter.Id,ps.Count(),(float)(ps.First().Capacity/1000)))).ToArray();
        return new(banks,strings.ToArray());
    }
}

readonly record struct PowerGap(double From,double To,string Why)
{
    public double Seconds=>To-From;
}

// Observe the same substeps as the live meter. Count overlapping interruptions
// once, and count only the unmet fraction when a pack runs dry mid-step.
sealed class TestProbe(TrialChange change,double origin)
{
    public readonly TrialChange Change=change;
    public readonly List<PowerGap> Gaps=[];
    public Dictionary<int,Power> Light=[];
    public bool Requested;
    double start,dt,fraction;
    string? reason,open;
    public void CheckRoutes(BoardPart[] disconnected,bool anyLoad,bool elapsed)
    {
        if(elapsed && anyLoad)Requested=true;
        open=disconnected.Length==0?null:$"#{disconnected[0].Id} has no closed AC path. Use Trace power.";
    }
    public void BeginTick(double at,double duration)
    {
        start=at-origin;dt=duration;reason=open;fraction=open==null?1:0;
    }
    public void BranchTrip(int device)
    {
        if(fraction<=0)return;
        reason=$"House branch tripped at load #{device}.";fraction=0;
    }
    public void Interrupted(int id,SupplyFailure failure,double served=0)
    {
        if(fraction<=served)return;
        fraction=served;
        reason=failure.Fault switch {
            SupplyFault.Overload=>$"Inverter #{id} exceeded its total or leg limit.",
            SupplyFault.BranchOverload=>$"AC breaker #{failure.Breaker} overloaded.",
            SupplyFault.BatteryLimit=>$"Battery power limit at inverter #{id}.",
            SupplyFault.NoBank=>$"No active battery on inverter #{id}.",
            _=>$"Battery depleted at inverter #{id}."
        };
    }
    public void EndTick()
    {
        if(reason==null || fraction>=1 || dt<=0)return;
        var gap=new PowerGap(start+dt*fraction,start+dt,reason);
        if(Gaps.Count>0 && Math.Abs(Gaps[^1].To-gap.From)<1e-6 && Gaps[^1].Why==gap.Why)
            Gaps[^1]=Gaps[^1] with {To=gap.To};
        else Gaps.Add(gap);
    }
}

record DayPoint(double Second,DateTime Clock,bool Dark,double StoredWh,double CapacityWh,
    double SolarW,double DeliveredW,double RequestedW,double BatteryW,double? TemperatureF)
{
    public double Charge=>CapacityWh>0?StoredWh/CapacityWh:0;
}

sealed record DayResult(DayPoint[] Points,PowerGap[] Gaps,bool Requested,double SolarWh,
    double UsedWh,double RequestedWh,int Dawn,int Dusk,int RoomId,string[] Notes,Sky Sky,double Origin)
{
    public double InterruptedSeconds=>Gaps.Sum(g=>g.Seconds);
    public DayPoint? Sunrise=>Dawn<0?null:Points[Dawn];
    public string Verdict=>!Requested?"No appliances requested power":Gaps.Length>0?
        $"First gap at {At(Gaps[0].From):HH:mm}":"All scheduled demand met";
    // Convert elapsed seconds directly. Interpolating wall-clock labels across
    // a daylight saving boundary can move a gap by an entire hour.
    public DateTime At(double offset)=>ApplianceSchedule.ClockAt(Sky,Origin+offset);
    public int Index(double offset)
    {
        int low=0,high=Points.Length-1;
        while(low<high)
        {
            int mid=(low+high)/2;
            if(Points[mid].Second<offset)low=mid+1;
            else high=mid;
        }
        return low;
    }
}
record DayComparison(DayResult A,DayResult B,Sky Start);

static class DayTest
{
    const int Interval=300,Day=86400;
    public static Sky StartSky(Sky sun,double elapsed)
    {
        if(sun.Mode==Mode.Location)return EnergySimulation.SkyAt(sun,elapsed);
        var local=ApplianceSchedule.ClockAt(sun,elapsed);
        return sun.Mode==Mode.Weather?sun:sun with {Local=local};
    }

    public static DayComparison Compare(Project site,PowerBoard board,TrialChange a,TrialChange b,
        CancellationToken token=default,IProgress<int>? progress=null)
    {
        token.ThrowIfCancellationRequested();
        var sun=site.Sun;
        if(sun.Local==default)sun=sun with {Local=sun.Time};
        // Geometry and site sunlight are identical on both sides. Cache one
        // sample at a time even for very large sites.
        var project=new Project {Sun=sun,Roofs=site.Roofs,Units=site.Units,Cables=site.Cables};
        var scene=Solar.Prepare(project,token);
        double origin=board.Energy?.Seconds??0;
        var options=EnergySimulation.Options(project,board);
        int room=a.AirId!=0?a.AirId:b.AirId!=0?b.AirId:board.Parts
            .Where(AirControl.Supports).OrderByDescending(d=>d.On).ThenByDescending(d=>d.Model==SplitAir.Id)
            .FirstOrDefault()?.Id??0;
        var left=new Run(board,a,options,room);
        var right=new Run(board,b,options,room);
        int dawn=-1,dusk=-1;
        Sky At(double s)=>EnergySimulation.SkyAt(sun,origin+s);
        bool Dark(double s)=>At(s).At().Sun.Y<=0;
        bool dark=Dark(0);
        var start=StartSky(sun,origin);
        Dictionary<int,Power>? fixedLight=null;
        double prev=0;
        void Sample(double t,bool night)
        {
            token.ThrowIfCancellationRequested();
            double mid=(prev+t)*.5;
            var light=fixedLight??scene.Estimate(At(mid),token);
            if(sun.Mode!=Mode.Location)fixedLight=light;
            var local=ApplianceSchedule.ClockAt(sun,origin+t);
            left.Step(project,light,prev,t,night,local);
            right.Step(project,light,prev,t,night,local);
            prev=t;
        }
        Sample(0,dark);
        for(int t=Interval;t<=Day;t+=Interval)
        {
            bool endDark=Dark(t);
            if(endDark!=dark)
            {
                // Add a point at the local horizon crossing, including inside
                // an interval. Never substitute a fixed 6 am for sunrise.
                double lo=t-Interval,hi=t;
                while(hi-lo>.25)
                {
                    double mid=(lo+hi)*.5;
                    if(Dark(mid)==dark)lo=mid;else hi=mid;
                }
                if(dark && dawn<0)dawn=left.Points.Count;
                if(!dark && dusk<0)dusk=left.Points.Count;
                if(hi<t-.01)Sample(hi,endDark);
                dark=endDark;
            }
            Sample(t,dark);
            if(t%(Interval*8)==0)progress?.Report(t*100/Day);
        }
        return new(left.Finish(dawn,dusk,sun,origin),right.Finish(dawn,dusk,sun,origin),start);
    }

    sealed class Run
    {
        internal readonly List<DayPoint> Points=[];
        readonly TestProbe probe;
        readonly int room;
        readonly HashSet<string> notes=[];
        PowerBoard trial;
        double used,produced,demand;
        public Run(PowerBoard board,TrialChange change,TrialOptions options,int air)
        {
            trial=change.Prepare(board);
            room=change.AirId!=0?change.AirId:air;
            probe=new(change,board.Energy?.Seconds??0);
            if(change.Batteries>0 && !options.Banks.Any(p=>p.Pack==change.BatteryId))
                throw new ArgumentException("Select an active bank for the added batteries.");
            if(change.Panels>0 && !options.Strings.Any(p=>p.Feed==change.FeedId))
                throw new ArgumentException("Select a wired PV string within the inverter window.");
        }
        public void Step(Project site,Dictionary<int,Power> light,double from,double to,bool dark,DateTime local)
        {
            probe.Light=light;
            var m=EnergySimulation.Run(site,trial,to-from,probe);
            trial=trial with {Energy=m.State};
            double hours=(to-from)/3600;
            used+=m.LoadW*hours;produced+=m.SolarW*hours;demand+=m.DemandW*hours;
            Points.Add(new(to,local,dark,m.StoredWh,m.CapacityWh,m.SolarW,m.LoadW,m.DemandW,m.BatteryW,
                room==0?null:m.State.Room(trial.Part(room)).TemperatureF));
            foreach(var note in m.Notes)
                if(note.Contains("Vmp outside") || note.Contains("No active solar") ||
                    note.Contains("needs a connected") || note.Contains("Switch on a supported") ||
                    note.Contains("clipping") || note.Contains("no off-grid"))notes.Add(note);
        }
        public DayResult Finish(int dawn,int dusk,Sky sky,double origin)=>new(Points.ToArray(),probe.Gaps.ToArray(),
            probe.Requested,produced,used,demand,dawn,dusk,room,notes.ToArray(),sky,origin);
    }
}
