namespace SolarEditor;

// A trace is an explanation of one instantaneous meter reading. It is never
// saved on the project and cannot close a switch, reset a trip or advance time.
enum TraceFault
{
    Off, Timer, Unplugged, WrongOutlet, Loop, Unassigned, OutletOff, MainOff, BranchOff, Tripped,
    MissingAc, WrongSupply, BreakerOff, InverterOff, Unsupported, LoadBreaker, BatteryBreaker,
    MissingDc, BatteryOff, IncompatibleBank, SharedBank, Overload, BranchOverload, BatteryLimit,
    Depleted, NoSupply, Recovering, GridLimit
}
record TraceStop(TraceFault Cause,int Device,string Reason,string Action,Jack? Terminal=null,int? Switch=null,int LooseWire=-1);
record TraceHop(int Device,string Label,string? Socket=null);
record PowerTrace(int Target,int Inverter,TraceHop[] Hops,int[] Wires,TraceStop? Stop,int WallOutlet)
{
    public static bool Supports(BoardPart p)=>p.Spec.Kind==DeviceKind.Inverter ||
        p.Spec.Ports.Contains("PLUG") || p.Model is "load" or "ac-load" || p.Spec.Style=="portable-box" ||
        PlugFit.Hinged(p.Spec) || HousePanel.IsPanel(p) || HousePanel.IsOutlet(p);
}

static partial class EnergySimulation
{
    // Walk *physical* links from the load, including the far side of an open
    // switch. Only the energy solver decides whether the circuit has supply.
    public static PowerTrace TracePower(PowerBoard board,EnergyReading meter,int target)=>
        new TraceBuilder(board,meter).Follow(target);

    sealed class TraceBuilder
    {
        readonly Circuit circuit;
        readonly EnergyReading meter;
        readonly Dictionary<Jack,int> leads=[];
        readonly List<TraceHop> hops=[];
        readonly HashSet<int> seenDevices=[];
        readonly HashSet<int> wires=[];
        TraceStop? stop;
        int inverter,wallOutlet;
        BoardPart Part(int id)=>circuit.Parts[id];
        public TraceBuilder(PowerBoard board,EnergyReading meter)
        {
            this.meter=meter;
            circuit=new(board);
            for(int i=0;i<board.Wires.Length;i++)
            {
                var w=board.Wires[i];
                leads[w.From]=i;
                if(w.To is Jack to)leads[to]=i;
            }
        }
        void Include(Jack pin)
        {
            if(leads.TryGetValue(pin,out int index))wires.Add(index);
        }
        void Hop(BoardPart p,string? label=null,string? socket=null)
        {
            if(seenDevices.Add(p.Id))hops.Add(new(p.Id,label??Name(p),socket));
        }
        static string Name(BoardPart p)=>p.Model switch {
            "load"=>"Split-phase load","ac-load"=>"Single-phase load","appliance"=>"Appliance",
            WindowAir.Id=>"Window AC",SplitAir.Id=>"Mini-split","airking-9212"=>"Floor fan",
            "panasonic-sn67ks"=>"Microwave","hamilton-41065"=>"Kettle","vornado-vh2"=>"Heater",
            "makita-bo4556"=>"Sander","ev-240"=>"240 V charger","lectron-l1-j1772"=>"120 V charger",
            "rv-120"=>"TT-30 cord",
            "house-service"=>"House service","rv-service"=>"RV panel","string"=>"Solar string",
            _ when p.Spec.Style=="extension"=>"Extension",
            _ when p.Spec.Kind==DeviceKind.Battery=>"Battery",
            _ when p.Spec.Kind==DeviceKind.Breaker=>p.BreakerRole()+" breaker",
            _ when HousePanel.IsPanel(p)=>"House panel",
            _ when HousePanel.IsOutlet(p)=>"Wall outlet",
            _ when p.Spec.Style is "portable-box" or "metered-box"=>"AC box",
            _ when p.Spec.Style is "combiner" or "pv-box"=>"PV combiner",
            _=>p.Spec.Model.Split('·')[0].Trim()};

