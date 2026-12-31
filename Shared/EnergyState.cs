namespace SolarEditor;

// Immutable snapshots. Positive BatteryW denotes stored energy increasing.
partial record EnergyState(double Seconds,Dictionary<int,double> StoredWh,double ProducedWh=0,double UsedWh=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,RoomState>? Rooms {get;init;}
    public RoomState Room(BoardPart part)=>Rooms!=null && Rooms.TryGetValue(part.Id,out var room)?room:RoomState.Initial(part);
}
enum SupplyFault { None, Overload, BranchOverload, Depleted, BatteryLimit, Unsupported, NoBank, Recovering, GridLimit }
readonly record struct SupplyFailure(SupplyFault Fault,int Breaker=0,int Slot=0);

partial record EnergyReading(EnergyState State, float SolarW,float BatteryW,float LoadW,float DemandW,
    float CapacityWh,float StoredWh,Dictionary<int,float> DeviceW,HashSet<int> Reporting,string[] Notes)
{
    public Dictionary<int,int[]> ReportingByInverter {get;init;}=[];
    public Dictionary<int,float> SolarByInverter {get;init;}=[];
    public Dictionary<int,int[]> PacksByInverter {get;init;}=[];
    public Dictionary<int,SupplyFailure> Failures {get;init;}=[];
    public HashSet<int> TimerOff {get;init;}=[];
    // Supply at the end of a step. A switched-on distribution box can be live at 0 W.
    public HashSet<int> Powered {get;init;}=[];
}
partial record PowerBoard
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EnergyState? Energy {get;init;}
}
