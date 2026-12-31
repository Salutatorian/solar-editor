namespace SolarEditor;

partial class Scene
{
    public void BoardGeometry(PowerBoard board,int selected=0,Project? site=null,bool includeWires=true,int hinged=0,float fraction=-1,EnergyReading? meter=null,int seated=15)
    {
        if(meter==null && site!=null && board.Energy!=null)meter=EnergySimulation.Step(site,board,0);
        int first=Vertices.Count;
        var m=board.Mount;
        var x=Vector3.UnitX;var z=Vector3.UnitZ;
        // Only the editor work surface follows the UI palette. In the site
        // view the mounted board retains its real material in both themes.
        Box(-z*.01f,x,Up,z,m.Width,m.Height,.02f,new(site==null && UiTheme.Dark?.37f:.76f));
        foreach(int side in new[]{-1,1})
        foreach(int rise in new[]{-1,1})
        {
            var p=new Vector3((m.Width/2-.026f)*side,(m.Height/2-.026f)*rise,0);
            Beam(p,p+z*.003f,.008f,Black,12);
            Beam(p+z*.003f,p+z*.005f,.006f,Metal);
            Box(p+z*.005f,x,Up,z,.008f,.0015f,.0005f,Black);
        }
        foreach(var item in board.Parts)
        {
            var spec=item.Spec;
            if(spec.Style=="wireway")DrawWireway(item);
            else if(HousePanel.IsHouse(spec))DrawHouse(item,item.Id==selected,hinged==item.Id?fraction:-1,
                meter==null?board.Energy?.HouseTrips:meter.HouseTrips);
            else if(spec.Style=="appliance")
                DrawAppliance(spec,item.Center,item.Open,item.Id==selected,item.On && meter?.Powered.Contains(item.Id)==true,
                    includeBlades:includeWires,mask:item.OffMask,climate:AirControl.Supports(item)?AirControl.For(item):null);
            else
            {
                int occupied=0;
                if(PlugFit.Hinged(spec))
                    for(int n=1;n<=4;n++)if(board.At(new(item.Id,"OUTLET "+n))!=null)occupied|=1<<(n-1);
                if(hinged==item.Id && fraction>=0)occupied&=seated;
                DrawDevice(spec,item.Center,item.Open,item.Id==selected,item.On,
                    board.Wires.Any(w=>w.From.Device==item.Id||w.To?.Device==item.Id),occupied,item.OffMask,hinged==item.Id?fraction:-1);
            }
            if(item.Id!=selected)continue;
            int before=Vertices.Count;
            var t=item.Center+z*(spec.DepthMm*.0005f+.005f);
            foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})
            {
                var c=t+x*(a*(spec.WidthMm*.0005f+.008f))+Up*(b*(spec.HeightMm*.0005f+.008f));
                Beam(c,c-x*(.018f*a),.002f,Black);
                Beam(c,c-Up*(.018f*b),.002f,Black);
            }
            for(int i=before;i<Vertices.Count;i++)Vertices[i]=Vertices[i] with {Kind=12};
        }
        if(includeWires){BoardCables(board);BoardScreens(board,meter,[]);}
        if(site==null)return;
        var (origin,normal)=m.Pose(site);
        Vector3 across=Vector3.Cross(Up,normal);
        Vector3 Transform(Vector3 v)=>across*v.X+Up*v.Y+normal*v.Z;
        for(int i=first;i<Vertices.Count;i++)
        {
            var v=Vertices[i];
            Vertices[i]=v with {Point=origin+Transform(v.Point),Normal=Transform(v.Normal)};
        }
    }

    public void BoardCables(PowerBoard board,int hotWire=-1)
    {
        var z=Vector3.UnitZ;
        for(int i=0;i<board.Wires.Length;i++)
        {
            var wire=board.Wires[i];var trace=board.Trace(wire);var path=trace.Points;
            float r=board.Jacket(wire);
            // The board uses full-colour jackets. Roof leads retain their short bands.
            var conductor=wire.To is { } mate && mate.Name.EndsWith("L2")?mate.Name:wire.From.Name;
            var paint=conductor switch {
                var p when p.StartsWith("BMS")=>new Vector3(.11f,.48f,.87f),
                var p when p.EndsWith('+')=>new Vector3(.85f,.065f,.043f),
                var p when p.EndsWith('-')=>new Vector3(.075f,.082f,.095f),
                var p when p.EndsWith("PE")=>new Vector3(.12f,.56f,.32f),
                var p when p.EndsWith("N")=>new Vector3(.86f,.86f,.84f),
                var p when p.EndsWith("L2")=>new Vector3(.84f,.049f,.041f),
                var p when p.EndsWith("L1") || p.EndsWith("L")=>new Vector3(.067f,.069f,.076f),
                _=>new Vector3(.24f,.23f,.215f)};
            WireTube(path,r,16,paint);
            foreach(bool start in new[]{true,false})
            {
                Vector3 end=start?path[0]:path[^1];
                var tangent=(start?path[1]:path[^2])-end;
                if(tangent.LengthSquared()<.0000001f)continue;
                var d=Vector3.Normalize(tangent);
                var terminal=start?wire.From:wire.To;
                if(wire.From.Name.StartsWith("BMS"))
                {
                    var u=Vector3.Normalize(Vector3.Cross(d,Math.Abs(d.Y)<.95f?Up:z));var v=Vector3.Cross(d,u);
                    Box(end+d*.007f,u,v,d,.011f,.008f,.014f,new(.51f,.63f,.7f),11);
                    Box(end+d*.016f,u,v,d,.01f,.008f,.008f,paint,11);
                    for(int t=-3;t<=3;t++)Box(end+u*.0012f*t+d*.003f+v*.0041f,u,v,d,.00065f,.0004f,.005f,new(.82f,.62f,.28f),11);
                    Beam(end+d*.019f,end+d*.025f,.004f,paint,12);
                    continue;
                }
                if((terminal==null && wire.From.Name=="PLUG" || terminal is Jack socket && socket.Name.StartsWith("OUTLET ")) && board.Cord(wire) is "14-50" or "TT-30")
                {
                    DrawLargePlug(end,d,board.Cord(wire)=="14-50",terminal==null,r);continue;
                }
                if(terminal==null && wire.From.Name=="PLUG")
                {
                    var u=Vector3.Normalize(Vector3.Cross(d,Math.Abs(d.Y)<.95f?Up:z));var v=Vector3.Cross(d,u);
                    Beam(end,end+d*.024f,.015f,Black,24);
                    Beam(end+d*.024f,end+d*.04f,.007f,Trim,18);
                    for(int t=-1;t<=1;t+=2)Box(end+u*.00635f*t+v*.003f-d*.008f,u,v,d,.0015f,t==-1 && board.Part(wire.From.Device).Model=="vornado-vh2"?.008f:.006f,.016f,new(.88f,.705f,.43f),11);
                    if(board.Cord(wire)!="1-15")Beam(end-v*.008f,end-v*.008f-d*.019f,.0024f,Metal,14);
                    continue;
                }
                if(terminal is Jack outlet && outlet.Name.StartsWith("OUTLET ") && (PlugFit.Hinged(board.Part(outlet.Device).Spec) || board.Part(outlet.Device).Spec.Style is "extension" or "portable-box" or "wall-outlet"))
                {
                    // Plug body sits against the insert. A stepped grip and boot
                    // follow the straight part of the cord before its first bend.
                    Beam(end,end+d*.004f,.017f,Black,24);
                    Beam(end+d*.004f,end+d*.026f,.0155f,Trim,24);
                    for(int band=0;band<4;band++)
                    {
                        var at=end+d*(.007f+.0045f*band);
                        Beam(at,at+d*.002f,.016f,Black,24);
                    }
                    Beam(end+d*.026f,end+d*.034f,.012f,Black,20);
                    Beam(end+d*.034f,end+d*.049f,Math.Max(.006f,r*1.12f),Black,16);
                    continue;
                }
                float sleeve=Math.Min(.009f,tangent.Length()*.79f);
                Beam(end,end+d*sleeve,r*1.16f,Black,16);
                int k=Vertices.Count;
                bool positive=wire.From.Name.EndsWith('+');
                Beam(end+d*(sleeve*.67f),end+d*sleeve,r*1.19f,positive?new(.86f,.05f,.03f):new(.79f),16);
                if(positive)for(int v=k;v<Vertices.Count;v++)Vertices[v]=Vertices[v] with {Kind=11};
                if(!start && wire.To==null)Beam(end,end-d*.007f,r*.68f,Metal,10);
            }
            if(i==hotWire)
            {
                for(int j=0;j<wire.Via.Length;j++)
                {
                    var grip=path[trace.Grips[j]];
                    Beam(grip-z*.005f,grip+z*.005f,r+.005f,Highlight);
                }
            }
        }
    }
}
