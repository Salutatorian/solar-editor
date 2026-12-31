namespace SolarEditor;

sealed partial class BoardSession
{
    public int HouseSlot {get;private set;}=1;
    public void SelectHouseSlot(int id,int slot)
    {
        var panel=Board.Part(id);
        Select(id);
        HouseSlot=HousePanel.At(panel,slot)?.Slot??slot;
        Message=HousePanel.At(panel,slot) is { } c?c.Label+"   ·   "+c.Rating:
            $"Space {HouseSlot} is empty. Choose a breaker and name the circuit.";
    }

    public bool InstallCircuit(int id,int slot,int amps,int poles,string name)
    {
        var panel=Board.Part(id);
        if(!HousePanel.IsPanel(panel) || HousePanel.At(panel,slot)!=null)
        {Message="Choose an empty house panel space.";return false;}
        name=name.Trim();
        if(name.Length==0)name=$"Circuit {slot}";
        HouseCircuit[] next=[..panel.Circuits??[],new(slot,amps,poles,name)];
        if(!Commit(Board.Replace(panel with {Circuits=next.OrderBy(c=>c.Slot).ToArray()})))return false;
        SelectHouseSlot(id,slot);
        Message+="   ·   Added with the handle off.";
        return true;
    }

    public bool RenameCircuit(int id,int slot,string name)
    {
        var panel=Board.Part(id);
        if(HousePanel.At(panel,slot) is not { } circuit)return false;
        var replacement=circuit with {Name=name.Trim()};
        if(circuit==replacement)return true;
        return Commit(Board.Replace(panel with {Circuits=panel.Circuits!.Select(c=>c==circuit?replacement:c).ToArray()}));
    }

    public bool RemoveCircuit(int id,int slot)
    {
        var panel=Board.Part(id);
        if(HousePanel.At(panel,slot) is not { } circuit)return false;
        var remaining=panel.Circuits!.Where(c=>c!=circuit).ToArray();
        var next=Board.Replace(panel with {Circuits=remaining.Length==0?null:remaining});
        // Unlink plates explicitly so a later install cannot energize old loads
        // by reusing the same space. Keep the plate, plugs and routed cables.
        next=next with {
            Parts=next.Parts.Select(p=>p.PanelId==id && p.CircuitSlot==circuit.Slot?
                p with {PanelId=0,CircuitSlot=0}:p).ToArray(),
            Energy=next.Energy is { } state?state with {HouseTrips=HousePanel.ClearTrips(state,id,circuit.Slot)}:null};
        if(!Commit(next))return false;
        SelectHouseSlot(id,circuit.Slot);
        Message="Breaker removed. Its outlets stay on the board, unassigned.";
        return true;
    }

    public bool ToggleCircuit(int id,int slot)
    {
        var panel=Board.Part(id);
        if(HousePanel.At(panel,slot) is not { } circuit)return false;
        var state=Board.Energy;
        bool reset=state?.HouseTrips?.Contains(new(id,circuit.Slot))==true;
        var updated=circuit with {On=!reset && !circuit.On};
        var next=Board.Replace(panel with {Circuits=panel.Circuits!.Select(c=>c==circuit?updated:c).ToArray()});
        if(reset)next=next with {Energy=state! with {HouseTrips=HousePanel.ClearTrips(state,id,circuit.Slot)}};
        if(!Commit(next))return false;
        SelectHouseSlot(id,slot);
        if(reset)Message="Breaker reset to off. Reduce demand before switching on.";
        return true;
    }

    public bool AddOutlet(int panelId,int slot,string model,Vector2? target=null)
    {
        var panel=Board.Part(panelId);
        if(HousePanel.At(panel,slot) is not { } circuit || !circuit.Accepts(model))
        {Message="Choose a matching house circuit and outlet.";return false;}
        return Add(EquipmentCatalog.Find(model),target:target,panelId:panelId,circuitSlot:circuit.Slot);
    }

    public bool LinkOutlet(int outletId,int panelId,int slot)
    {
        var plate=Board.Part(outletId);
        if(!HousePanel.IsOutlet(plate))return false;
        if(plate.PanelId==panelId && plate.CircuitSlot==slot)return true;
        return Commit(Board.Replace(plate with {PanelId=panelId,CircuitSlot=slot}));
    }
}
