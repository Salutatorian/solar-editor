using System.Text.Json.Serialization;

namespace SolarEditor;

// No utility is inferred from the inverter model. The virtual source is an
// explicit simulation choice and never bypasses ANY existing GRID lead.
enum GridMode { Off, Simulated, Wired }

sealed record InverterPolicy(int Reserve=0,int Restart=10,GridMode Grid=GridMode.Off,
    int Start=20,int Stop=40,int ChargeWatts=2000)
{
    public static readonly InverterPolicy Default=new();
    public static InverterPolicy For(BoardPart device)=>device.Policy??Default;
    // Sandbox AC input caps, not setpoints for physical equipment.
    public static int MaxCharge(BoardPart device)=>device.Model switch
    {
        "inv-eg4-6000xp"=>5500,
        "inv-eg4-12kpv"=>8000,
        "inv-eg4-18kpv"=>12000,
        _=>0
    };
    public string? Issue(BoardPart device)
    {
        if(!BoardSession.IsHybrid(device) || !Enum.IsDefined(Grid))return "Unknown inverter charge mode.";
        if(Reserve is <0 or >90 || Restart<=Reserve || Restart>100)
            return "Set a reserve from 0 to 90% and a higher AC restart level up to 100%.";
        if(Start is <1 or >90 || Stop is <20 or >100 || Stop<=Start)
            return "Grid start must be 1–90% and stop must be higher, between 20 and 100%.";
        if(Grid!=GridMode.Off && (Start<Reserve || Stop<Restart))
            return "Grid start must cover the reserve and stop must cover the AC restart level.";
        if(ChargeWatts<0 || ChargeWatts>MaxCharge(device))
            return $"Choose 0–{MaxCharge(device):N0} W for grid charging.";
        return null;
    }
}

partial record BoardPart
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public InverterPolicy? Policy {get;init;}
}

// Preserve the two independent hysteresis bands across frames, timer edges,
// pause and save/reopen. A meter-only read never changes a saved latch.
readonly record struct InverterCycle(bool Recovering,bool GridCall,int[]? Members=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? Refilling=null);

partial record EnergyState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public double ImportedWh {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,InverterCycle>? Cycles {get;init;}
    public Dictionary<int,InverterCycle>? WithoutCycle(int id)
    {
        if(Cycles==null)return null;
        var keep=new Dictionary<int,InverterCycle>();
        foreach(var (source,cycle) in Cycles)
        {
            if(source==id)continue;
            if(cycle.Members is not { } members || !members.Contains(id))keep[source]=cycle;
            else if(members.Length>1)
            {
                var rest=cycle.Refilling?.Where(i=>i!=id).ToArray();
                if(cycle.Recovering || cycle.GridCall || rest is {Length:>0})
                    keep[source]=cycle with {Members=members.Where(i=>i!=id).ToArray(),
                        Refilling=rest is {Length:>0}?rest:null};
            }
        }
        return keep.Count==0?null:keep;
    }
}

partial record EnergyReading
{
    public float GridW {get;init;}
    public Dictionary<int,float> GridByInverter {get;init;}=[];
    public Dictionary<int,string> GridBlocked {get;init;}=[];
    public HashSet<int> GridActive {get;init;}=[];
    public HashSet<int> GridRequested {get;init;}=[];
    public HashSet<int> ChargingOnly {get;init;}=[];
    public HashSet<int> MissingSolar {get;init;}=[];
}

sealed partial class BoardSession
{
    public bool ConfigureInverter(int id,InverterPolicy settings)
    {
        var device=Board.Part(id);
        if(settings.Issue(device) is string issue){Message=issue;return false;}
        var old=InverterPolicy.For(device);
        if(old==settings){Message="Inverter settings unchanged.";return true;}
        var next=Board.Replace(device with {Policy=settings==InverterPolicy.Default?null:settings});
        if(next.Energy is { } energy && energy.Cycles?.TryGetValue(id,out var previous)==true)
        {
            // Changing just the charging rate must not reset an in-progress cycle.
            var cycles=energy.WithoutCycle(id);
            var cycle=previous with { GridCall=previous.GridCall && settings.Grid!=GridMode.Off };
            if(cycle.Recovering || cycle.GridCall || cycle.Refilling!=null)(cycles??=[])[id]=cycle;
            next=next with {Energy=energy with {Cycles=cycles}};
        }
        if(!Commit(next))return false;
        Message="Inverter settings saved on this board.";
        return true;
    }
}
