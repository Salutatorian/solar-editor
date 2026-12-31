namespace SolarEditor;

static partial class EnergySimulation
{
    const double WhEpsilon=1e-6;

    // The thresholds are measured on this inverter's connected, enabled pack
    // capacity. A trial pack follows the telemetry of the pack it copies.
    static string? GridBlock(Island island)
    {
        if(island.Policy.Grid==GridMode.Off)return null;
        if((island.Inverter.OffMask&8)!=0)return "Grid input switch is off.";
        var path=island.Grid!;
        if(island.Policy.Grid==GridMode.Simulated && path.Wired)
            return "GRID leads present. Select Wired grid to use that circuit.";
        if(island.Policy.Grid==GridMode.Wired && !path.Connected)return path.Reason;
        if(island.Packs.Count==0)return "No active battery bank.";
        if(!island.DataSupported)return "SOC charging requires a bank with modeled BMS ports.";
        if(island.Packs.Any(p=>p.Id>0 && !island.Communicating.Contains(p.Id)))
            return "SOC control needs a BMS link to every active pack.";
        return null;
    }

    // Per-inverter state, never shared with another bank. The two switches
    // intentionally have independent start and stop levels.
    sealed class BatteryDispatch
    {
        readonly Island island;
        readonly InverterPolicy policy;
        readonly Profile spec;
        readonly Dictionary<int,double> energy;
        readonly double[] rates;
        readonly int[] members;
        readonly double capacity;
        readonly double gridLimit;
        public readonly string? Block;
        public bool OnGrid=>gridLimit>0 && island.Cycle.GridCall;
        public bool OutputReady=>capacity>0 && (!island.Cycle.Recovering || OnGrid);
        public bool Replan {get;private set;}
        public BatteryDispatch(Island group,Dictionary<int,double> stored)
        {
            island=group;policy=group.Policy;spec=group.Limits;energy=stored;
            rates=new double[group.Packs.Count];
            capacity=group.Packs.Sum(p=>p.Capacity);
            members=group.Packs.Where(p=>p.Id>0).Select(p=>p.Id).ToArray();
            // A switch outage preserves a cycle, a completely different bank
            // does not inherit the previous bank's outstanding charge call.
            if(members.Length>0 && island.Cycle.Members is { } prior && !members.Any(prior.Contains))
                island.Cycle=default;
            Block=GridBlock(group);
            if(Block==null && policy.Grid!=GridMode.Off)
                gridLimit=spec.Input;
            Update();
        }
        double Stored
        {
            get
            {
                double wh=0;
                foreach(var pack in island.Packs)wh+=energy[pack.Id];
                return wh;
            }
        }
        double At(int percent)=>capacity*percent/100;
        double Restart(Pack p)=>p.Capacity*policy.Restart/100;
        bool Resting(Pack p)=>island.Cycle.Refilling?.Contains(p.Id)==true;
        void Update(bool interrupted=false)
        {
            if(capacity==0)return;
            double wh=Stored;
            var old=island.Cycle;
            bool waiting=wh<=At(policy.Reserve)+WhEpsilon ||
                old.Recovering && wh<At(policy.Restart)-WhEpsilon;
            // An already requested cycle may survive an interruption. A new
            // request must have a valid input and complete SOC telemetry.
            bool call=policy.Grid!=GridMode.Off && (gridLimit>0 && wh<=At(policy.Start)+WhEpsilon ||
                old.GridCall && wh<At(policy.Stop)-WhEpsilon);
            // With an uneven bank, a small pack can empty while its neighbor
            // still holds charge. If that breaks supply, refill just the empty
            // pack to its restart fraction before relying on its watts again.
            // Otherwise every new tick immediately drains the first joule.
            var rest=old.Refilling;
            if(interrupted || rest!=null)
            {
                var next=island.Packs.Where(p=>energy[p.Id]<Restart(p)-WhEpsilon &&
                    (Resting(p) || interrupted && energy[p.Id]<=WhEpsilon)).Select(p=>p.Id).ToArray();
                if(next.Length==0)rest=null;
                else if(rest==null || !next.SequenceEqual(rest))rest=next;
            }
            island.Cycle=waiting || call || rest!=null?new(waiting,call,members,rest):default;
        }

