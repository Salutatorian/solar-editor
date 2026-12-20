using System.Text.Json.Serialization;

namespace SolarEditor;

partial record Unit
{
    // Local metres from the box's cable exit. Keep unparked units out of the save diff.
    public readonly record struct LeadOffset(float Across,float Along,float Normal);
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public LeadOffset? PositiveTip {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public LeadOffset? NegativeTip {get;init;}

    (Vector3 Across,Vector3 Along) LeadAxes(Face plane) =>
        Landscape ? (plane.V,-plane.U) : (plane.U,plane.V);

    public Unit WithFreeTip(Face deck,bool plus,Vector3 point)
    {
        float length=Module.LengthOf(plus);
        if(length<=0 || !float.IsFinite(length))return ClearFreeTip(plus);
        var plane=Plane(deck);
        var root=Port(plane,plus);
        var delta=ParkedTip(root,point,length,deck)-root;
        var (across,along)=LeadAxes(plane);
        var offset=new LeadOffset(Vector3.Dot(delta,across),Vector3.Dot(delta,along),Vector3.Dot(delta,plane.N));
        return plus ? this with { PositiveTip=offset } : this with { NegativeTip=offset };
    }

    public Unit ClearFreeTip(bool plus) =>
        plus ? this with { PositiveTip=null } : this with { NegativeTip=null };

    static Vector3 ParkedTip(Vector3 root,Vector3 point,float length,Face deck)
    {
        // A bare panel can have a cable exit below the plug's clearance. Reserve
        // the necessary vertical travel before limiting sideways reach.
        var tip=LeadPhysics.Limit(root,point,length);
        float rise=.014f-Vector3.Dot(root-deck.Center,deck.N);
        float height=Vector3.Dot(tip-root,deck.N);
        if(height>=rise)return tip;
        if(rise>=length)return root+deck.N*length;
        var delta=point-root;
        var sideways=delta-deck.N*Vector3.Dot(delta,deck.N);
        float reach=MathF.Sqrt(Math.Max(0,length*length-rise*rise));
        return root+deck.N*rise+LeadPhysics.Limit(Vector3.Zero,sideways,reach);
    }
}
