using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace SolarEditor;

partial class Studio
{
    Plug? lastDrag, lastTarget;
    readonly List<PlugPose> shownPlugs=[];
    PlugPose? heldPose;
    Vector3 wireDetailEye;
    bool wireMeshDirty=true,showSigns=true;
    Action<bool>? couplingPreview;
    void PreviewCoupling(bool engaged)=>couplingPreview?.Invoke(engaged);

    void InvalidateWires()
    {
        socketsDirty=wireMeshDirty=true;
        if(tool!=Tool.Wiring)
        {
            renderer.WiringLayer(null,false);
            renderer.WiringLayer(null,true);
            lastDrag=lastTarget=null;shownPlugs.Clear();sockets.Clear();heldPose=null;couplingPreview=null;
        }
    }
    PlugPose ShapeOf(Plug a)
    {
        var deck=project.Surface(a.Unit);
        return Scene.LoosePose(a.Root,a.Tip,a.Unit.Outward(a.Unit.Plane(deck),a.Plus),deck.N,a.Plus,a.Length,1);
    }
    void UpdateWireMeshes()
    {
        var target=dropIssue==null?receiver:null;
        if(wireMeshDirty || lastDrag!=dragged || lastTarget!=target ||
            project.Units.Count>30 && Vector3.DistanceSquared(wireDetailEye,project.Camera.Eye)>2.25f)
        {
            shownPlugs.Clear();
            var stationary=new Scene();
            CollectSockets();
            var eye=wireDetailEye=project.Camera.Eye;
            foreach(var cable in project.Cables)
            {
                if(grip?.Cable==cable)continue;
                bool near=project.Cables.Count<=30 || cable.Positive==selected || cable.Negative==selected ||
                    project.Route(cable).Any(p=>Vector3.DistanceSquared(eye,p)<16);
                stationary.CableAssembly(project,cable,near,1);
            }
            foreach(var (plug,pose) in sockets)
            {
                if(plug==dragged || plug==target)continue;
                var u=plug.Unit;
                shownPlugs.Add(pose);
                bool detail=project.Units.Count<=30 || u.Id==selected || Vector3.DistanceSquared(eye,pose.Tip)<9;
                stationary.LooseWire(pose,plug.Root,plug.Length,project.Surface(u),detail,owner:u);
            }
            renderer.WiringLayer(stationary,false);
            wireMeshDirty=false;lastDrag=dragged;lastTarget=target;
        }
        heldPose=null;
        if(pulled!=null)
        {
            var wire=new Scene();
            wire.CableAssembly(project,pulled,true,1);
            renderer.WiringLayer(wire,true);
            return;
        }
        if(dragged is not Plug a){renderer.WiringLayer(null,true);return;}
        var live=new Scene();
        if(target!=null)
        {
            // The release will keep exactly this curve and these coupled joints.
            live.CableAssembly(project,pendingConnection??Connection(a,target),true,1);
        }
        else
        {
            var deck=project.Surface(a.Unit);
            float free=Remaining(a,out var origin);
            var shape=Scene.LoosePose(origin,wireTip,a.Unit.Outward(a.Unit.Plane(deck),a.Plus),deck.N,a.Plus,free,1);
            heldPose=shape;
            List<Vector3>? prefix=null;
            if(guides.Count>0)
            {
                prefix=[a.Root];
                for(int i=0;i<guides.Count;i++)
                {
                    var pt=project.Position(guides[i]);
                    if(i<guides.Count-1)prefix.Add(pt);
                    var normal=project.Surface(guides[i].RoofId,guides[i].Side).N;
                    live.WireTube([pt-normal*.014f,pt+normal*.014f],.009f,8);
                }
            }
            live.LooseWire(shape,origin,free,deck,true,Extra>0?a.Length:-1,prefix,a.Unit);
        }
        renderer.WiringLayer(live,true);
    }

    void FocusPlugs()
    {
        if(project.Units.All(u=>u.Empty)){Notice("Place a panel to inspect its leads.");return;}
        var plugs=new List<Plug>();
        foreach(var u in project.Units.Where(u=>!u.Empty))
            foreach(var sign in new[]{true,false})
                if(!Occupied(u.Id,sign))plugs.Add(Lead(u,sign));
        var focus=project.Camera.Target;
        var first=plugs.OrderBy(p=>Vector3.DistanceSquared(focus,p.Tip)).FirstOrDefault();
        if(first==null)return;
        var other=plugs.Where(p=>p.Plus!=first.Plus && p.Unit.Id!=first.Unit.Id)
            .MinBy(p=>Vector3.DistanceSquared(p.Tip,first.Tip));
        var at=first.Tip;
        float range=.58f;
        if(other!=null && Vector3.Distance(first.Tip,other.Tip)<.63f)
        {
            at=(first.Tip+other.Tip)*.5f;
            range=Math.Clamp((Vector3.Distance(first.Tip,other.Tip)+.19f)*2.1f,.65f,2.6f);
        }
        LookAtCoupler(at,project.Surface(first.Unit),range);
    }
    void FocusCable(Cable cable)
    {
        var line=project.WirePath(cable);
        var joint=project.Joints(cable,line).FirstOrDefault();
        LookAtCoupler(joint.Center,project.Surface(project.Units.First(u=>u.Id==cable.Positive)),.39f);
    }
    void LookAtCoupler(Vector3 at,Face deck,float distance)
    {
        var back=Vector3.Normalize(deck.N+deck.V*.37f+deck.U*.18f);
        var pitch=Math.Clamp(MathF.Asin(back.Y)/Rad,-89,89);
        var yaw=MathF.Atan2(back.X,back.Z)/Rad;
        project.Camera=new(yaw,pitch,distance,at.X,at.Y,at.Z);
        wireMeshDirty=true;QueueDraw();
    }
}
