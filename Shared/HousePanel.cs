using System.Text.Json.Serialization;

namespace SolarEditor;

partial record BoardPart
{
    // A panel owns its breaker list. A remote receptacle keeps its own position,
    // plugs and device ID even when its panel or branch is removed.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HouseCircuit[]? Circuits {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Interior {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int PanelId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int CircuitSlot {get;init;}
}

record HouseCircuit(int Slot,int Amps,int Poles,string Name,bool On=false)
{
    // Odd slots down the left, even slots down the right. A double occupies
    // consecutive rows in one column and switches both legs together.
    [JsonIgnore] public int Phase=>Poles==2?0:1+((Slot-1)/2)%2;
    [JsonIgnore] public int Volts=>Poles==2?240:120;
    [JsonIgnore] public string Spaces=>Poles==2?$"{Slot} + {Slot+2}":Slot.ToString();
    [JsonIgnore] public string Label=>$"{Spaces}  ·  {Name}";
    [JsonIgnore] public string Rating=>$"{Amps} A  ·  {Volts} V  ·  "+(Poles==2?"L1 + L2":"L"+Phase);
    public bool Occupies(int slot)=>Slot==slot || Poles==2 && Slot+2==slot;
    public bool Accepts(string model)=>model switch {
        HousePanel.Duplex=>Poles==1,
        HousePanel.TSlot=>Poles==1 && Amps==20,
        HousePanel.Large=>Poles==2,
        _=>false};
}

readonly record struct HouseTrip(int PanelId,int Slot);
partial record EnergyState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HouseTrip[]? HouseTrips {get;init;}
}
partial record EnergyReading
{
    // Includes a predicted opening on a static meter read. Only timed steps
    // write new latches to EnergyState, so inspecting a saved file is read-only.
    public HashSet<HouseTrip> HouseTrips {get;init;}=[];
}

static partial class HousePanel
{
    public const string Id="house-panel",Duplex="wall-5-15",TSlot="wall-5-20",Large="wall-14-50";
    public const int Spaces=30,NameLimit=36;
    public static readonly (int Amps,int Poles)[] Types=[(15,1),(20,1),(20,2),(30,2),(40,2),(50,2)];
    public static readonly DeviceSpec[] All=[
        new(Id,DeviceKind.Feed,"Siemens","House panel · PN3030B1100C",393.7f,689.1f,113.3f,Id,["AC IN L1","AC IN L2","AC IN N","AC IN PE"],
            "100 A main · 30 spaces · 120 / 240 V · gray trim",
            "https://cache.industry.siemens.com/dl/files/396/109792396/att_1051507/v1/SIE_SS_LC_PN3030B1100C-W.pdf?download=true#page=1",
            "Build circuits and link separate outlets. The trim and enclosure follow the cut sheet. Switches, interior, feed points and branch behavior are illustrative.",true),
        new(Duplex,DeviceKind.Feed,"House","Duplex outlet · 5-15R",70,115,14,"wall-outlet",["OUTLET 1","OUTLET 2"],
            "120 V · two household sockets","","Link this wall plate to a single-pole house circuit in the simulation.",true),
        new(TSlot,DeviceKind.Feed,"House","Duplex outlet · 5-20R",70,115,14,"wall-outlet",["OUTLET 1","OUTLET 2"],
            "120 V · two T-slot sockets","","Link this wall plate to a 20 A single-pole house circuit in the simulation.",true),
        new(Large,DeviceKind.Feed,"House","EV outlet · 14-50R",110,119,26,"wall-outlet",["OUTLET 1"],
            "240 V · Level 2 charger","","Link this wall plate to a two-pole house circuit in the simulation. The charger scenario requests 24 A.",true)];

    public static bool IsPanel(BoardPart d)=>d.Model==Id;
    public static bool IsOutlet(BoardPart d)=>d.Spec.Style=="wall-outlet";
    public static bool IsHouse(DeviceSpec s)=>s.Style is Id or "wall-outlet";
    public static HouseCircuit? At(BoardPart panel,int slot)=>panel.Circuits?.FirstOrDefault(c=>c.Occupies(slot));