        public PowerTrace Follow(int id)
        {
            var target=Part(id);
            if(!PowerTrace.Supports(target))throw new ArgumentException("Choose a load, outlet, panel or inverter.");
            Hop(target);
            if(target.Spec.Kind==DeviceKind.Inverter)Source(target,true);
            else
            {
                if(ApplianceSchedule.Supports(target))
                {
                    if(!target.On)stop=new(TraceFault.Off,id,"Device switched off","Use the device power switch.",Switch:-1);
                    else if(meter.TimerOff.Contains(id))
                        stop=new(TraceFault.Timer,id,"Outside scheduled hours",$"Run to the next period or edit the timer. {target.Schedule?.Label}");
                }
                if(PlugChain(target) is BoardPart receiver)Supply(receiver);
            }
            if(meter.Powered.Contains(id))stop=null; // Includes a live, unloaded outlet or extension.
            else stop??=new(TraceFault.NoSupply,id,"No simulated supply","Check the input pairs and the Power readings.");
            return new(id,inverter,[..hops],[..wires],stop,wallOutlet);
        }

        BoardPart? PlugChain(BoardPart d)
        {
            HashSet<int> visited=[];
            while(d.Spec.Ports.Contains("PLUG"))
            {
                Jack plug=new(d.Id,"PLUG");
                if(!visited.Add(d.Id))
                {
                    stop??=new(TraceFault.Loop,d.Id,"Extension loop","Move one plug to a supplied outlet on the board.",plug);
                    return null;
                }
                Include(plug);
                if(!circuit.Mate.TryGetValue(plug,out var socket))
                {
                    int wire=leads.GetValueOrDefault(plug,-1);
                    string item=d.Spec.Style=="extension"?"Extension":"Device";
                    string start=wire>=0?"Drag the loose end":d.Open?"Drag the plug":"Show the plug and drag it";
                    stop??=new(TraceFault.Unplugged,d.Id,item+" unplugged",
                        $"{start} to a matching outlet on the board.",plug,LooseWire:wire);
                    return null;
                }
                var box=Part(socket.Device);
                if(!PlugFit.Matches(d,box,socket.Name))
                {
                    stop??=new(TraceFault.WrongOutlet,d.Id,"Incompatible outlet","Choose a matching socket in the editor.",plug);
                    return null;
                }
                if(box.Spec.Style=="extension"){Hop(box);d=box;continue;}
                int outlet=socket.Name[^1]-'0';
                Hop(box,$"{Name(box)} · socket {outlet}",socket.Name);
                if(!HousePanel.IsOutlet(box) && (box.OffMask&(1<<(outlet-1)))!=0)
                    stop??=new(TraceFault.OutletOff,box.Id,$"Outlet {outlet} is off",$"Switch on outlet {outlet} in the device controls.",socket,outlet-1);
                return box;
            }
            return d;
        }

