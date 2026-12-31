#if WINDOWS
using System.Windows;
using System.Windows.Controls;
#else
using Avalonia;
using Avalonia.Controls;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
    Action<EnergyReading>? refreshHouse;

    void OpenHousePractice()
    {
        if(Board.Parts.Length!=0)return;
#if WINDOWS
        var sample=Studio.ReadExample("House panel practice");
#else
        var sample=Project.Read(File.ReadAllText(Path.Combine(PortableApp.Samples,"House panel practice.solar")));
#endif
        var source=sample.Equipment!;
        // The board can be tried on an empty site too. Never silently attach
        // the sample roof's string ID to an unrelated string on this project.
        var next=source with {
            Mount=Board.Mount with {Width=source.Mount.Width,Height=source.Mount.Height},
            Parts=source.Parts.Select(p=>p.StringStart==0?p:p with {StringStart=0}).ToArray()};
        if(!session.Commit(next)){Say();return;}
        session.Select(next.Parts.First(HousePanel.IsPanel).Id);
        session.Fit();
        session.Message="House panel practice runs on its battery bank. The solar pair starts unassigned. Try the kettle to trip Break room.";
        Inspect();
    }

    void HouseCover(BoardPart panel)
    {
        void ChangeTrim()
        {
            var d=Board.Part(panel.Id);
            if(!session.Commit(Board.Replace(d with {Open=true,Interior=!d.Interior}))){Say();return;}
            session.Fit(true);Inspect();
        }
        Pair(panel.Interior?"Refit trim":panel.Open?"Close door":"Open door",()=>{
            if(panel.Interior)ChangeTrim();
            else ToggleCover(panel);
        },"Focus",()=>{session.Fit(true);Queue();});
        if(!panel.Interior)ButtonRow("Remove trim  ·  Show AC input",ChangeTrim);
        else Note("Interior view exposes four simulated feed points. Refit the trim to see the door and directory.");
    }

    static string ShortName(string name,int limit)=>name.Length<=limit?name:name[..(limit-1)]+"…";

    void HouseEditor(BoardPart d)
    {
        devicePower=Caption("");pane.Children.Add(devicePower);
        if(HousePanel.IsOutlet(d))
        {
            EditWallOutlet(d);
            UpdateMeters();
            return;
        }

        var circuits=d.Circuits??[];
        int free=HousePanel.Spaces-circuits.Sum(c=>c.Poles);
        void Changed(bool ok)
        {
            if(ok)Refresh();else Say();
        }
        Pair(d.On?"Main on · turn off":"Main off · turn on",()=>Changed(session.Toggle(d.Id,-1)),"Power",ShowPower);
        Heading($"Circuits  ·  {free} of 30 spaces free");
        int slot=session.HouseSlot;
        string Space(int n)
        {
            var current=HousePanel.At(d,n);
            return current==null?$"{n}   ·   Empty":$"{n}   ·   {ShortName(current.Name,16)}   ·   {current.Amps} A"+
                (current.Poles==2?"  2P":"");
        }
        var picker=Choice(Enumerable.Range(1,HousePanel.Spaces).Select(Space).ToArray(),slot-1);
        picker.SelectionChanged+=(_,_)=>{
            if(!pane.Children.Contains(picker) || picker.SelectedIndex<0)return;
            session.SelectHouseSlot(d.Id,picker.SelectedIndex+1);Refresh(false);
        };
        var circuit=HousePanel.At(d,slot);
        if(circuit==null)
        {
            var types=HousePanel.Types.Where(t=>t.Poles==1 || slot<=28 && HousePanel.At(d,slot+2)==null).ToArray();
            var breaker=Choice(types.Select(t=>t.Poles==1?$"{t.Amps} A   ·   1 pole   ·   120 V":$"{t.Amps} A   ·   2 poles   ·   240 V").ToArray(),0);
            var name=Entry("Circuit name",$"Circuit {slot}");name.MaxLength=HousePanel.NameLimit;
            ButtonRow($"Add breaker in space {slot}",()=>{
                var type=types[Math.Max(0,breaker.SelectedIndex)];
                Changed(session.InstallCircuit(d.Id,slot,type.Amps,type.Poles,name.Text??""));
            });
            Note(types.Length>2?"A two-pole breaker also occupies the space below. New breakers start off.":
                "Only a single pole fits here. Two poles need two free spaces in the same column.");
        }
        else
        {
            var plates=Board.Parts.Where(p=>p.PanelId==d.Id && p.CircuitSlot==circuit.Slot).ToArray();
            Heading(circuit.Label);Note(circuit.Rating);
            var state=Caption("");pane.Children.Add(state);
            var toggle=ButtonFor("",()=>Changed(session.ToggleCircuit(d.Id,circuit.Slot)));
            pane.Children.Add(toggle);
            refreshHouse+=m=>{
                bool trip=m.HouseTrips.Contains(new(d.Id,circuit.Slot));
                float watts=plates.Sum(p=>m.DeviceW.GetValueOrDefault(p.Id));
                state.Text=trip?"Tripped  ·  Reduce demand, then reset.":!circuit.On?"Off":!d.On?"Main off":
                    !m.Powered.Contains(d.Id)?"No supply":$"{watts:N0} W   ·   {watts/circuit.Volts:0.##} A   ·   {plates.Length} wall plates";
                toggle.Content=trip?"Reset to off":circuit.On?"Turn circuit off":"Turn circuit on";
            };
            var name=Entry("Circuit name",circuit.Name);name.MaxLength=HousePanel.NameLimit;
            Pair("Rename",()=>Changed(session.RenameCircuit(d.Id,circuit.Slot,name.Text??"")),
                "Remove breaker",()=>Changed(session.RemoveCircuit(d.Id,circuit.Slot)));
            if(plates.Length>0)Note("Removing the breaker leaves its outlets unassigned. Their plugs stay attached.");
            void AddPlate(string model)
            {
                if(!session.AddOutlet(d.Id,circuit.Slot,model)){Say();return;}
                session.Fit();Inspect();
            }
            if(circuit.Poles==2)ButtonRow("Add 240 V outlet  ·  14-50R",()=>AddPlate(HousePanel.Large));
            else if(circuit.Amps==20)
            {
                Heading("120 V duplex outlets");
                Pair("Add 5-15R",()=>AddPlate(HousePanel.Duplex),"Add 5-20R",()=>AddPlate(HousePanel.TSlot));
            }
            else ButtonRow("Add 120 V duplex  ·  5-15R",()=>AddPlate(HousePanel.Duplex));
            foreach(var p in plates)
            {
                int used=p.Spec.Ports.Count(port=>Board.At(new(p.Id,port))!=null);
                ButtonRow($"Outlet #{p.Id}  ·  {PlugFit.Family(p,"OUTLET 1")}R  ·  {used}/{p.Spec.Ports.Length} in use",()=>{
                    session.Select(p.Id);session.Fit(true);Inspect();
                });
            }
        }

        Heading("Circuit directory");
        Note("Click a space here or on the open panel to edit it. Click the handle to switch it.");
        for(int row=0;row<15;row++)
        {
            var grid=new Grid();
            for(int column=0;column<2;column++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                int n=row*2+column+1;
                var c=HousePanel.At(d,n);
                var button=ButtonFor($"{n}    +",()=>{session.SelectHouseSlot(d.Id,n);Refresh(false);});
                button.FontSize=12;
                button.Padding=new Thickness(3,4,3,4);
                if(n==slot || c!=null && c==circuit)
                {
                    button.Background=UiTheme.Ink;
                    button.Foreground=UiTheme.Paper;
                }
                if(c!=null)refreshHouse+=m=>{
                    string label=c.Slot!=n?$"↳ {c.Slot}":ShortName(c.Name,9);
                    string mode=m.HouseTrips.Contains(new(d.Id,c.Slot))?"TRIP":c.On?"On":"Off";
                    button.Content=$"{n}  {label}  {mode}";
                };
                Grid.SetColumn(button,column);grid.Children.Add(button);
            }
            pane.Children.Add(grid);
        }
        UpdateMeters();
    }

    void EditWallOutlet(BoardPart plate)
    {
        var choices=Board.Parts.Where(HousePanel.IsPanel)
            .SelectMany(p=>(p.Circuits??[]).Where(c=>c.Accepts(plate.Model)).Select(c=>(Panel:p,Circuit:c))).ToList();
        int index=choices.FindIndex(x=>x.Panel.Id==plate.PanelId && x.Circuit.Slot==plate.CircuitSlot);
        if(index>=0)
        {
            var (panel,circuit)=choices[index];
            Heading($"Panel #{panel.Id}   ·   {circuit.Label}");
            var label=Caption("");pane.Children.Add(label);
            refreshHouse=m=>label.Text=m.HouseTrips.Contains(new(panel.Id,circuit.Slot))?"Tripped  ·  Open the circuit to reset.":
                !panel.On?"Main off":!circuit.On?"Breaker off":circuit.Rating;
            ButtonRow("View circuit and add outlets",()=>{
                session.SelectHouseSlot(panel.Id,circuit.Slot);session.Fit(true);Inspect();
            });
        }
        else Heading("Unassigned outlet");
        var link=Choice(["Unassigned",..choices.Select(x=>$"#{x.Panel.Id}   ·   {x.Circuit.Spaces}   ·   {ShortName(x.Circuit.Name,16)}")],index+1);
        ButtonRow("Apply circuit link",()=>{
            if(link.SelectedIndex<0)return;
            int i=link.SelectedIndex-1;
            if(session.LinkOutlet(plate.Id,i<0?0:choices[i].Panel.Id,i<0?0:choices[i].Circuit.Slot))Refresh();
            else Say();
        });
        if(choices.Count==0)
        {
            Note(plate.Model==HousePanel.Large?"Add a two-pole breaker to a house panel.":"Add a compatible single-pole breaker to a house panel.");
            foreach(var p in Board.Parts.Where(HousePanel.IsPanel))
                ButtonRow($"Edit panel #{p.Id}",()=>{session.Select(p.Id);session.Fit(true);Inspect();});
            if(!Board.Parts.Any(HousePanel.IsPanel))ButtonRow("Add house panel",()=>{
                if(!session.Add(EquipmentCatalog.Find(HousePanel.Id))){Say();return;}
                session.Fit(true);Inspect();
            });
        }
        Note("Drag the plate to move it. Drag an appliance plug onto a socket. The circuit link is virtual and follows the plate.");
    }
}