    public static IEnumerable<(BoardPart Outlet,HouseCircuit Circuit)> Outlets(IEnumerable<BoardPart> parts,BoardPart panel)
    {
        if(!IsPanel(panel) || !panel.On)yield break;
        foreach(var p in parts)
            if(p.PanelId==panel.Id && At(panel,p.CircuitSlot) is {On:true} c && c.Slot==p.CircuitSlot && c.Accepts(p.Model))
                yield return (p,c);
    }

    public static string Reading(BoardPart panel,EnergyReading m)
    {
        var text=m.Powered.Contains(panel.Id)?$"{m.DeviceW.GetValueOrDefault(panel.Id):N0} W  ·  120 / 240 V":panel.On?"No supply":"Main off";
        var tripped=m.HouseTrips.Where(k=>k.PanelId==panel.Id).Select(k=>k.Slot).Order().ToArray();
        return tripped.Length==0?text:text+"  ·  Tripped "+string.Join(", ",tripped);
    }

    public static HouseTrip[]? ClearTrips(EnergyState state,int panelId,int slot=0)
    {
        var keep=state.HouseTrips?.Where(k=>k.PanelId!=panelId || slot>0 && k.Slot!=slot).ToArray();
        return keep is {Length:>0}?keep:null;
    }

    public static string? Issue(PowerBoard board)
    {
        foreach(var d in board.Parts)
        {
            if(!IsPanel(d))
            {
                if(d.Circuits!=null || d.Interior)return "Only a house panel can hold breakers.";
                if(!IsOutlet(d) && (d.PanelId!=0 || d.CircuitSlot!=0))return "Only a wall outlet can link to a house circuit.";
                continue;
            }
            if(d.PanelId!=0 || d.CircuitSlot!=0 || d.OffMask!=0 || d.Interior && !d.Open)return "Invalid house panel settings.";
            if(d.Circuits==null)continue;
            if(d.Circuits.Length>Spaces)return "This house panel has 30 spaces.";
            var occupied=new HashSet<int>();
            foreach(var c in d.Circuits)
            {
                if(c==null || c.Slot is <1 or >Spaces || !Types.Contains((c.Amps,c.Poles)))return "Invalid house breaker.";
                if(string.IsNullOrWhiteSpace(c.Name) || c.Name.Length>NameLimit || c.Name.Any(char.IsControl))
                    return $"Use a circuit name from 1 to {NameLimit} characters.";
                if(!occupied.Add(c.Slot) || c.Poles==2 && (c.Slot+2>Spaces || !occupied.Add(c.Slot+2)))
                    return "Choose free spaces. A two-pole breaker also needs the space immediately below it.";
            }
        }
        foreach(var d in board.Parts.Where(IsOutlet))
        {
            if(d.OffMask!=0 || d.On)return "A wall outlet is switched by its breaker.";
            if(d.PanelId==0 && d.CircuitSlot==0)continue;
            var panel=board.Parts.FirstOrDefault(p=>p.Id==d.PanelId && IsPanel(p));
            if(panel==null || At(panel,d.CircuitSlot) is not { } c || c.Slot!=d.CircuitSlot || !c.Accepts(d.Model))
                return $"Choose a compatible circuit for outlet #{d.Id}.";
        }
        if(board.Energy?.HouseTrips is { } trips)
        {
            var seen=new HashSet<HouseTrip>();
            foreach(var trip in trips)
                if(!seen.Add(trip) || !board.Parts.Any(d=>d.Id==trip.PanelId && IsPanel(d) &&
                    d.Circuits?.Any(c=>c.Slot==trip.Slot && c.On)==true))
                    return "A tripped house breaker is missing or invalid.";
        }
        return null;
    }
}