        void Supply(BoardPart d)
        {
            if(HousePanel.IsOutlet(d))
            {
                if(!circuit.Parts.TryGetValue(d.PanelId,out var panel) || !HousePanel.IsPanel(panel) ||
                    HousePanel.At(panel,d.CircuitSlot) is not HouseCircuit branch)
                {
                    stop??=new(TraceFault.Unassigned,d.Id,"No branch assigned","Choose a panel and branch for this outlet.");
                    return;
                }
                wallOutlet=d.Id;
                Hop(panel,$"Slot {branch.Spaces} · {branch.Name}");
                var trip=new HouseTrip(panel.Id,branch.Slot);
                if(meter.HouseTrips.Contains(trip))
                {
                    bool latched=meter.State.HouseTrips?.Contains(trip)==true;
                    stop??=new(TraceFault.Tripped,panel.Id,$"Branch {branch.Slot} tripped",
                        latched?$"Reduce the load on {branch.Name}. Reset the breaker to off, then switch it on.":
                            $"Reduce the load on {branch.Name}. Advancing the clock latches this trip.",Switch:branch.Slot);
                }
                else if(!branch.On)
                    stop??=new(TraceFault.BranchOff,panel.Id,$"Branch {branch.Slot} is off",$"Switch on {branch.Name} in the panel.",Switch:branch.Slot);
                d=panel;
            }
            bool load=d.Model is "load" or "ac-load";
            if(!load && !d.On)
                stop??=new(TraceFault.MainOff,d.Id,"Main switch is off","Switch on the main in the panel controls.",Switch:HousePanel.IsPanel(d)?0:-1);
            string prefix=load?"":"AC IN ";
            bool split=d.Model=="load" || PlugFit.Service(d.Spec) || HousePanel.IsPanel(d);
            Jack Input(string pin)=>new(d.Id,prefix+pin);
            string first=split?"L1":"L";
            // Check the local terminals before walking any one pole through an
            // upstream switch. The nearest missing input takes priority.
            foreach(var pin in d.Spec.Ports.Where(n=>!n.StartsWith("OUTLET ")))
                if(!circuit.Mate.ContainsKey(new(d.Id,pin)))Missing(new(d.Id,pin),false);
            var line=Conductor(Input(first));
            var second=split?Conductor(Input("L2")):null;
            var neutral=Conductor(Input("N"));
            var earth=Conductor(Input("PE"));
            // Every pole must return to the same inverter and output group.
            // Do not diagnose an unrelated inverter because its neutral is live.
            if(line is not Jack source)
            {
                // A missing line can leave a perfectly identifiable inverter
                // on the other poles. Never guess between two different ones.
                var ids=new[]{second,neutral,earth}.OfType<Jack>().Select(j=>j.Device).Distinct().ToArray();
                if(ids.Length==1)Source(Part(ids[0]),false);
                return;
            }
            var inv=Part(source.Device);
            string leg=source.Name.Split(' ')[^1];
            string group=source.Name[..^leg.Length];
            void Wrong(string pin)=>stop??=new(TraceFault.WrongSupply,d.Id,$"{prefix}{pin} has a different source",
                "Check the modeled output group. All inputs need the same inverter.",Input(pin));
            if(!(source.Name.StartsWith("LOAD ") || source.Name.StartsWith("AC OUT ")))
                stop??=new(TraceFault.WrongSupply,d.Id,$"{prefix}{first} has no simulated supply",
                    $"The path ends at #{inv.Id} {source.Name}. Check the modeled load output.",Input(first));
            else if(split && leg!="L1")Wrong(first);
            if(split && second!=new Jack(inv.Id,group+"L2"))Wrong("L2");
            if(neutral!=new Jack(inv.Id,"N") && neutral!=new Jack(inv.Id,group+"N"))Wrong("N");
            if(earth!=new Jack(inv.Id,"PE"))Wrong("PE");
            Source(inv,false);
        }

        Jack? Conductor(Jack pin)
        {
            HashSet<Jack> seen=[];
            while(seen.Add(pin))
            {
                Include(pin);
                if(!circuit.Mate.TryGetValue(pin,out var next))
                {
                    Missing(pin,false);return null;
                }
                var p=Part(next.Device);
                if(p.Spec.Kind==DeviceKind.Inverter)return next;
                if(p.BreakerRole()!="AC")
                {
                    stop??=new(TraceFault.WrongSupply,pin.Device,$"{pin.Name} has no inverter output",
                        $"The path ends at #{p.Id} {next.Name}. Check it in Cables.",pin);
                    return null;
                }
                Hop(p);
                if(!p.On)stop??=new(TraceFault.BreakerOff,p.Id,"AC breaker is off","Switch on the AC breaker in the editor.",Switch:-1);
                string port=next.Name.Contains(" IN ")?next.Name.Replace(" IN "," OUT "):next.Name.Replace(" OUT "," IN ");
                pin=new(p.Id,port);
            }
            stop??=new(TraceFault.Loop,pin.Device,"AC loop","Check the route in Cables. It never reaches an inverter.",pin);
            return null;
        }
        void Missing(Jack pin,bool dc)
        {
            int wire=leads.GetValueOrDefault(pin,-1);
            string hint=HousePanel.IsPanel(Part(pin.Device))?"Choose Remove trim to inspect this simulated feed.":
                "Open the device and complete this input in the board editor.";
            stop??=new(dc?TraceFault.MissingDc:TraceFault.MissingAc,pin.Device,$"{pin.Name} is {(wire<0?"unconnected":"loose")}",
                wire<0?hint:$"Check the loose end of cable {wire+1} in the editor.",pin,LooseWire:wire);
        }

