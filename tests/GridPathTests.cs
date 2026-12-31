using SolarEditor;
using static SolarEditor.EnergySimulation;

static class GridPathTests
{
    static BoardPart Part(int id,string model)=>new(id,model,(id-3)*1.1f,0,On:model!="grid");
    static BoardWire Wire(int id,string pin,int target,string end)=>new(new(id,pin),new(target,end),default,[],6);
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("Grid path · "+reason);
    }
    static void Missing(PowerBoard board,string reason,bool wired=true)
    {
        var path=FindGrid(board,1);
        Check(path.Wired==wired && !path.Connected && path.Source==0 && path.LimitW==0 &&
            !string.IsNullOrWhiteSpace(path.Reason),reason);
    }

    public static void Run()
    {
        var l1=Wire(1,"GRID L1",2,"L1");
        var l2=Wire(1,"GRID L2",2,"L2");
        var n=Wire(1,"N",2,"N");
        var pe=Wire(1,"PE",2,"PE");
        var direct=new PowerBoard(new(10,5),[Part(1,"inv-eg4-6000xp"),Part(2,"grid")],[l1,l2,n,pe]);
        Check(direct.Issue()==null && !direct.Part(2).On,"unswitched grid feed validates");
        foreach(var model in new[]{"inv-eg4-6000xp","inv-eg4-12kpv","inv-eg4-18kpv"})
        {
            var board=direct.Replace(Part(1,model)) with {Wires=[l1.Reverse(),l2,n.Reverse(),pe]};
            var path=FindGrid(board,1);
            Check(path.Wired && path.Connected && path.Source==2 && path.Breakers.Length==0 &&
                double.IsPositiveInfinity(path.LimitW),model+" direct, bidirectional leads");
        }
        Missing(direct.Replace(Part(1,"inv-eg4-12000xp")),"unsupported inverter");
        Missing(direct.Replace(direct.Part(1) with {On=false}),"inverter off");
        Missing(direct with {Wires=[n,pe]},"shared pins alone do not select grid",false);
        Missing(direct with {Wires=[Wire(1,"GEN L1",2,"L1"),Wire(1,"GEN L2",2,"L2"),n,pe]},"GEN inputs",false);
        foreach(var line in new[]{l1,l2})Missing(direct with {Wires=[line with {To=null}]},"loose "+line.From.Name);
        foreach(var lost in direct.Wires)
            Missing(direct with {Wires=direct.Wires.Where(w=>w!=lost).ToArray()},"missing "+lost.From.Name);
        Missing(direct with {Wires=[l1,l2]},"absent neutral and earth");
        Missing(direct with {Wires=[l1 with {To=l2.To},l2 with {To=l1.To},n,pe]},"crossed phases");
        var two=direct with {Parts=[..direct.Parts,Part(3,"grid")]};
        foreach(var moved in two.Wires)
            Missing(two with {Wires=two.Wires.Select(w=>w==moved?w with {To=new(3,w.To!.Value.Name)}:w).ToArray()},
                "mixed grid sources at "+moved.From.Name);

        var switched=direct with {
            Parts=[..direct.Parts,Part(3,"schneider-a9f74416"),Part(4,"schneider-a9f74170")],
            Wires=[Wire(2,"L1",3,"AC IN L1"),Wire(3,"AC OUT L1",1,"GRID L1"),
                Wire(2,"L2",3,"AC IN L2"),Wire(3,"AC OUT L2",4,"AC IN L"),Wire(1,"GRID L2",4,"AC OUT L"),
                Wire(2,"N",3,"AC IN N"),Wire(3,"AC OUT N",1,"N"),pe]};
        var via=FindGrid(switched,1);
        Check(switched.Issue()==null && via.Connected && via.Source==2 && via.LimitW==120 &&
            via.Breakers.Order().SequenceEqual([3,4]),"shared poles counted once and weakest line limit");
        foreach(int id in new[]{3,4})
        {
            Missing(switched.Replace(switched.Part(id) with {On=false}),"open breaker "+id);
            Missing(switched.Replace(switched.Part(id) with {OffMask=1}),"tripped breaker "+id);
        }
        foreach(string model in new[]{"generator","load"})
            Missing(switched.Replace(Part(2,model)),model+" behind AC breaker");
        Missing(switched with {Wires=[l1,l2,pe,Wire(2,"N",3,"AC IN N"),Wire(3,"AC OUT N",1,"N")],
            Parts=[..direct.Parts,switched.Part(3) with {On=false}]},"open neutral path");

        foreach(string model in new[]{"load","ac-load","distribution-4-meter","daier-pop-4-20a-meter","rv-service",HousePanel.Id})
        {
            var receiver=Part(3,model);
            string prefix=model is "load" or "ac-load"?"":"AC IN ";
            BoardWire Input(string pin,string end)=>Wire(1,pin,3,prefix+end);
            BoardWire[] lines=receiver.Spec.Ports.Contains(prefix+"L")?[Input("LOAD L2","L")]:
                [Input("LOAD L1","L1"),Input("LOAD L2","L2")];
            var shared=direct with {Parts=[..direct.Parts,receiver],Wires=[l1,l2,Input("N","N"),Input("PE","PE"),..lines]};
            Check(FindGrid(shared,1).Connected && FindGrid(shared.Replace(receiver with {On=false}),1).Connected,
                model+" uses the shared inverter N and PE");
            Missing(shared with {Wires=shared.Wires[..^1]},model+" incomplete LOAD circuit");
            Missing(shared with {Wires=[..shared.Wires,Wire(2,"N",3,"N") with {To=null}]},model+" loose grid N");
        }
        var branch=direct with {Parts=[..direct.Parts,Part(3,"ac-load"),Part(4,"schneider-a9f74216") with {On=false}],
            Wires=[l1,l2,Wire(1,"LOAD L1",4,"AC IN L"),Wire(4,"AC OUT L",3,"L"),
                Wire(1,"N",4,"AC IN N"),Wire(4,"AC OUT N",3,"N"),Wire(1,"PE",3,"PE")]};
        var openBranch=FindGrid(branch,1);
        Check(branch.Issue()==null && openBranch.Connected && openBranch.Breakers.Length==0,
            "opening the load breaker does not interrupt grid import");
        Missing(branch with {Parts=[..branch.Parts,Part(5,"inv-eg4-18kpv")],
            Wires=branch.Wires.Select(w=>w.From==new Jack(1,"LOAD L1")?w with {From=new(5,"LOAD L1")}:w).ToArray()},
            "shared return with another inverter");
    }
}
