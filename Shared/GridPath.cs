namespace SolarEditor;

internal record GridPath(bool Wired,bool Connected,int Source,Dictionary<int,int> Poles,Jack[] Path,
    double L1Limit,double L2Limit,string Reason)
{
    public int[] Breakers=>[..Poles.Keys];
    public double LimitW=>2*Math.Min(L1Limit,L2Limit); // balanced import only
}

static partial class EnergySimulation
{
    internal static GridPath FindGrid(PowerBoard board,int inverterId)=>FindGrid(new Circuit(board),inverterId);

    static GridPath FindGrid(Circuit c,int inverterId)
    {
        bool Attached(Jack pin)=>c.Mate.ContainsKey(pin) || c.Loose.Contains(pin);
        bool wired=Attached(new(inverterId,"GRID L1")) || Attached(new(inverterId,"GRID L2"));
        GridPath Missing(string why)=>new(wired,false,0,[],[],0,0,why);
        if(!wired)return Missing("No grid lines attached.");
        if(!c.Parts.TryGetValue(inverterId,out var inverter) || !BoardSession.IsHybrid(inverter))
            return Missing("No grid simulation for this inverter.");
        if(!inverter.On)return Missing("Inverter switched off.");

        Dictionary<int,int> poles=[];
        List<Jack> route=[];
        int open=0;
        // Board terminals accept one lead. Follow each pole independently,
        // preserving its phase across both numbered and generic L poles.
        Jack? End(string terminal,bool loadSide=false)
        {
            string leg=terminal[(terminal.LastIndexOf(' ')+1)..];
            bool line=leg is "L1" or "L2";
            Jack at=new(inverterId,terminal);
            HashSet<Jack> seen=[];
            while(seen.Add(at) && c.Mate.TryGetValue(at,out var peer) && c.Parts.TryGetValue(peer.Device,out var part))
            {
                if(!loadSide)route.Add(at);
                if(part.BreakerRole()!="AC")return peer;
                string pole=peer.Name[(peer.Name.LastIndexOf(' ')+1)..];
                if(!part.Spec.Ports.Contains(peer.Name) || pole!=leg && !(line && pole=="L"))return null;
                if(!loadSide)
                {
                    if(!part.On || part.OffMask!=0)open=part.Id;
                    if(line)poles[part.Id]=poles.GetValueOrDefault(part.Id)|(leg=="L1"?1:2);
                }
                at=new(part.Id,(peer.Name.StartsWith("AC IN ")?"AC OUT ":"AC IN ")+pole);
            }
            return null;
        }

        var first=End("GRID L1");
        var second=End("GRID L2");
        if(open!=0)return Missing($"Grid breaker #{open} is open.");
        if(first is not Jack a || second is not Jack b)return Missing("Incomplete GRID L1 or GRID L2 path.");
        if(a.Name!="L1" || b!=new Jack(a.Device,"L2") || c.Parts[a.Device].Model!="grid")
            return Missing("GRID L1 and L2 must match one simulated grid source.");

        // These inverters have one shared N and PE pair. When the grid's
        // pair is unused, both shared nodes must belong to a complete LOAD
        // circuit on this inverter, even if that branch is switched off.
        bool SharedWithLoad()
        {
            if(End("PE",true) is not Jack earth)return false;
            var load=c.Parts[earth.Device];
            bool bare=load.Model is "load" or "ac-load";
            if(!bare && !PlugFit.Hinged(load.Spec) && !HousePanel.IsPanel(load) && load.Spec.Style!="portable-box")return false;
            Jack Input(string pin)=>new(load.Id,bare?pin:"AC IN "+pin);
            if(earth!=Input("PE") || End("N",true)!=Input("N"))return false;
            if(load.Spec.Ports.Contains(Input("L").Name))
                return End("LOAD L1",true)==Input("L") || End("LOAD L2",true)==Input("L");
            return End("LOAD L1",true)==Input("L1") && End("LOAD L2",true)==Input("L2");
        }

        Jack n=new(a.Device,"N"),pe=new(a.Device,"PE");
        if(Attached(n) || Attached(pe))
        {
            var neutral=End("N");
            if(open!=0)return Missing($"Grid breaker #{open} is open.");
            if(neutral!=n || End("PE")!=pe)return Missing("Grid N and PE do not match the same inverter and source.");
        }
        else if(!SharedWithLoad())return Missing("Missing N and PE from the grid or a complete shared LOAD circuit.");

        // Only the charger and line-to-line loads are balanced. A single-pole
        // breaker limits its own leg, even with a different size on the other.
        double Limit(int mask)=>poles.Where(p=>(p.Value&mask)!=0).Select(p=>Number(c.Parts[p.Key],"A")*120)
            .DefaultIfEmpty(double.PositiveInfinity).Min();
        return new(true,true,a.Device,poles,[..route],Limit(1),Limit(2),"");
    }
}