        void Source(BoardPart inv,bool direct)
        {
            inverter=inv.Id;Hop(inv);
            var failure=meter.Failures.GetValueOrDefault(inv.Id);
            if(!inv.On)stop??=new(TraceFault.InverterOff,inv.Id,"Inverter switched off","Switch on this inverter in Power.",Switch:-1);
            if(!BoardSession.IsHybrid(inv) || failure.Fault==SupplyFault.Unsupported)
            {
                stop??=new(TraceFault.Unsupported,inv.Id,"No simulation profile","Choose a supported EG4 inverter in the editor.");
                return;
            }
            if(!direct && (inv.OffMask&2)!=0)
                stop??=new(TraceFault.LoadBreaker,inv.Id,"Load breaker is off","Switch on the inverter’s load breaker.",Switch:1);
            if((inv.OffMask&1)!=0)
                stop??=new(TraceFault.BatteryBreaker,inv.Id,"Battery breaker is off","Switch on the inverter’s battery breaker.",Switch:0);
            var packs=meter.PacksByInverter.GetValueOrDefault(inv.Id)??[];
            if(failure.Fault==SupplyFault.BranchOverload && circuit.Parts.TryGetValue(failure.Breaker,out var breaker))
            {
                Hop(breaker);
                stop??=new(TraceFault.BranchOverload,breaker.Id,"AC branch overloaded",
                    $"Reduce demand on #{breaker.Id}. This overload stops inverter #{inv.Id}.",Switch:-1);
            }
            if(failure.Fault==SupplyFault.Overload)
                stop??=new(TraceFault.Overload,inv.Id,"Inverter overloaded","Turn off another load on this inverter or stagger its timer.");
            if(failure.Fault is SupplyFault.Depleted or SupplyFault.Recovering)
            {
                bool waiting=failure.Fault==SupplyFault.Depleted;
                string why=meter.GridBlocked.TryGetValue(inv.Id,out var reason)?" "+reason:"";
                bool noPv=waiting && meter.MissingSolar.Contains(inv.Id);
                stop??=new(waiting?TraceFault.Depleted:TraceFault.Recovering,packs.FirstOrDefault(inv.Id),
                    noPv?"No active PV pair":waiting?"Waiting for solar":"Solar recharging the bank",
                    (noPv?"Check the PV switch, string pair and tracker voltage. ":"")+
                    $"AC restarts at {InverterPolicy.For(inv).Restart}% charge. Check Inverter settings for grid support."+why);
            }
            if(failure.Fault==SupplyFault.GridLimit)
                stop??=new(TraceFault.GridLimit,inv.Id,"Grid input limit","Reduce the simulated AC load on this inverter.");
            if(failure.Fault==SupplyFault.BatteryLimit)
                stop??=new(TraceFault.BatteryLimit,inv.Id,"Battery power limit","Reduce simulated demand or run when more solar power is available.");
            Bank(inv,packs);
            if(meter.GridByInverter.GetValueOrDefault(inv.Id)>0 && inv.Policy?.Grid==GridMode.Wired &&
                FindGrid(circuit,inv.Id) is {Connected:true} grid)
            {
                foreach(var pin in grid.Path)
                {
                    Include(pin);
                    if(pin.Device!=inv.Id)Hop(Part(pin.Device));
                }
                Hop(Part(grid.Source),"Utility grid");
            }
            // Only include solar pairs contributing to this inverter right now.
            if(meter.SolarByInverter.GetValueOrDefault(inv.Id)<=0)return;
            foreach(var pv in inv.Spec.Ports.Where(s=>s.StartsWith("PV") && s.EndsWith('+')))
            foreach(var (feed,route) in circuit.Strings(inv.Id,pv))
            {
                if(meter.DeviceW.GetValueOrDefault(feed.Id)<=0)continue;
                foreach(int id in route)
                {
                    Hop(Part(id));Include(new(id,"DC OUT +"));Include(new(id,"DC OUT -"));
                }
                Hop(feed);Include(new(feed.Id,"PV+"));Include(new(feed.Id,"PV-"));
            }
        }

