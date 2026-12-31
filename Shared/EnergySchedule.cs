namespace SolarEditor;

static partial class EnergySimulation
{
    // Run the usual solver on temporary switch states. This keeps breaker,
    // room, charger and BMS behavior identical in the preview and live board.
    internal static EnergyReading Run(Project site,PowerBoard board,double seconds,TestProbe? probe)
    {
        if(!double.IsFinite(seconds) || seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        var timed=board.Parts.Where(p=>p.On && p.Schedule!=null).ToArray();
        if(timed.Length==0)return StepCore(site,board,seconds,probe);

        double start=board.Energy?.Seconds??0;
        var live=board;
        EnergyReading Measure(double at,double duration)
        {
            var local=ApplianceSchedule.ClockAt(site.Sun,start+at).AddTicks(1);
            var off=timed.Where(p=>!p.Schedule!.Includes(local)).Select(p=>p.Id).ToHashSet();
            var active=off.Count==0?live:live with {
                Parts=live.Parts.Select(p=>off.Contains(p.Id)?p with {On=false}:p).ToArray()};
            return StepCore(site,active,duration,probe) with {TimerOff=off};
        }

        // Most frames do not cross an edge. Only combine meters if necessary.
        using var changes=ApplianceSchedule.Boundaries(site.Sun,timed,start,seconds).GetEnumerator();
        if(!changes.MoveNext())return Measure(0,seconds);

        double at=0,solar=0,bank=0,ac=0,requested=0,grid=0;
        Dictionary<int,float> devices=[],inverters=[],imports=[];
        HashSet<string> notes=[];
        EnergyReading m;
        bool more=true;
        do
        {
            var end=more?changes.Current:seconds;
            double dt=end-at;
            m=Measure(at,dt);
            var ratio=(float)(dt/seconds);
            solar+=m.SolarW*ratio;bank+=m.BatteryW*ratio;ac+=m.LoadW*ratio;requested+=m.DemandW*ratio;
            grid+=m.GridW*ratio;
            foreach(var (id,w) in m.GridByInverter)imports[id]=imports.GetValueOrDefault(id)+w*ratio;
            notes.UnionWith(m.Notes);
            foreach(var (id,w) in m.DeviceW)devices[id]=devices.GetValueOrDefault(id)+w*ratio;
            foreach(var (id,w) in m.SolarByInverter)inverters[id]=inverters.GetValueOrDefault(id)+w*ratio;
            live=board with {Energy=m.State};
            at=end;
            if(!more)break;
            // A change at the very end requires a zero-duration sample to
            // return the correct final powered set while retaining Wh totals.
            more=changes.MoveNext();
        }while(true);
        return m with {SolarW=(float)solar,BatteryW=(float)bank,LoadW=(float)ac,DemandW=(float)requested,
            GridW=(float)grid,GridByInverter=imports,Notes=notes.ToArray(),DeviceW=devices,SolarByInverter=inverters};
    }
}
