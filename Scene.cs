using System.Runtime.InteropServices;
namespace SolarEditor;

[StructLayout(LayoutKind.Sequential)]
readonly record struct Vertex(Vector3 Point,Vector3 Normal,Vector3 Color,Vector2 UV,float Kind);

partial class Scene
{
    public readonly List<Vertex> Vertices=[];
    public readonly List<int> Indices=[];
    static readonly Vector3 Metal=new(.62f,.64f,.65f), Trim=new(.195f,.205f,.215f), Black=new(.075f,.082f,.09f);
    static readonly Vector3 Concrete=new(.72f);
    static readonly Vector3 Highlight=new(.98f);
    static float Sign(int i)=>i==0?-1:1;

    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,Vector3 color,int material=0)
    {
        int k=Vertices.Count;
        Vertices.Add(new(a,normal,color,new(0,0),material));
        Vertices.Add(new(b,normal,color,new(1,0),material));
        Vertices.Add(new(c,normal,color,new(1,1),material));
        Vertices.Add(new(d,normal,color,new(0,1),material));
        Indices.Add(k); Indices.Add(k+1); Indices.Add(k+2);
        Indices.Add(k); Indices.Add(k+2); Indices.Add(k+3);
    }

    void Box(Vector3 p,Vector3 u,Vector3 v,Vector3 n,float width,float length,float thickness,Vector3 color,int kind=0)
    {
        Vector3 x=u*width/2,y=v*length/2,z=n*thickness/2;
        Quad(p-x-y+z,p+x-y+z,p+x+y+z,p-x+y+z,n,color,kind);
        Quad(p-x-y-z,p+x-y-z,p+x+y-z,p-x+y-z,-n,color,kind);
        Quad(p-x-y-z,p+x-y-z,p+x-y+z,p-x-y+z,-v,color,kind);
        Quad(p-x+y-z,p+x+y-z,p+x+y+z,p-x+y+z,v,color,kind);
        Quad(p-x-y-z,p-x+y-z,p-x+y+z,p-x-y+z,-u,color,kind);
        Quad(p+x-y-z,p+x+y-z,p+x+y+z,p+x-y+z,u,color,kind);
    }
    void Block(Face f,float x,float y,float z,float w,float h,float t,Vector3 color,int kind=0) =>
        Box(f.Point(x,y,z),f.U,f.V,f.N,w,h,t,color,kind);
    void Beam(Vector3 a,Vector3 b,float radius,Vector3 color,int sides=8)
    {
        if ((b-a).LengthSquared()<1e-10f)return;
        var axis=(b-a).Normalized();
        var u=Vector3.Cross(axis,Math.Abs(axis.Y)>.96f?Vector3.UnitX:Up).Normalized()*radius;
        var v=Vector3.Cross(axis,u);
        var prev=u;
        for(int i=1;i<=sides;i++)
        {
            float angle=i*MathF.Tau/sides;
            var next=u*MathF.Cos(angle)+v*MathF.Sin(angle);
            Quad(a+prev,a+next,b+next,b+prev,(prev+next).Normalized(),color);
            Quad(b,b+prev,b+next,b,axis,color);
            prev=next;
        }
    }
    void Outline(Face f,Vector3 color,float z)
    {
        if(f.Boundary is { } ring)
        {
            for(int i=0;i<ring.Length;i++)
            {
                var p=ring[i];var q=ring[(i+1)%ring.Length];
                Beam(f.Point(p.X,p.Y,z),f.Point(q.X,q.Y,z),.016f,color,5);
            }
            return;
        }
        var a=f.Point(-f.Ridge/2,-f.H/2,z);
        var b=f.Point(f.Ridge/2,-f.H/2,z);
        var c=f.Point(f.W/2,f.H/2,z);
        var d=f.Point(-f.W/2,f.H/2,z);
        Beam(a,b,.016f,color,5); Beam(b,c,.016f,color,5);
        Beam(c,d,.016f,color,5); Beam(d,a,.016f,color,5);
    }
    void RoofDeck(Face f)
    {
        var r=f.Roof;
        float w=f.W/2, h=f.H/2, top=f.Ridge/2;
        var a=f.Point(-top,-h); var b=f.Point(top,-h);
        var c=f.Point(w,h); var d=f.Point(-w,h);
        var shade=r.Cover.Pattern switch {
            Finish.StandingSeam=>new Vector3(.43f,.446f,.458f), Finish.Shingle=>new(.32f,.325f,.33f),
            Finish.Tile=>new(.54f,.495f,.46f), _=>Concrete };
        int kind=r.Cover.Pattern switch {Finish.Shingle=>5,Finish.Tile=>6,_=>0};
        var down=Up*(r.Thickness/Math.Max(.1f,f.N.Y));
        if(f.Boundary is { } ring){OutlineDeck(f,ring,shade,kind,down);return;}
        if(r.Cover.Pattern==Finish.Corrugated)
        {
            int divisions=(int)Math.Ceiling(f.W/.068f)*10;
            Vector3 Edge(int i,bool high)
            {
                float x=f.W*i/divisions-w;
                float len=top>=w || Math.Abs(x)<=top?f.H:f.H*(w-Math.Abs(x))/(w-top);
                float z=.009f*(1+MathF.Cos(i*MathF.Tau/10));
                return f.Point(x,high?h-len:h,z);
            }
            for(int i=0;i<divisions;i++)
            {
                var left=Edge(i,false);var right=Edge(i+1,false);
                var upperLeft=Edge(i,true);var upperRight=Edge(i+1,true);
                var normal=Vector3.Cross(f.V,right-left).Normalized();
                Quad(left,right,upperRight,upperLeft,normal,shade);
                Quad(left-down,right-down,upperRight-down,upperLeft-down,-normal,shade*.8f);
                Quad(left,right,right-down,left-down,f.V,Trim);
                Quad(upperLeft,upperRight,upperRight-down,upperLeft-down,-f.V,Trim);
            }
            return;
        }
        Quad(a,b,c,d,f.N,shade,kind);
        Quad(a-down,b-down,c-down,d-down,-f.N,Trim);
        Quad(a,b,b-down,a-down,-f.V,shade*.76f);
        Quad(b,c,c-down,b-down,f.U,shade*.76f);
        Quad(c,d,d-down,c-down,f.V,shade*.76f);
        Quad(d,a,a-down,d-down,-f.U,shade*.76f);
        Block(f,0,h-.005f,.008f,f.W+.035f,.05f,.035f,Trim);
        if (top>.005f) Block(f,0,-h+.025f,.012f,top*2+.02f,.09f,.04f,Trim);
        if(r.Cover.Pattern==Finish.Tin)
        {
            int ribs=(int)Math.Ceiling(f.W/.19f);
            for(int i=1;i<ribs;i++)
            {
                float x=f.W*i/ribs-w;
                float len=top>=w || Math.Abs(x)<=top?f.H:f.H*(w-Math.Abs(x))/(w-top);
                Block(f,x,h-len/2,.008f,.028f,len,.016f,shade*.86f);
                Block(f,x,h-len/2,.017f,.024f,len,.004f,shade);
            }
        }
        if (r.Cover.Pattern==Finish.StandingSeam)
        {
            int strips=(int)MathF.Ceiling(f.W/.445f);
            for(int i=1;i<strips;i++)
            {
                float x=f.W*i/strips-w;
                float len=top>=w || Math.Abs(x)<=top?f.H:f.H*(w-Math.Abs(x))/(w-top);
                Block(f,x,h-len/2,.014f,.017f,len,.028f,shade*.83f);
                Block(f,x,h-len/2,.03f,.024f,len,.006f,shade*1.2f);
            }
        }
    }

    void SurfaceGeometry(Roof r)
    {
        if(r.Style==RoofStyle.Carport){CarportGeometry(r);return;}
        if(r.Style!=RoofStyle.Balcony)
        {
            foreach(var surface in r.Faces()) RoofDeck(surface);
            return;
        }
        var u=r.East;var v=r.South;
        float w=r.Width, d=r.Depth;
        void Part(float x,float y,float z,float sx,float sy,float sz,Vector3 color)=>
            Box(r.Origin+u*x+v*y+Up*z,u,v,Up,sx,sy,sz,color);
        Part(0,0,-r.Thickness/2,w,d,r.Thickness,Concrete);
        int posts=(int)MathF.Ceiling(w/.13f);
        for(int i=0;i<=posts;i++) Part(w*(i/(float)posts-.5f),d/2,.61f,.02f,.03f,1.22f,Trim);
        Part(0,d/2,1.23f,w+.05f,.075f,.066f,Trim);
        for(int i=0;i<2;i++)
        {
            Part(Sign(i)*w/2,0,1.23f,.075f,d,.066f,Trim);
            for(float j=.12f;j<d;j+=.13f) Part(Sign(i)*w/2,d/2-j,.61f,.02f,.03f,1.22f,Trim);
        }
    }

    public Scene() { }

    void Hardware(Unit unit,Face deck,Face f,bool focus,ClampTracks tracks,bool detailed)
    {
        var rack=unit.Mount;
        if(MountFit.Adjustable(rack.Type))
        {
            AdjustableFrame(unit,deck,f,detailed,focus,tracks);
            return;
        }
        var extensions=tracks.Extensions;
        Scene? detail=null;
        if(detailed && rack.Type!=Support.BalconyHook)
        {
            detail=new Scene();
            detail.AttachmentGeometry(rack,false,true);
        }
        float gap=f.H*rack.RailGap/2;
        var accent=focus?Highlight:Metal;
        for(int row=0;row<2;row++)
        {
            float y=Sign(row)*gap;

            var channel=ClampHardware.SystemOf(rack.Type);
            if(channel.Fixed())Block(f,0,y,-.064f,f.W,.045f,.04f,accent);
            else if(channel!=ClampSystem.Pedestal)
                foreach(var run in tracks.For(unit.Id,row))LayoutRail(f,run.Left,run.Right,y,accent);
            for(int col=0;col<2;col++)
            {
                float x=channel==ClampSystem.Pedestal?ClampTracks.PedestalX(f,extensions,unit.Id,row,col==0?-1:1):Sign(col)*f.W*rack.Span/2;
                if(channel==ClampSystem.Pedestal)LayoutRail(f,x-.042f,x+.042f,y,accent);
                var tip=f.Point(x,y,-.064f);
                var local=deck.Local(tip);
                float step=rack.Type switch {
                    Support.CorrugatedSaddle when deck.Roof.Cover.Pattern==Finish.Corrugated=>.068f,
                    Support.MiniRail or Support.RibBracket when deck.Roof.Cover.Pattern==Finish.Tin=>.19f,
                    Support.SeamClamp when deck.Roof.Cover.Pattern==Finish.StandingSeam=>.445f,
                    _=>0};
                float crest=0;
                if(step>0)
                {
                    float pitch=deck.W/MathF.Ceiling(deck.W/step);
                    local.X=pitch*MathF.Round((local.X+deck.W/2)/pitch)-deck.W/2;
                    if(rack.Type!=Support.SeamClamp)crest=.018f;
                }
                var foot=deck.Point(local.X,local.Y,crest);
                if(deck.Roof.Style==RoofStyle.Carport)CarportFoot(deck,local);
                void Pad(float dx,float dy,float z,float width,float length,float h,Vector3 color)=>
                    Block(deck,local.X+dx*rack.FootWidth/.1f,local.Y+dy*rack.FootLength/.08f,z+crest,width*rack.FootWidth/.1f,length*rack.FootLength/.08f,h,color);
                if(detail!=null)
                {
                    var basePoint=foot;
                    if(rack.Type==Support.CrossRail)basePoint+=deck.V*(.036f*rack.FootLength/.08f+.026f);
                    if(rack.Type==Support.FlashFoot)basePoint+=deck.V*(.030f*rack.FootLength/.08f+.026f);
                    if(rack.Type==Support.TileHook)basePoint-=deck.V*(.050f*rack.FootLength/.08f);
                    int start=Vertices.Count;
                    Vector3 Rotate(Vector3 p)=>deck.U*p.X+deck.N*p.Y+deck.V*p.Z;
                    foreach(var v in detail.Vertices)Vertices.Add(v with {Point=basePoint+Rotate(v.Point),Normal=Rotate(v.Normal)});
                    foreach(var index in detail.Indices)Indices.Add(start+index);
                    float top=rack.Type switch {
                        Support.SeamClamp=>.068f, Support.TPost=>.085f, Support.TileHook=>.09f,
                        Support.FlashFoot=>.039f, Support.MiniRail=>.042f, Support.CorrugatedSaddle=>.03f,
                        Support.BondedBase=>.118f, Support.Stanchion=>.16f, Support.Ballast=>.14f,
                        Support.Tripod=>.052f, Support.GroundPost=>.04f, _=>.012f};
                    var railFoot=f.Point(x,y,-.082f);
                    var connection=foot+deck.N*top;
                    if((connection-railFoot).Length()>.002f)
                        Beam(connection,railFoot,rack.Type==Support.GroundPost?.033f:.012f,Metal,10);
                }
                else switch(rack.Type)
                {
                    case Support.RibBracket:
                        Pad(0,0,.009f,.072f,.091f,.017f,Metal);
                        for(int k=0;k<2;k++) Pad(Sign(k)*.028f,0,-.006f,.012f,.091f,.029f,Trim);
                        break;
                    case Support.CorrugatedSaddle:
                        Pad(0,0,.011f,.061f,.04445f,.022f,Metal);
                        for(int k=0;k<2;k++) Pad(Sign(k)*.024f,0,.001f,.012f,.04445f,.025f,Trim);
                        break;
                    case Support.BondedBase:
                        Pad(0,0,.003f,.127f,.2032f,.006f,Trim);
                        Pad(0,0,.011f,.127f,.2032f,.010f,Metal);
                        for(int k=0;k<2;k++)Pad(Sign(k)*.043f,0,.063f,.01f,.2032f,.098f,Metal);
                        Pad(0,0,.1146f,.125f,.2032f,.010f,Metal);
                        break;
                    case Support.Stanchion:
                        Pad(0,0,.008f,.23f,.30f,.016f,Trim);
                        Beam(foot,tip,.035f,Metal,12);
                        Pad(0,0,.029f,.1f,.1f,.042f,Metal);
                        break;
                    case Support.TPost:
                        Pad(0,0,.014f,.165f,.067f,.028f,Metal);
                        Block(f,x,y,-.08f,.16f,.074f,.022f,accent);
                        break;
                    case Support.TileHook:
                        Pad(0,-.075f,.015f,.125f,.15f,.019f,Trim);
                        Pad(0,-.077f,.052f,.042f,.025f,.09f,Metal);
                        Pad(0,-.031f,.087f,.042f,.132f,.014f,accent);
                        break;
                    case Support.FlashFoot:
                        Pad(0,0,.006f,.225f,.29f,.012f,Trim);
                        Beam(foot,foot+deck.N*.06f,.055f,Metal);
                        break;
                    case Support.SeamClamp:
                        for(int q=0;q<2;q++) Pad(Sign(q)*.019f,0,.036f,.023f,.089f,.067f,Metal);
                        Pad(0,0,.068f,.074f,.095f,.016f,Trim);
                        break;
                    case Support.Ballast:
                        Pad(0,0,.012f,.29f,.32f,.024f,Black);
                        Pad(0,0,.061f,.26f,.29f,.088f,Concrete);
                        break;
                    case Support.Tripod: case Support.GroundPost:
                        Pad(0,0,.02f,.16f,.17f,.04f,Metal);
                        Beam(foot,f.Point(x,-y,-.082f),.014f,Metal);
                        break;
                    case Support.BalconyHook:
                        if(row==0)
                        {
                            var hook=deck.Point(local.X,-deck.H/2,.035f);
                            Beam(foot,hook,.019f,Metal);
                            Beam(hook,hook-deck.N*.15f,.02f,Metal);
                            Beam(hook-deck.N*.15f,hook-deck.N*.15f+deck.V*.11f,.02f,Trim);
                        }
                        break;
                    default:
                        Pad(.02f,0,.012f,.106f,.085f,.024f,Metal);
                        Pad(-.022f,0,.04f,.016f,.075f,.069f,accent);
                        break;
                }

                if(detail!=null)continue;
                Beam(foot,tip,rack.Type==Support.GroundPost?.043f:.021f,accent,6);
                if(rack.Drilled)
                {
                    var bolt=foot+deck.U*(rack.Type is Support.RibBracket or Support.CorrugatedSaddle?0:.038f);
                    float radius=rack.Diameter/2;
                    var head=bolt+deck.N*rack.Stack;
                    Beam(head-deck.N*rack.Bolt,head,radius,Black,8);
                    Beam(head,head+deck.N*radius*1.5f,radius*1.85f,accent,6);
                }
            }
        }
    }
    internal void PanelFrame(Unit u,Face f,bool selected)
    {
        float top=u.FrontHeight,depth=u.Module.FrameDepth;
        float width=Math.Min(.016f,Math.Min(f.W,f.H)*.25f);
        var edge=selected?Highlight:Metal;
        // A raised frame lip carries the clamp. The glass sits below it.
        Block(f,0,0,top-(depth+.002f)/2,f.W,f.H,depth-.002f,Trim);
        for(int i=0;i<2;i++)
        {
            Block(f,Sign(i)*(f.W-width)/2,0,top-.001f,width,f.H,.002f,edge);
            Block(f,0,Sign(i)*(f.H-width)/2,top-.001f,f.W-2*width,width,.002f,edge);
        }
        float x=f.W/2-width,y=f.H/2-width,z=top-.0015f;
        Quad(f.Point(-x,-y,z),f.Point(x,-y,z),f.Point(x,y,z),f.Point(-x,y,z),
            f.N,Black,u.Landscape?2:1);
    }

    void Panel(Project site,Unit u,Face f,bool selected,bool hide,bool wiring)
    {
        if(!hide && !u.Empty)PanelFrame(u,f,selected);
        if(!u.Empty)
        {
            if(wiring)
            {
                // A cutaway footprint at the roof surface leaves the cable layer exposed.
                var deck=site.Surface(u);
                var trace=new Vector3(.45f);
                for(int edge=0;edge<2;edge++)
                {
                    float x=Sign(edge)*(u.Width-.007f)*.5f;
                    float y=Sign(edge)*(u.Footprint-.007f)*.5f;
                    Block(deck,u.X+x,u.Y,.00025f,.007f,u.Footprint,.0005f,trace);
                    Block(deck,u.X,u.Y+y,.00025f,u.Width,.007f,.0005f,trace);
                }
            }
            bool detail=site.Units.Count<=30 || selected;
            for(int i=0;i<u.BoxCount;i++)JunctionBody(u,f,i,detail);
            if(!wiring)foreach(bool plus in new[]{true,false})
            {
                if(site.Cables.Any(c=>(plus?c.Positive:c.Negative)==u.Id))continue;
                var deck=site.Surface(u);
                var root=u.Port(f,plus);
                float len=u.Module.LengthOf(plus);
                var plug=LoosePose(root,u.FreeTip(f,plus,deck),u.Outward(f,plus),deck.N,plus,len,1);
                LooseWire(plug,root,len,deck,detail,owner:u);
            }
        }
        if(selected && hide && !wiring && !u.Empty)Outline(u.Front(site.Surface(u)),Highlight,0);
    }

    public Scene(Project project,int selected,int roof,bool cutaway,bool wiring,bool grid,int side=0)
    {
        Quad(new(-3000,-.012f,-3000),new(3000,-.012f,-3000),new(3000,-.012f,3000),new(-3000,-.012f,3000),
            Up,new(.935f,.934f,.92f),grid?4:7);
        foreach(var r in project.Roofs)
        {
            SurfaceGeometry(r);
            if(r.Id==roof)foreach(var f in r.Faces().Where(f=>f.Index==side))Outline(f,Black,.024f);
        }
        var tracks=new ClampTracks(project);
        foreach(var u in project.Units)
        {
            var deck=project.Surface(u);
            var plane=u.Plane(deck);
            if(u.HasMount)Hardware(u,deck,plane,(cutaway || u.Empty) && u.Id==selected,tracks,u.Id==selected || project.Units.Count<=12);
            Panel(project,u,plane,u.Id==selected,cutaway,wiring);
        }
        if(project.Clamps.Count>0)
        {
            foreach(var clamp in project.Clamps)
                if(tracks.Resolve(clamp.Key) is ClampSite slot)
                    LayoutClamp(slot,clamp.Seated,clamp.System??tracks.SystemFor(slot.Key),tracks.Contact(slot));
        }
        if(project.Equipment is PowerBoard board)BoardGeometry(board,site:project);
        if(!wiring)foreach(var cable in project.Cables)CableAssembly(project,cable,project.Units.Count<=30,1);
    }
}
