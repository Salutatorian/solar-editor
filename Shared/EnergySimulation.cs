using System.Text.RegularExpressions;

namespace SolarEditor;

partial record PowerBoard
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Variations {get;init;}
}

// Steady-state energy balance. Grid import is opt-in. No export, protection design,
// surge timing, cable ampacity, equipment thermal limits or battery chemistry is inferred.
static partial class EnergySimulation
{
    // EG4 6000XP manual pp. 4–5, 12kPV specification pp. 2–3, 18kPV manual
    // pp. 3–4 (see InverterCatalog). Off-grid simulation uses fixed efficiencies
    // and rounded idle watts. It does not reproduce proprietary control curves.
    record Profile(double Ac,double Input,double Leg,double MaxPv,double TrackerW,double[] Amps,
        double TotalAmps,double Low,double High,double ChargeA,double DischargeA,double Idle);
    static readonly Profile Xp=new(6000,9000,3000,8000,4000,[17,17],34,120,385,125,140,50);
    static readonly Profile Twelve=new(8000,8000,4000,12000,12000,[25,25],41.6,120,500,167,167,55);
    static readonly Profile Eighteen=new(12000,12000,8000,18000,18000,[25,15,15],55,140,500,250,250,70);
    const double Conversion=.93,Tracking=.99;
    static readonly Regex rating=new(@"(\d+(?:\.\d+)?)\s*(kWh|V|A)\b",RegexOptions.CultureInvariant);
    static double Number(BoardPart p,string unit)
    {
        foreach(Match m in rating.Matches(p.Spec.Specs))
            if(m.Groups[2].Value==unit)return double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);
        return 0;
    }
    public static float CapacityWh(BoardPart battery)=>battery.Spec.Kind==DeviceKind.Battery?
        (float)(1000*Number(battery,"kWh")):0;

    // Vmp values are stored as floats. Use the same resolution for the
    // what-if preview and the actual tracker window, including exact edges.
    internal static double TrackerVoltage(double volts)=>Math.Round(volts,4);

    public static Sky SkyAt(Sky sky,double seconds)
    {
        if(!sky.Moving)return sky;
        if(sky.Mode==Mode.Weather)sky=sky with {Mode=Mode.Location};
        if(seconds==0)return sky;
        // Advance absolute time once, even through a daylight-saving fold or gap.
        var utc=sky.Time.AddHours(-sky.Offset).AddSeconds(seconds);
        var local=sky.AtUtc(utc);
        return local with {Local=DateTime.SpecifyKind(utc.AddHours(local.Offset),DateTimeKind.Unspecified)};
    }

    // AC conductors form independent nets. DC follows the actual paired
    // connections so a return on the wrong input cannot complete a string.
    sealed class Circuit
    {
        readonly Dictionary<Jack,List<Jack>> edges=[];
        readonly Dictionary<Jack,HashSet<Jack>> nets=[];
        public readonly Dictionary<Jack,Jack> Mate=[];
        public readonly HashSet<Jack> Loose=[];
        public readonly Dictionary<int,BoardPart> Parts;
        public Circuit(PowerBoard b)
        {
            Parts=b.Parts.ToDictionary(p=>p.Id);
            void Link(Jack a,Jack z)
            {
                if(!edges.TryGetValue(a,out var left))edges[a]=left=[];
                if(!edges.TryGetValue(z,out var right))edges[z]=right=[];
                left.Add(z);right.Add(a);
            }
            foreach(var wire in b.Wires)
                if(wire.To is Jack target)
                {
                    Link(wire.From,target);Mate[wire.From]=target;Mate[target]=wire.From;
                }
                else Loose.Add(wire.From);
            foreach(var p in b.Parts)
            {
                var s=p.Spec;
                if(s.Kind==DeviceKind.Breaker && p.On && p.BreakerRole()=="AC")
                    foreach(var name in s.Ports.Where(n=>n.Contains(" IN ")))
                    {
                        var paired=name.Replace(" IN "," OUT ");
                        if(s.Ports.Contains(paired))Link(new(p.Id,name),new(p.Id,paired));
                    }
            }
        }
        // Follow one polarity at a time through external parallel battery studs.
        // Record only breakers actually crossed on the way to each pack.
        Dictionary<int,int[]> BatteryPaths(Jack input,Dictionary<(int Id,char Sign),Jack>? batteryParents)
        {
            char sign=input.Name[^1];
            Dictionary<int,int[]> paths=[];
            Queue<(Jack Input,int[] Via)> queue=new();
            HashSet<Jack> visited=[];
            queue.Enqueue((input,[]));
            while(queue.TryDequeue(out var run))
            {
                if(!visited.Add(run.Input) || !Mate.TryGetValue(run.Input,out var peer) ||
                    !peer.Name.EndsWith(sign))continue;
                var p=Parts[peer.Device];
                if(p.Spec.Kind==DeviceKind.Battery && peer.Name.StartsWith("BAT"))
                {
                    if(!paths.TryAdd(p.Id,run.Via))continue;
                    if(batteryParents!=null)batteryParents[(p.Id,sign)]=run.Input;
                    foreach(var port in p.Spec.Ports)
                        if(port!=peer.Name && port.StartsWith("BAT") && port.EndsWith(sign))
                            queue.Enqueue((new(p.Id,port),run.Via));
                }
                else if(p.On && p.OffMask==0 && p.BreakerRole()=="Battery" && peer.Name=="DC OUT "+sign)
                {
                    if(batteryParents!=null)batteryParents[(p.Id,sign)]=run.Input;
                    queue.Enqueue((new(p.Id,"DC IN "+sign),[..run.Via,p.Id]));
                }
            }
            return paths;
        }
        public IEnumerable<(BoardPart Battery,int[] Via)> Bank(int inverter,string port,
            Dictionary<(int Id,char Sign),Jack>? batteryParents=null)
        {
            var pos=BatteryPaths(new(inverter,port),batteryParents);
            var neg=BatteryPaths(new(inverter,port[..^1]+"-"),batteryParents);
            bool TwoPole(int id)=>Parts[id].Spec.Ports.Contains("DC IN -");
            foreach(var (id,a) in pos)
            {
                if(!neg.TryGetValue(id,out var b))continue;
                // A single positive disconnect permits a direct return. A
                // two-pole model must carry the same circuit through both poles.
                if(!a.Where(TwoPole).SequenceEqual(b.Where(TwoPole)))continue;
                yield return (Parts[id],a.Union(b).ToArray());
            }
        }
        public IEnumerable<(BoardPart Feed,int[] Via)> Strings(int inverter,string port)
        {
            Stack<(Jack Pos,Jack Neg,int[] Via)> todo=new();
            HashSet<(Jack,Jack)> visited=[];
            todo.Push((new(inverter,port),new(inverter,port[..^1]+"-"),[]));
            while(todo.TryPop(out var run))
            {
                if(!visited.Add((run.Pos,run.Neg)) || !Mate.TryGetValue(run.Pos,out var a) ||
                    !Mate.TryGetValue(run.Neg,out var b))continue;
                var p=Parts[a.Device];
                if(p.Model=="string" && a.Name=="PV+" && b==new Jack(p.Id,"PV-"))
                {
                    yield return (p,run.Via);
                    continue;
                }
                if(a.Name!="DC OUT +")continue;
                if(p.BreakerRole()=="PV" && p.On && !p.Spec.Ports.Contains("DC OUT -"))
                {
                    todo.Push((new(p.Id,"DC IN +"),run.Neg,[..run.Via,p.Id]));
                    continue;
                }
                if(b!=new Jack(p.Id,"DC OUT -"))continue;
                int[] via=[..run.Via,p.Id];
                if(p.BreakerRole()=="PV" && p.On)
                    todo.Push((new(p.Id,"DC IN +"),new(p.Id,"DC IN -"),via));
                else if(p.Spec.Style=="combiner" || p.Spec.Style=="pv-box" && p.On)
                    foreach(string pin in p.Spec.Ports.Where(s=>s.StartsWith("PV") && s.EndsWith('+')))
                        todo.Push((new(p.Id,pin),new(p.Id,pin[..^1]+"-"),via));
            }
        }
        public HashSet<Jack> Net(int id,string name)
        {
            Jack root=new(id,name);
            if(nets.TryGetValue(root,out var known))return known;
            HashSet<Jack> found=[root];Queue<Jack> todo=new();todo.Enqueue(root);
            while(todo.TryDequeue(out var a))
            {
                nets[a]=found;
                if(edges.TryGetValue(a,out var peers))
                    foreach(var peer in peers)if(found.Add(peer))todo.Enqueue(peer);
            }
            return found;
        }
        public IEnumerable<int> DataChain(int inverter)
        {
            var next=new Jack(inverter,"BMS");HashSet<int> visited=[];
            while(Mate.TryGetValue(next,out var peer) && peer.Name=="BMS IN" && visited.Add(peer.Device))
            {
                var pack=Parts[peer.Device];
                if(pack.Spec.Kind!=DeviceKind.Battery || !pack.On)yield break;
                yield return pack.Id;
                next=new(peer.Device,"BMS OUT");
            }
        }
    }

    record Pack(int Id,double Capacity,double ChargeW,double DischargeW,int[] Switches);
    // Continuous simulation ceilings from the product sheets linked in
    // POWER.md. Use nominal voltage for ratings stated in amps. Do not
    // substitute peak or time-limited ratings for continuous operation.
    internal static (double Charge,double Discharge) PackLimits(BoardPart pack)
    {
        double both=pack.Model switch {
            "eg4-ll-48" or "eg4-lp4-48-v2" or "eg4-lp4-48-v2-auto" or "eg4-wall-100-in"
                or "victron-ng-512-100" or "deye-rw-g106"=>5120,
            "eg4-wall-280-aw"=>140*51.2,
            "pylontech-us5000"=>100*48,
            "pylontech-us3000c"=>37*48, // recommended, higher ratings are short bursts
            "deye-rw-f16"=>160*51.2,
            _=>0
        };
        return pack.Model is "eg4-wall-314-aw" or "eg4-wall-314-in"?(8000,10200):(both,both);
    }
    record ArrayFeed(int Id,Unit[] Panels,double Volts,int Tracker,int[] Route);
    // Phase 0 is a balanced line-to-line load. Track the actual poles a
    // breaker carries, including the return path for unbalanced 120 V loads.
    record Branch(int Id,bool L1,bool L2,bool N,double Amps);
    record Load(int Id,double Nominal,int Phase,int[] Route,Branch[] Breakers)
    {
        public double Watts {get;set;}=Nominal;
        public AirRoom? Room {get;set;}
        public bool Isolated {get;set;}
        public double L1=>Phase==0?Watts/2:Phase==1?Watts:0;
        public double L2=>Phase==0?Watts/2:Phase==2?Watts:0;
        public double Through(Branch b)=>(b.L1?L1:0)+(b.L2?L2:0);
    }
    sealed class Island(BoardPart inverter,Profile spec)
    {
        public readonly BoardPart Inverter=inverter;
        public readonly Profile Limits=spec;
        public readonly List<Pack> Packs=[];
        public readonly List<ArrayFeed> Arrays=[];
        public readonly List<Load> Loads=[];
        public readonly List<int> Communicating=[];
        public bool DataSupported=true;
        public InverterPolicy Policy=InverterPolicy.For(inverter);
        public GridPath? Grid;
        public InverterCycle Cycle;
        public BatteryDispatch Controller=null!;
        // Topology is fixed over a solver call. Reuse it across clock ticks.
        public (int Id,double Rating,(Branch Branch,Load Load)[] Paths)[]? Branches;
        public TrackerSample[]? Trackers;
        public readonly Dictionary<ArrayFeed,double> Available=[];
        public double Potential;
    }

    static SupplyFailure Overload(Island island)
    {
        var limits=island.Limits;
        double watts=0,leg1=0,leg2=0;
        foreach(var d in island.Loads)
        {
            if(d.Isolated)continue;
            watts+=d.Watts;leg1+=d.L1;leg2+=d.L2;
        }
        if(watts>limits.Ac || leg1>limits.Leg || leg2>limits.Leg)
            return new(SupplyFault.Overload);
        island.Branches??=island.Loads.SelectMany(d=>d.Breakers.Select(b=>(b,d)))
            .GroupBy(p=>p.b.Id).Select(g=>(g.Key,g.First().b.Amps,g.ToArray())).ToArray();
        foreach(var (id,ratingA,paths) in island.Branches)
        {
            if(ratingA<=0)continue;
            // Fixed unity power factor. The two line currents oppose on N.
            double l1=0,l2=0,n=0;
            foreach(var (b,d) in paths)
            {
                if(d.Isolated)continue;
                if(b.L1)l1+=d.L1;
                if(b.L2)l2+=d.L2;
                if(b.N)n+=d.L1-d.L2;
            }
            if(Math.Max(Math.Abs(n),Math.Max(l1,l2))>ratingA*120)return new(SupplyFault.BranchOverload,id);
        }
        return default;
    }

    static IEnumerable<Load> Receivers(Circuit c,BoardPart inverter)
    {
        bool IsSource(Jack j)=>j.Device==inverter.Id &&
            (j.Name.StartsWith("LOAD ") || j.Name.StartsWith("AC OUT "));
        foreach(var box in c.Parts.Values.Where(d=>d.Model is "load" or "ac-load" ||
                    d.Spec.Style=="portable-box" || PlugFit.Hinged(d.Spec) || HousePanel.IsPanel(d)))
        {
            if(!box.On)continue;
            bool service=PlugFit.Service(box.Spec) || HousePanel.IsPanel(box);
            bool split=service || box.Model=="load";
            bool distribution=service || box.Spec.Style is "portable-box" or "metered-box";
            string prefix=distribution?"AC IN ":"";
            var line=c.Net(box.Id,prefix+(split?"L1":"L"));
            var source=line.FirstOrDefault(IsSource);
            if(source.Name==null)continue;
            string leg=source.Name.Split(' ')[^1];
            string group=source.Name[..^leg.Length];
            var neutral=c.Net(box.Id,prefix+"N");
            var earth=c.Net(box.Id,prefix+"PE");
            var other=split?c.Net(box.Id,prefix+"L2"):[];
            if(!neutral.Any(j=>j.Device==inverter.Id && (j.Name=="N" || j.Name==group+"N")) ||
               !earth.Contains(new(inverter.Id,"PE")) ||
               split && (leg!="L1" || !other.Contains(new(inverter.Id,group+"L2"))))continue;
            var breakers=line.Concat(neutral).Concat(other).Select(j=>j.Device).Distinct()
                .Where(id=>c.Parts[id].Spec.Kind==DeviceKind.Breaker)
                .Select(id=>new Branch(id,leg!="L2" && line.Any(j=>j.Device==id),
                    (split?other:line).Any(j=>j.Device==id) && (split || leg=="L2"),
                    neutral.Any(j=>j.Device==id),Number(c.Parts[id],"A"))).ToArray();
            int phase=split?0:leg=="L2"?2:1;
            if(!distribution)
            {
                yield return new(box.Id,RatedLoad(box),phase,[],breakers);
                continue;
            }
            // The meter and extension sockets remain live with no appliance drawing power.
            yield return new(box.Id,0,phase,[],breakers);
            if(HousePanel.IsPanel(box))
            {
                foreach(var load in HouseReceivers(c,box,breakers))yield return load;
                continue;
            }
            for(int i=1;i<=4;i++)
            {
                if((box.OffMask&(1<<(i-1)))!=0)continue;
                // Both service models use regular sockets on opposite legs,
                // a TT-30 on L1, and a line-to-line 14-50 on the fourth socket.
                int outletPhase=service?i switch {2=>2,4=>0,_=>1}:phase;
                var next=new Jack(box.Id,"OUTLET "+i);
                foreach(var load in PlugLoads(c,next,outletPhase,breakers,box.Id))yield return load;
            }
        }
    }

    static List<Island> Resolve(Project project,PowerBoard board,HashSet<string> notes,TrialChange? trial=null,
        List<TrialString>? extensions=null)
    {
        var c=new Circuit(board);
        var incoming=project.Cables.Select(x=>x.Negative).ToHashSet();
        var outgoing=project.Cables.ToDictionary(x=>x.Positive,x=>x.Negative);
        var panels=project.Units.Where(m=>!m.Empty).ToDictionary(m=>m.Id);
        HashSet<int> claimedPacks=[],claimedPv=[],claimedLoads=[];
        List<Island> result=[];
        foreach(var inv in board.Parts.Where(p=>p.Spec.Kind==DeviceKind.Inverter && p.On).OrderBy(p=>p.Id))
        {
            Profile? spec=inv.Model switch {
                "inv-eg4-6000xp"=>Xp,"inv-eg4-12kpv"=>Twelve,"inv-eg4-18kpv"=>Eighteen,_=>null
            };
            if(spec==null)
            {
                notes.Add($"#{inv.Id} has no off-grid performance profile.");continue;
            }
            var island=new Island(inv,spec);result.Add(island);
            if(island.Policy.Grid!=GridMode.Off)island.Grid=FindGrid(c,inv.Id);
            island.Cycle=board.Energy?.Cycles?.GetValueOrDefault(inv.Id)??default;
            var ports=inv.Spec.Ports;
            if((inv.OffMask&1)==0)
            foreach(var name in ports.Where(n=>n.StartsWith("BAT") && n.EndsWith('+')))
            {
                foreach(var (p,switches) in c.Bank(inv.Id,name))
                {
                    int id=p.Id;
                    if(!p.On || (p.OffMask&1)!=0)continue;
                    float energy=CapacityWh(p);
                    if(energy<=0 || Number(p,"V") is <46.4 or >60)
                    {
                        notes.Add($"Battery #{p.Id} is outside the 48 V simulation.");continue;
                    }
                    if(!claimedPacks.Add(id))
                    {
                        if(!island.Packs.Any(b=>b.Id==id))notes.Add("Shared banks run on the first inverter only.");
                        continue;
                    }
                    var (charge,discharge)=PackLimits(p);
                    if(!p.Spec.Ports.Contains("BMS IN"))island.DataSupported=false;
                    if(charge==0 || discharge==0)
                    {
                        notes.Add($"Battery #{id} uses an assumed 0.5 C limit.");
                        charge=discharge=energy*.5;
                    }
                    island.Packs.Add(new(id,energy,charge,discharge,switches));
                    if(trial?.BatteryId==id)
                        for(int n=1;n<=trial.Batteries;n++)
                            island.Packs.Add(new(-n,energy,charge,discharge,switches));
                }
            }
            if(island.Packs.Count==0)notes.Add($"#{inv.Id} needs a connected, switched-on battery bank.");
            foreach(int id in c.DataChain(inv.Id))
                if(island.Packs.Any(p=>p.Id==id))island.Communicating.Add(id);
            if((inv.OffMask&4)==0)
            foreach(string pv in ports.Where(n=>n.StartsWith("PV") && n.EndsWith('+')))
            {
                int tracker=pv[2]-'1';
                if(tracker<0||tracker>=spec.Amps.Length)continue;
                foreach(var (feed,route) in c.Strings(inv.Id,pv))
                {
                    if(feed.Model!="string" || feed.StringStart==0 || incoming.Contains(feed.StringStart) ||
                        !panels.ContainsKey(feed.StringStart))continue;
                    if(!claimedPv.Add(feed.StringStart))continue;
                    var members=new List<Unit>();int at=feed.StringStart;
                    while(panels.TryGetValue(at,out var panel) && members.Count<panels.Count)
                    {
                        members.Add(panel);
                        if(!outgoing.TryGetValue(at,out at))break;
                    }
                    // A preview extends just this series string. The virtual
                    // modules see the same light as its positive-end panel.
                    if(trial?.FeedId==feed.Id)
                        for(int n=0;n<trial.Panels;n++)members.Add(members[^1]);
                    // Round only comparisons. Retain full precision for V × I
                    // so a matched, unclipped string reproduces panel watts.
                    double exact=members.Sum(m=>(double)m.Module.Volts);
                    double volts=TrackerVoltage(exact);
                    // A wired string below the tracker minimum is exactly the
                    // case where adding panels can help. It remains inactive
                    // in the base case until the simulated minimum is reached.
                    if(extensions!=null && island.Packs.Count>0 && volts<=spec.High &&
                        members.All(m=>m.Module.Volts>0))
                        extensions.Add(new(feed.Id,inv.Id,members.Count,exact,members[^1].Module.Volts,spec.Low,spec.High));
                    if(volts<spec.Low || volts>spec.High || members.Any(m=>m.Module.Volts<=0))
                    {
                        notes.Add($"String #{feed.Id} · {volts:0.####} Vmp outside simulated {spec.Low}–{spec.High} V window.");
                        continue;
                    }
                    island.Arrays.Add(new(feed.Id,[..members],exact,tracker,route));
                }
            }
            if((inv.OffMask&2)==0)
                island.Loads.AddRange(Receivers(c,inv).Where(load=>claimedLoads.Add(load.Id)));
        }
        if(result.Count==0)notes.Add("Switch on a supported EG4 inverter to start.");
        return result;
    }

    // Each series chain is limited by its weakest illuminated module.
    // Cache that current only until the next roof/shade sample. Passing
    // clouds still change clipping and the chosen tracker point each tick.
    sealed class TrackerSample(ArrayFeed[] feeds)
    {
        public readonly ArrayFeed[] Feeds=feeds;
        public readonly double[] Amps=new double[feeds.Length];
        public void Sample(Dictionary<int,Power> sun)
        {
            for(int i=0;i<Feeds.Length;i++)
            {
                double current=double.PositiveInfinity;
                foreach(var m in Feeds[i].Panels)
                    current=Math.Min(current,Math.Max(0,sun.GetValueOrDefault(m.Id)?.Watts??0)/(double)m.Module.Volts);
                Amps[i]=current;
            }
        }
    }
    // Approximate a string as constant current through its Vmp, then zero.
    // Compare all the resulting knees at one shared voltage per tracker.
    // This is a rectangular I-V approximation, not a bypass-diode model.
    static void Harvest(Island group,Dictionary<int,Power> sun,HashSet<string> notes,double light,bool sample)
    {
        var available=group.Available;
        available.Clear();
        group.Trackers??=group.Arrays.GroupBy(f=>f.Tracker)
            .Select(g=>new TrackerSample(g.OrderByDescending(f=>f.Volts).ToArray())).ToArray();
        double current=0;
        var s=group.Limits;
        double pv=0;
        foreach(var array in group.Trackers)
        {
            if(sample)array.Sample(sun);
            double volts=0,sum=0,combined=0,best=0,usable=0;
            double first=0;
            for(int i=0;i<array.Feeds.Length;i++)
            {
                var feed=array.Feeds[i];
                double amp=array.Amps[i]*light;
                if(amp<=0)continue;
                if(first==0)first=feed.Volts;
                if(first!=feed.Volts)notes.Add("Unequal string voltages on a shared tracker. Estimated common operating point.");
                combined+=amp;
                double capped=Math.Min(combined,Math.Min(s.Amps[feed.Tracker],s.TrackerW/feed.Volts));
                double watts=feed.Volts*capped;
                if(watts<best || watts==best && feed.Volts<volts)continue;
                best=watts;volts=feed.Volts;sum=combined;usable=capped;
            }
            if(sum<=0)continue;
            if(usable<sum)notes.Add("Tracker clipping at the simulated current or power limit.");
            current+=usable;
            pv+=best;
            for(int i=0;i<array.Feeds.Length;i++)
            {
                var feed=array.Feeds[i];
                if(array.Amps[i]>0 && feed.Volts>=volts)available[feed]=best*array.Amps[i]*light/sum;
            }
        }
        group.Potential=pv;
        if(current>s.TotalAmps || pv>s.MaxPv)
        {
            double ratio=Math.Min(s.TotalAmps/current,s.MaxPv/pv);
            foreach(var key in available.Keys)available[key]*=ratio;
            group.Potential*=ratio;
            notes.Add("Total solar input limited by inverter.");
        }
    }

    // A deterministic illustrative profile, not a weather forecast or a
    // measured duty cycle. Average each sine analytically over the substep,
    // avoiding aliasing of the fast oscillations during accelerated playback.
    static double Wave(double time,double span,double period,double phase=0)
    {
        double delta=Math.PI*span/period;
        return Math.Sin(Math.Tau*time/period+phase)*(delta==0?1:Math.Sin(delta)/delta);
    }
    static double DemandScale(string model,int id,double t,double dt)
    {
        double voltage=.65*Wave(t,dt,29,1.1)+.35*Wave(t,dt,53);
        double activity=.6*Wave(t,dt,19,id*1.7)+.4*Wave(t,dt,73,id*.3);
        return model switch {
            "makita-bo4556"=>.80+.14*Wave(t,dt,13,id*.3)+.06*Wave(t,dt,3.7,id*1.1),
            "vornado-vh2"=>1+.015*voltage,
            "mac-mini-m4"=>.80+.20*activity,
            "airking-9212"=>.96+.04*activity,
            "ev-240" or "lectron-l1-j1772"=>1+.015*voltage,
            "hamilton-41065" or "panasonic-sn67ks"=>1+.02*voltage,
            _=>1+.05*activity
        };
    }

    // A zero-second step reads the instantaneous state. Timed steps return
    // interval averages, so watts × hours reconcile to the accumulated Wh.
    public static EnergyReading Step(Project site,PowerBoard board,double seconds)=>Run(site,board,seconds,null);

    static double RatedLoad(BoardPart d)=>d.Model switch {
        "load"=>1200,"ac-load"=>600,"appliance"=>100,_=>Appliances.Demand(d)
    };

    static EnergyReading StepCore(Project site,PowerBoard board,double seconds,TestProbe? probe)
    {
        if(!double.IsFinite(seconds) || seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        var state=board.Energy??new EnergyState(0,[]);
        Dictionary<int,double> stored=[];
        foreach(var p in board.Parts.Where(p=>p.Spec.Kind==DeviceKind.Battery))
        {
            double cap=CapacityWh(p);
            stored[p.Id]=Math.Clamp(state.StoredWh.GetValueOrDefault(p.Id,cap*.30),0,cap);
        }
        HashSet<int> reporting=[];
        HashSet<string> notes=[];
        var islands=Resolve(site,board,notes,probe?.Change);
        var trips=new HouseProtection(board,notes);
        // Rooms outlive their electrical path. Include switched-off, disconnected
        // and unsupplied units so their temperature continues to drift.
        var rooms=board.Parts.Where(AirControl.Supports)
            .ToDictionary(part=>part.Id,part=>new AirRoom(part,state.Room(part)));
        foreach(var load in islands.SelectMany(i=>i.Loads))
            load.Room=rooms.GetValueOrDefault(load.Id);
        var inverters=board.Parts.Where(p=>p.Spec.Kind==DeviceKind.Inverter).ToArray();
        var links=inverters.ToDictionary(p=>p.Id,_=>Array.Empty<int>());
        var perInverter=inverters.ToDictionary(p=>p.Id,_=>0d);
        var faults=inverters.Where(p=>p.On && !BoardSession.IsHybrid(p))
            .ToDictionary(p=>p.Id,_=>new SupplyFailure(SupplyFault.Unsupported));
        var packs=islands.ToDictionary(i=>i.Inverter.Id,i=>i.Packs.Select(p=>p.Id).ToArray());
        HashSet<int> powered=[];
        var active=islands.SelectMany(i=>i.Packs).ToArray();
        var device=board.Parts.ToDictionary(p=>p.Id,p=>0d);
        // A switched-on load without a circuit still requests energy in a
        // day study. It cannot draw current or contribute to a branch trip.
        BoardPart[] disconnected=[];
        if(probe!=null)
        {
            foreach(var pack in active.Where(b=>b.Id<0))
            {
                stored[pack.Id]=state.StoredWh.GetValueOrDefault(pack.Id,stored[probe.Change.BatteryId]);
                device[pack.Id]=0;
            }
            var wired=islands.SelectMany(i=>i.Loads).Select(d=>d.Id).ToHashSet();
            var requested=board.Parts.Where(p=>p.On && ApplianceSchedule.Supports(p)).ToArray();
            disconnected=requested.Where(p=>!wired.Contains(p.Id)).ToArray();
            probe.CheckRoutes(disconnected,requested.Length>0,seconds>0);
        }
        var cycles=state.Cycles?.ToDictionary()??new Dictionary<int,InverterCycle>();
        var imports=inverters.ToDictionary(p=>p.Id,_=>0d);
        Dictionary<int,string> blocked=[];
        HashSet<int> gridActive=[],gridRequested=[],chargingOnly=[];
        foreach(var g in islands)
        {
            g.Controller=new(g,stored);
            if(g.Controller.Block is string why)
            {
                blocked[g.Inverter.Id]=why;notes.Add($"Grid #{g.Inverter.Id} unavailable. {why}");
            }
        }
        double solar=0,battery=0,ac=0,demand=0,grid=0;
        var models=board.Parts.ToDictionary(p=>p.Id,p=>p.Model);
        bool panels=islands.Any(g=>g.Arrays.Count>0 && g.Packs.Count>0);
        var sample=new Project {Roofs=site.Roofs,Units=site.Units};
        bool location=panels && site.Sun.Moving;
        if(site.Sun.Mode==Mode.Weather && site.Sun.WeatherTime==null)
            notes.Add("No weather snapshot. Using local clear sky as the clock advances.");
        int skyCount=location?(int)Math.Clamp(Math.Ceiling(seconds/300),1,576):1;
        // Keep roof shading at the existing cadence. Only the cheaper load
        // and cloud profiles need the finer time grid for limit crossings.
        bool dynamicLoads=board.Variations || rooms.Count>0;
        int cadence=rooms.Count>0?1:5;
        int perSky=dynamicLoads?(int)Math.Clamp(Math.Ceiling(seconds/skyCount/cadence),1,86400/cadence/skyCount):1;
        int count=perSky*skyCount;
        double dt=seconds/count;
        Dictionary<int,Power> sunlight=[];
        void Mark(int id,double watts)=>device[id]+=watts/count;
        for(int tick=0;tick<count;tick++)
        {
            double t=state.Seconds+(tick+.5)*dt;
            if(panels && tick%perSky==0)
            {
                sample.Sun=SkyAt(site.Sun,state.Seconds+(tick+.5*perSky)*dt);
                sunlight=probe?.Light?.Invoke(sample.Sun)??Solar.Estimate(sample);
            }
            probe?.BeginTick(state.Seconds+tick*dt,dt);
            double light=location && board.Variations ? .91+.06*Wave(t,dt,331)+.03*Wave(t,dt,89) : 1;
            double ripple=board.Variations?.65*Wave(t,dt,29,1.1)+.35*Wave(t,dt,53):0;
            foreach(var d in disconnected)
                demand+=(rooms.TryGetValue(d.Id,out var room)?room.Request(dt,ripple):
                    RatedLoad(d)*(board.Variations?DemandScale(d.Model,d.Id,t,dt):1))/count;
            foreach(var group in islands)
            {
                int source=group.Inverter.Id;
                if(dynamicLoads)
                {
                    foreach(var d in group.Loads)
                    {
                        if(d.Room!=null)
                        {
                            d.Watts=d.Room.Request(dt,ripple);
                        }
                        else if(board.Variations && d.Nominal>0)d.Watts=d.Nominal*DemandScale(models[d.Id],d.Id,t,dt);
                    }
                }
                if(tick%perSky==0 || location && board.Variations)
                    Harvest(group,sunlight,notes,light,tick%perSky==0);
                var pv=group.Available;
                double potential=group.Potential;
                var dispatch=group.Controller;
                double elapsed=0;
                // A single inverter can move from loads to charge-only and
                // back within a jump. Only integrate each actual time slice.
                do
                {
                    foreach(var load in group.Loads)load.Isolated=false;
                    trips.Stage(group,dispatch.OutputReady);
                    SupplyFailure overload=default;
                    double Draw(Load d)=>overload==default && d.Room!=null?d.Room.MeanWatts:d.Watts;
                    double watts,requested;
                    BatteryDispatch.Flow flow;
                    do
                    {
                        overload=dispatch.OutputReady?Overload(group):default;
                        double l1=0;
                        watts=requested=0;
                        foreach(var d in group.Loads)
                        {
                            double draw=Draw(d);
                            requested+=draw;
                            if(d.Isolated)continue;
                            watts+=draw;
                            l1+=d.Phase==0?draw/2:d.Phase==1?draw:0;
                        }
                        flow=dispatch.Plan(potential,watts,l1,overload);
                    }while(trips.RolledBack(flow.Supplies));
                    if(overload!=default)notes.Add($"Overload on #{source} or its AC branch. Reduce demand.");
                    var was=group.Cycle;
                    double span=dispatch.Advance(flow,dt-elapsed);
                    double from=dt==0?0:elapsed/dt;
                    double share=dt==0?1:span/dt;
                    double scale=share/count;
                    if(span>0 && watts>0 && !flow.Supplies)
                        probe?.InterruptedRange(source,flow.Failure,from,from+share);
                    demand+=requested*scale;
                    solar+=flow.Pv*scale;
                    grid+=flow.Grid*scale;
                    battery+=flow.Bank*scale;
                    perInverter[source]+=flow.Pv*scale;
                    imports[source]+=flow.Grid*scale;
                    if(flow.Grid>0 && group.Policy.Grid==GridMode.Wired && group.Grid is {Connected:true} path)
                    {
                        Mark(path.Source,flow.Grid*share);
                        foreach(var (id,mask) in path.Poles)
                            Mark(id,share*(mask==1?flow.Line1:mask==2?flow.Grid-flow.Line1:flow.Grid));
                    }
                    if(flow.Supplies && flow.Pv<potential-.01)notes.Add("Unused solar curtailed by charge limit or full bank.");
                    for(int k=0;k<group.Packs.Count;k++)
                    {
                        var pack=group.Packs[k];
                        double transfer=dispatch.Rate(k)*share;
                        Mark(pack.Id,transfer);
                        foreach(int id in pack.Switches)Mark(id,transfer);
                    }
                    if(potential>0)foreach(var (feed,available) in pv)
                    {
                        double part=flow.Pv*available/potential*share;
                        Mark(feed.Id,part);
                        foreach(var id in feed.Route)Mark(id,part);
                    }
                    if(flow.Supplies)
                    {
                        ac+=watts*scale;
                        Mark(source,watts*share);
                    }
                    foreach(var load in group.Loads)
                    {
                        if(load.Isolated)
                        {
                            if(span>0 && load.Watts>0)probe?.BranchTrip(load.Id,from);
                            continue;
                        }
                        if(!flow.Supplies)continue;
                        double draw=Draw(load)*share;
                        if(load.Room!=null)load.Room.Supply+=share;
                        Mark(load.Id,draw);
                        foreach(var id in load.Route)Mark(id,draw);
                        foreach(var b in load.Breakers)
                            Mark(b.Id,load.Watts==0?0:load.Through(b)*draw/load.Watts);
                    }
                    elapsed+=span;
                    if(dt-elapsed>1e-9)continue;
                    // An event can land exactly on the right edge. Resolve
                    // end-state contacts without consuming another interval.
                    if((was!=group.Cycle || dispatch.Replan) && span>0){elapsed=dt;continue;}
                    if(tick==count-1)
                    {
                        if(dispatch.OnGrid)gridRequested.Add(source);
                        if(flow.Grid>0)gridActive.Add(source);
                        else if(flow.InputLimited)
                        {
                            blocked[source]="Grid input too small for this demand.";
                            notes.Add($"#{source} · {blocked[source]}");
                        }
                        if(flow.Supplies)
                        {
                            powered.Add(source);
                            foreach(var d in group.Loads)if(!d.Isolated)powered.Add(d.Id);
                        }
                        else
                        {
                            faults[source]=flow.Failure;
                            if(flow.Bank>0)chargingOnly.Add(source);
                            notes.Add(flow.Failure.Fault switch {
                                SupplyFault.Recovering=>$"#{source} · PV charging. AC restarts at {group.Policy.Restart}%.",
                                SupplyFault.Depleted when group.Arrays.Count==0=>$"#{source} · At reserve. Check the PV switch, string pair and tracker voltage.",
                                SupplyFault.Depleted=>$"#{source} · At reserve. Waiting for solar. AC restarts at {group.Policy.Restart}%.",
                                SupplyFault.GridLimit=>$"#{source} · Grid input limit. Reduce AC demand.",
                                SupplyFault.BatteryLimit when flow.Bank>0=>$"#{source} · AC demand exceeds available battery power. Solar continues charging.",
                                SupplyFault.BatteryLimit=>"Overload exceeds available battery power.",
                                SupplyFault.NoBank=>$"#{source} needs a connected, switched-on battery bank.",
                                _=>$"Overload on #{source} or its AC branch. Reduce demand."
                            });
                        }
                        if(flow.Supplies || flow.Bank>0)
                        {
                            links[source]=group.Communicating.ToArray();
                            reporting.UnionWith(group.Communicating);
                        }
                    }
                    break;
                }while(true);
            }
            foreach(var room in rooms.Values)room.Advance(dt);
            probe?.EndTick();
        }
        if(islands.Count>0 && !panels)notes.Add("No active solar pair in the tracker window.");
        if(board.Parts.Any(p=>p.Model=="appliance"))notes.Add("Generic plug-in appliance assumes 100 W.");
        if(islands.Any(g=>g.Packs.Any(p=>p.Id>0 && !g.Communicating.Contains(p.Id))))
            notes.Add("Missing BMS link. Unreported pack charge is estimated.");
        if(board.Variations)notes.Add("Illustrative load variation. Passing clouds affect Location sun only.");
        if(seconds>0)
            foreach(var g in islands)
            {
                if(g.Cycle==default)cycles.Remove(g.Inverter.Id);
                else cycles[g.Inverter.Id]=g.Cycle;
            }
        notes.Add("Simulation only · estimated conversion losses and idle power. No grid export.");
        var updated=new EnergyState(state.Seconds+seconds,stored,state.ProducedWh+solar*seconds/3600,state.UsedWh+ac*seconds/3600)
            {Rooms=rooms.Count==0?null:rooms.ToDictionary(r=>r.Key,r=>r.Value.State),
                HouseTrips=seconds==0?state.HouseTrips:trips.Saved,
                ImportedWh=state.ImportedWh+grid*seconds/3600,
                Cycles=seconds==0?state.Cycles:cycles.Count>0?cycles:null};
        static Dictionary<int,float> Meter(Dictionary<int,double> values)=>values.ToDictionary(p=>p.Key,p=>(float)p.Value);
        return new(updated,(float)solar,(float)battery,(float)ac,(float)demand,(float)active.Sum(b=>b.Capacity),
            (float)active.Sum(b=>stored[b.Id]),Meter(device),reporting,notes.ToArray())
            { ReportingByInverter=links,SolarByInverter=Meter(perInverter),Powered=powered,
                GridW=(float)grid,GridByInverter=Meter(imports),GridBlocked=blocked,GridActive=gridActive,
                GridRequested=gridRequested,ChargingOnly=chargingOnly,
                MissingSolar=islands.Where(g=>g.Arrays.Count==0).Select(g=>g.Inverter.Id).ToHashSet(),
                PacksByInverter=packs,Failures=faults,HouseTrips=trips.Active };
    }
}