        // PV is measured before tracker losses. AC output is measured at the
        // appliances. Grid input includes AC pass-through, idle and charging.
        // Positive bank watts here are already net of charge losses.
        public readonly record struct Flow(double Pv,double Grid,double Bank,SupplyFailure Failure,
            double Line1=0,bool InputLimited=false)
        {
            public bool Supplies=>Failure==default;
        }
        // XP uses grid to supplement PV. On the hybrid models the AC
        // charger has an independent input limit within the shared DC cap.
        double ChargeBudget(double solar)=>policy.ChargeWatts-(spec==Xp?solar/Conversion:0);
        public Flow Plan(double harvest,double load,double l1,SupplyFailure overload)
        {
            if(capacity==0)return new(0,0,0,new(SupplyFault.NoBank));
            double dc=harvest*Tracking;
            double chargeCap=0,dischargeCap=0;
            foreach(var p in island.Packs)
            {
                if(energy[p.Id]<p.Capacity-WhEpsilon)chargeCap+=p.ChargeW;
                if(energy[p.Id]>WhEpsilon && !Resting(p))dischargeCap+=p.DischargeW;
            }
            chargeCap=Math.Min(chargeCap,spec.ChargeA*51.2);
            dischargeCap=Math.Min(dischargeCap,spec.DischargeA*51.2);
            if(OutputReady && overload!=default)return new(0,0,0,overload);
            bool support=OnGrid;
            if(support)
            {
                // The XP transfers its loads to bypass. The hybrid profiles
                // consume PV first. Treat a charger as a balanced AC load.
                double solarAc=spec==Xp?0:Math.Min(load,Math.Max(0,dc-spec.Idle)*Conversion);
                double line=load-solarAc;
                double overhead=Math.Max(0,spec.Idle-dc)/Conversion;
                double line1=load>0?line*(l1/load):0;
                double line2=line-line1;
                double limit1=policy.Grid==GridMode.Wired?island.Grid!.L1Limit:double.PositiveInfinity;
                double limit2=policy.Grid==GridMode.Wired?island.Grid!.L2Limit:double.PositiveInfinity;
                double room=Math.Min(gridLimit-line,2*Math.Min(limit1-line1,limit2-line2))-overhead;
                if(room>=-1e-7)
                {
                    double needed=spec.Idle+solarAc/Conversion;
                    double pvCharge=Math.Min(chargeCap,Math.Max(0,dc-needed)*Conversion);
                    double extra=Math.Max(0,Math.Min(room,Math.Min(ChargeBudget(pvCharge),
                        (chargeCap-pvCharge)/Conversion)));
                    return new(Math.Min(harvest,(needed+pvCharge/Conversion)/Tracking),
                        line+overhead+extra,pvCharge+extra*Conversion,default,line1+(overhead+extra)/2);
                }
                // A constrained AC input cannot feed this load. Fall back
                // to the island until reserve, then charge with AC output off.
                if(island.Cycle.Recovering)
                {
                    double sun=Math.Min(chargeCap,Math.Max(0,dc-spec.Idle)*Conversion);
                    double balanced=Math.Min(gridLimit,2*Math.Min(limit1,limit2));
                    double available=Math.Max(0,Math.Min(ChargeBudget(sun),
                        Math.Min(balanced-overhead,(chargeCap-sun)/Conversion)));
                    if(overhead<=balanced)
                        return new(Math.Min(harvest,(spec.Idle+sun/Conversion)/Tracking),
                            overhead+available,sun+available*Conversion,new(SupplyFault.GridLimit),(overhead+available)/2,true);
                }
            }
            if(island.Cycle.Recovering)
            {
                if(dc<=spec.Idle)
                    return new(0,0,0,new(SupplyFault.Depleted),InputLimited:support);
                double charge=Math.Min(chargeCap,(dc-spec.Idle)*Conversion);
                return new(Math.Min(harvest,(spec.Idle+charge/Conversion)/Tracking),0,charge,new(SupplyFault.Recovering),InputLimited:support);
            }
            double need=spec.Idle+load/Conversion;
            if(dc>=need)
            {
                double charge=Math.Min(chargeCap,(dc-need)*Conversion);
                return new(Math.Min(harvest,(need+charge/Conversion)/Tracking),0,charge,default,InputLimited:support);
            }
            if(need-dc>dischargeCap+1e-6)
            {
                // Unavailable DC discharge power stops AC delivery, but it
                // does not invalidate sunlight or the pack's charge path.
                double charge=Math.Min(chargeCap,Math.Max(0,dc-spec.Idle)*Conversion);
                double used=charge>0?Math.Min(harvest,(spec.Idle+charge/Conversion)/Tracking):0;
                return new(used,0,charge,new(SupplyFault.BatteryLimit),InputLimited:support);
            }
            return new(harvest,0,dc-need,default,InputLimited:support);
        }

