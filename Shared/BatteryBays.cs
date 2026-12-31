namespace SolarEditor;

static class BatteryBays
{
    public static IEnumerable<DeviceSpec> All()
    {
        for(int slots=3;slots<=6;slots++)
            yield return new("bay-"+slots,DeviceKind.BatteryRack,"Open rack",$"{slots} battery bays",560,175*slots+60,490,"bay",[],
                "19-inch rack · adjustable placement","","Illustrative open frame for EG4 LL and LifePower4 modules. Slots fill from the top.",true);
    }
    public static int Count(BoardPart rack)=>rack.Spec.Kind==DeviceKind.BatteryRack?rack.Model[^1]-'0':0;
    public static bool Eligible(BoardPart item)=>item.Spec.Style=="eg4ll"||item.Model.StartsWith("eg4-lp4-");
    public static BoardPart At(BoardPart item,BoardPart rack,int slot)=>item with {
        X=rack.X,Y=rack.Y+.175f*((Count(rack)+1)*.5f-slot),Rack=rack.Id,Slot=slot};
    public static BoardPart Place(PowerBoard board,BoardPart item)
    {
        if(!Eligible(item))return item;
        foreach(var rack in board.Parts.Where(p=>p.Spec.Kind==DeviceKind.BatteryRack && Math.Abs(item.X-p.X)<.28f))
        {
            for(int n=1;n<=Count(rack);n++)
            {
                var target=At(item,rack,n);
                if(Math.Abs(target.Y-item.Y)<.0875f && !board.Parts.Any(d=>d.Id!=item.Id && d.Rack==rack.Id && d.Slot==n))
                    return target;
            }
        }
        return item with {Rack=0,Slot=0};
    }
}

sealed partial class BoardSession
{
    public bool AddToRack(BoardPart rack,int slot,string model)
    {
        var part=BatteryBays.At(new BoardPart(Next(Board.Parts.Select(p=>p.Id)),model,0,0,true),rack,slot);
        if(!Commit(Board with {Parts=[..Board.Parts,part]}))return false;
        Select(part.Id);return true;
    }
    public bool Toggle(int id,int bit)
    {
        var part=Board.Part(id);
        if(HousePanel.IsPanel(part) && bit>=0)return ToggleCircuit(id,bit+1);
        var next=part.Spec.Style=="dhm1b" && part.OffMask==1?part with {On=false,OffMask=0}:
            bit<0?part with {On=!part.On}:part with {OffMask=part.OffMask^(1<<bit)};
        if(!Commit(Board.Replace(next)))return false;
        Select(id);return true;
    }
    public bool EnergyChanged {get;private set;}
    public void Advance(EnergyState state)
    {
        if(Active)return;
        Redo.Clear();Board=Board with {Energy=state};EnergyChanged=true;
    }
}
