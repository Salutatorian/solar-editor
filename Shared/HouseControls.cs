namespace SolarEditor;

static partial class HousePanel
{
    // Shared face coordinates in mm, measured from the center of the backboard.
    public const float Pitch=25.4f,First=124,MainY=190,DoorAngle=-2.94f;
    public static readonly Vector3 Pivot=new(-139,0,106);
    public static float RowY(int slot)=>First-Pitch*((slot-1)/2);
    public static int Side(int slot)=>slot%2==1?-1:1;
    public static Vector3 Contact(DeviceSpec spec,int index)
    {
        if((uint)index>=spec.Ports.Length)throw new ArgumentOutOfRangeException(nameof(index));
        return spec.Id switch {
            Id=>new((index-1.5f)*45,-275,80),
            Large=>new(0,0,26),
            _=>new(0,index==0?20:-20,14)};
    }
    public static Vector3 Terminal(DeviceSpec spec,Vector3 center,int index)=>
        center+.001f*(Contact(spec,index)-Vector3.UnitZ*(spec.DepthMm*.5f));

    public static Vector3 Lever(BoardPart p,int slot,bool tripped=false)
    {
        if(slot==0)return new(p.On?-10:10,MainY,98);
        var c=At(p,slot);
        return new(Side(slot)*(tripped?31:c?.On==true?22:40),RowY(c?.Slot??slot)-(c?.Poles==2?Pitch*.5f:0),96);
    }
    public static Vector3 Switch(BoardPart p,int slot,bool tripped=false)=>
        new Vector3(p.X,p.Y,0)+Lever(p,slot,tripped)*.001f;
    public static Vector3 Latch(BoardPart p)
    {
        // The back of the latch is outside the directory card.
        Vector3 at=p.Open?new(129,0,100):new(88,0,111);
        if(p.Open)at=Pivot+Vector3.Transform(at-Pivot,Matrix4x4.CreateRotationY(DoorAngle));
        return new Vector3(p.X,p.Y,0)+at*.001f;
    }
    public static float DoorHit(BoardPart p,Vector3 eye,Vector3 direction)
    {
        // Intersect the open door in its own frame so it picks ahead of any
        // equipment behind it, including in the oblique board camera.
        var pivot=new Vector3(p.X,p.Y,0)+Pivot*.001f;
        var inverse=Matrix4x4.CreateRotationY(-DoorAngle);
        var o=Vector3.Transform(eye-pivot,inverse);
        var d=Vector3.TransformNormal(direction,inverse);
        if(Math.Abs(d.Z)<1e-6f)return float.PositiveInfinity;
        float t=(-.003f-o.Z)/d.Z;
        var v=o+d*t;
        return t>0 && v.X is >=0 and <=.278f && Math.Abs(v.Y)<=.286f?t:float.PositiveInfinity;
    }
}

sealed partial class BoardSession
{
    string OutletHint(BoardPart part)
    {
        if(part.PanelId==0)return $"Outlet #{part.Id}  ·  Unassigned. Select a house circuit.";
        var panel=Visible.Part(part.PanelId);
        var c=HousePanel.At(panel,part.CircuitSlot)!;
        string state=Meter?.HouseTrips.Contains(new(panel.Id,c.Slot))==true?"Tripped":!panel.On?"Main off":!c.On?"Off":
            Meter?.Powered.Contains(part.Id)==true?$"{Meter.DeviceW.GetValueOrDefault(part.Id):N0} W":"No supply";
        return $"Outlet #{part.Id}  ·  Panel #{panel.Id}  ·  {c.Label}  ·  {state}";
    }

    Control? HouseControlAt(BoardPart p,Vector2 at)
    {
        if(Camera.Eye.Z<=.11f)return null;
        if(!p.Interior)
        {
            var latch=HousePanel.Latch(p);
            var hit=PointAt(at,latch.Z)-latch;
            if(Math.Abs(hit.X)<(p.Open?.010f:.032f) && Math.Abs(hit.Y)<.022f)
                return new(p.Id,-7,p.Open?"Close panel door":"Open panel door",latch,.021f);
        }
        if(!p.Open)return null;
        var main=HousePanel.Switch(p,0);
        var delta=PointAt(at,main.Z)-main;
        if(Math.Abs(delta.X)<.018f && Math.Abs(delta.Y)<.023f)
            return new(p.Id,-1,"100 A main  ·  "+(p.On?"On":"Off")+"  ·  Click to switch",main,.018f);

        var v=1000*(PointAt(at,.096f)-new Vector3(p.X,p.Y,0));
        int row=(int)MathF.Floor((HousePanel.First-v.Y)/HousePanel.Pitch+.5f);
        if(row is <0 or >=15 || Math.Abs(v.X) is <2 or >79)return null;
        int slot=2*row+(v.X<0?1:2);
        var c=HousePanel.At(p,slot);
        if(c!=null)
        {
            bool trip=Meter?.HouseTrips.Contains(new(p.Id,c.Slot))==true || Board.Energy?.HouseTrips?.Contains(new(p.Id,c.Slot))==true;
            string label=c.Label+"  ·  "+c.Rating+"  ·  "+(trip?"Tripped":c.On?"On":"Off");
            var handle=HousePanel.Lever(p,slot,trip);
            if(Math.Abs(handle.X-v.X)<11 && Math.Abs(handle.Y-v.Y)<c.Poles*11)
                return new(p.Id,c.Slot-1,label+(trip?"  ·  Reset to off":"  ·  Click to switch"),
                    HousePanel.Switch(p,slot,trip),.011f);
            return new(p.Id,c.Slot-1,label+"  ·  Edit circuit",HousePanel.Switch(p,slot),.011f,EditSpace:c.Slot);
        }
        return new(p.Id,slot-1,$"Space {slot}  ·  Empty  ·  Add breaker",HousePanel.Switch(p,slot),.011f,EditSpace:slot);
    }
}
