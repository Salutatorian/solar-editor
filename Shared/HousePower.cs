namespace SolarEditor;

static partial class EnergySimulation
{
    // Keep the existing outlet and extension rules common to portable, fixed and
    // configurable distribution. The ordered route is also used by device meters.
    static IEnumerable<Load> PlugLoads(Circuit c,Jack next,int outletPhase,Branch[] breakers,params int[] parents)
    {
        var chain=new List<int>(parents);
        var seen=new HashSet<int>(parents);
        while(c.Mate.TryGetValue(next,out var plug) && plug.Name=="PLUG" && seen.Add(plug.Device))
        {
            var device=c.Parts[plug.Device];
            if(!PlugFit.Matches(device,c.Parts[next.Device],next.Name))break;
            if(device.Spec.Style=="extension")
            {
                yield return new(device.Id,0,outletPhase,[..chain],breakers);
                chain.Add(device.Id);
                next=new(device.Id,"OUTLET 1");
                continue;
            }
            if(device.On && (device.Spec.Style=="appliance" || device.Model=="appliance"))
                yield return new(device.Id,RatedLoad(device),outletPhase,[..chain],breakers);
            break;
        }
    }

    static IEnumerable<Load> HouseReceivers(Circuit c,BoardPart panel,Branch[] breakers)
    {
        foreach(var (outlet,circuit) in HousePanel.Outlets(c.Parts.Values,panel))
        {
            // A bare receptacle can be live, even at zero current.
            yield return new(outlet.Id,0,circuit.Phase,[panel.Id],breakers);
            foreach(var port in outlet.Spec.Ports)
                foreach(var load in PlugLoads(c,new(outlet.Id,port),circuit.Phase,breakers,panel.Id,outlet.Id))
                    yield return load;
        }
    }

    // Aggregate *all* plates, plugs and extensions on a branch before testing
    // inverter limits. A trip opens both poles together and leaves siblings live.
    // This is an idealized instantaneous threshold, not a thermal trip curve.
    sealed class HouseProtection
    {
        readonly Dictionary<int,HouseTrip> links=[];
        readonly Dictionary<HouseTrip,HouseCircuit> circuits=[];
        readonly Dictionary<Island,(HouseTrip Key,Load[] Loads)[]> groups=[];
        readonly HashSet<string> notes;
        public readonly HashSet<HouseTrip> Active;
        public HouseTrip[]? Saved=>Active.Count>0?Active.OrderBy(t=>t.PanelId).ThenBy(t=>t.Slot).ToArray():null;

        public HouseProtection(PowerBoard board,HashSet<string> notes)
        {
            this.notes=notes;
            Active=board.Energy?.HouseTrips?.ToHashSet()??[];
            foreach(var d in board.Parts)
            {
                if(d.PanelId!=0)links[d.Id]=new(d.PanelId,d.CircuitSlot);
                if(d.Circuits!=null)foreach(var c in d.Circuits)circuits[new(d.Id,c.Slot)]=c;
            }
            foreach(var trip in Active)Describe(trip);
        }

        void Describe(HouseTrip key)
        {
            if(circuits.TryGetValue(key,out var circuit))
                notes.Add($"House panel #{key.PanelId} · {circuit.Label} tripped ({circuit.Amps} A). Reduce demand and reset the breaker.");
        }

        // A wall outlet owns its zero-watt marker. All downstream loads carry
        // its ID on the route. Build membership once per island and time step.
        HouseTrip Link(Load d)
        {
            if(links.TryGetValue(d.Id,out var direct))return direct;
            foreach(var id in d.Route)if(links.TryGetValue(id,out var via))return via;
            return default;
        }
        readonly List<(HouseTrip Key,Load[] Loads)> pending=[];

        // Evaluate protection before upstream limits. New trips are tentative
        // until the inverter can energize the surviving branches. An existing
        // trip stays isolated through an outage and still needs manual reset.
        public void Stage(Island island,bool available)
        {
            if(links.Count==0)return;
            if(!groups.TryGetValue(island,out var branches))
                groups[island]=branches=island.Loads.GroupBy(Link).Where(g=>g.Key!=default)
                    .Select(g=>(g.Key,g.ToArray())).ToArray();
            foreach(var (key,loads) in branches)
            {
                if(!Active.Contains(key))
                {
                    if(!available || !circuits.TryGetValue(key,out var circuit))continue;
                    double watts=0;
                    foreach(var d in loads)watts+=d.Watts;
                    if(watts<=circuit.Amps*circuit.Volts)continue;
                    pending.Add((key,loads));
                }
                foreach(var d in loads)d.Isolated=true;
            }
        }
        public bool RolledBack(bool supplied)
        {
            if(pending.Count==0)return false;
            foreach(var (key,loads) in pending)
            {
                if(supplied){Active.Add(key);Describe(key);}
                else foreach(var d in loads)d.Isolated=false;
            }
            pending.Clear();
            return !supplied;
        }
    }
}