        void Bank(BoardPart inv,int[] packs)
        {
            // Reuse the solver's exact paired routes. A switched-off parallel
            // pack can still carry an external connection to a working pack.
            var ports=inv.Spec.Ports.Where(s=>s.StartsWith("BAT") && s.EndsWith('+')).ToArray();
            var remaining=packs.ToHashSet();
            BoardPart? paired=null;
            foreach(var port in ports)
            {
                Dictionary<(int Id,char Sign),Jack> parents=[];
                foreach(var (pack,_) in circuit.Bank(inv.Id,port,parents))
                {
                    if(packs.Length>0 && !remaining.Remove(pack.Id))continue;
                    paired??=pack;
                    foreach(char sign in "+-")
                    {
                        Stack<int> route=new();
                        int at=pack.Id;
                        while(at!=inv.Id && parents.TryGetValue((at,sign),out var from))
                        {
                            if(!wires.Add(leads[from]))break;
                            route.Push(at);at=from.Device;
                        }
                        foreach(int id in route)Hop(Part(id));
                    }
                }
                if(packs.Length>0 && remaining.Count==0)return;
            }
            if(paired!=null)
            {
                if(!paired.On || (paired.OffMask&1)!=0)
                    stop??=new(TraceFault.BatteryOff,paired.Id,paired.On?"Internal breaker is off":"Battery switched off",
                        paired.On?"Switch on the internal breaker.":"Use the battery power switch.",Switch:paired.On?0:-1);
                else if(CapacityWh(paired)<=0 || Number(paired,"V") is <46.4 or >60)
                    stop??=new(TraceFault.IncompatibleBank,paired.Id,"Unsupported battery","Choose a compatible pack in the 48 V simulation.");
                else if(meter.PacksByInverter.Any(k=>k.Key!=inv.Id && k.Value.Contains(paired.Id)))
                    stop??=new(TraceFault.SharedBank,paired.Id,"Bank already in use","This simulation assigns a shared bank to the first inverter.");
                return;
            }
            // No complete pair. Prefer a partly wired input over an unused one,
            // including when only the return is present.
            var pin=ports.FirstOrDefault(p=>leads.ContainsKey(new(inv.Id,p)) ||
                leads.ContainsKey(new(inv.Id,p[..^1]+"-")))??ports[0];
            Jack plus=new(inv.Id,pin),minus=new(inv.Id,pin[..^1]+"-");
            if(!circuit.Mate.ContainsKey(plus))Missing(plus,true);
            if(!circuit.Mate.ContainsKey(minus))Missing(minus,true);
            BatteryEnd(plus);BatteryEnd(minus);
            stop??=new(TraceFault.MissingDc,inv.Id,"Battery pair is incomplete",
                "Check both sides of the battery path in the board editor.",plus);
        }

        void BatteryEnd(Jack pin)
        {
            // No active bank. Inspect the wiring up to the first pack, even
            // past open breakers that the solver intentionally won't traverse.
            HashSet<Jack> seen=[];
            while(seen.Add(pin))
            {
                Include(pin);
                if(!circuit.Mate.TryGetValue(pin,out var peer)){Missing(pin,true);return;}
                var p=Part(peer.Device);
                if(p.Spec.Kind==DeviceKind.Battery){Hop(p);return;}
                if(p.BreakerRole()!="Battery" || !peer.Name.StartsWith("DC OUT "))break;
                Hop(p);
                if(!p.On || p.OffMask!=0)
                {
                    bool trip=p.Spec.Style=="dhm1b" && p.OffMask==1;
                    stop??=new(trip?TraceFault.Tripped:TraceFault.BreakerOff,p.Id,
                        trip?"Battery breaker tripped":"Battery disconnect is off",
                        trip?"Reset the handle to OFF, then switch it on.":"Switch on the battery disconnect.",Switch:-1);
                }
                pin=new(p.Id,"DC IN "+pin.Name[^1]);
            }
            stop??=new(TraceFault.MissingDc,pin.Device,"No battery at this input","Follow the pair in the board editor.",pin);
        }
    }
}