        // Share charge according to empty headroom and discharge according to
        // remaining energy. Reassign excess if a single pack hits its watt cap.
        void Share(double watts)
        {
            bool charge=watts>0;
            double total=Math.Abs(watts);
            double Weight(Pack pack)=>charge?pack.Capacity-energy[pack.Id]:Resting(pack)?0:energy[pack.Id];
            var packs=island.Packs;
            double weight=0;
            for(int i=0;i<packs.Count;i++)
            {
                double wh=Weight(packs[i]);
                rates[i]=wh>WhEpsilon?-1:0;
                if(wh>WhEpsilon)weight+=wh;
            }
            while(weight>WhEpsilon)
            {
                double ratio=total/weight;
                bool clipped=false;
                for(int i=0;i<packs.Count;i++)
                {
                    if(rates[i]>=0)continue;
                    var p=packs[i];
                    double cap=charge?p.ChargeW:p.DischargeW;
                    if(Weight(p)*ratio<=cap)continue;
                    rates[i]=cap;total-=cap;weight-=Weight(p);clipped=true;
                }
                if(!clipped)
                {
                    for(int i=0;i<packs.Count;i++)
                        if(rates[i]<0)rates[i]=Weight(packs[i])*ratio;
                    return;
                }
            }
        }

        // Stop exactly at the next controller transition. Even with 3,600×
        // playback the rest of the interval then uses the new power path.
        public double Advance(Flow flow,double remaining)
        {
            Replan=false;
            if(flow.Bank==0){Array.Clear(rates);return remaining;}
            if(remaining>0 && flow.Failure.Fault==SupplyFault.BatteryLimit)Update(interrupted:true);
            Share(flow.Bank);
            bool charge=flow.Bank>0;
            int target=charge?100:policy.Reserve;
            if(charge && island.Cycle.Recovering)target=policy.Restart;
            if(charge && OnGrid)target=Math.Min(target,policy.Stop);
            if(!charge && gridLimit>0 && !island.Cycle.GridCall)target=policy.Start;
            double seconds=Math.Min(remaining,(At(target)-Stored)*3600/flow.Bank);
            // A small, almost-full pack can hit 100% long before its bank.
            // The same happens in reverse when a nearly empty pack is
            // helping a larger one meet a short, high-power load.
            for(int i=0;i<rates.Length;i++)
            {
                if(rates[i]<=0)continue;
                var pack=island.Packs[i];
                double wh=charge?(Resting(pack)?Restart(pack):pack.Capacity)-energy[pack.Id]:energy[pack.Id];
                double edge=3600*wh/rates[i];
                if(edge<=seconds+1e-9)
                {
                    seconds=Math.Min(seconds,edge);
                    Replan=true;
                }
            }
            if(seconds<0 || seconds==0 && remaining>0)
                throw new InvalidOperationException("Inverter did not advance past a battery threshold.");
            for(int i=0;i<rates.Length;i++)
            {
                var p=island.Packs[i];
                if(!charge)rates[i]=-rates[i];
                if(seconds==0)continue;
                double next=energy[p.Id]+rates[i]*seconds/3600;
                energy[p.Id]=next<1e-8?0:next>p.Capacity-1e-8?p.Capacity:next;
            }
            if(seconds>0)Update();
            return seconds;
        }
        public double Rate(int index)=>rates[index];
    }
}
