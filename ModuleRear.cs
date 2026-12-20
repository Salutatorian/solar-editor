using System.Text.Json.Serialization;

namespace SolarEditor;

// Fractions are measured on the upright back of the module, with the top kept up.
record RearSpec(int? Boxes=null,float? Row=null,float? Inset=null,string Side="?",float? Plus=null,float? Minus=null,
                string Note="",bool Edited=false)
{
    [JsonIgnore] public bool EdgeGroup=>Boxes==4;
    [JsonIgnore] public bool HasLengths=>Plus!=null && Minus!=null;
    [JsonIgnore] public bool HasDrawing=>EdgeGroup || Boxes!=null && Row!=null && (Boxes==1 || Inset!=null);
    [JsonIgnore] public bool HasPolarity=>Side is "L" or "R" or "B";
    [JsonIgnore] public string Status=>Edited?"Custom":HasDrawing && HasLengths && HasPolarity?"Sheet + drawing":
        HasDrawing || HasLengths || HasPolarity || Boxes!=null || Plus!=null || Minus!=null?"Partial":"Estimated";
    [JsonIgnore] public string Description
    {
        get
        {
            var missing=new List<string>();
            if(!HasDrawing)missing.Add("box layout");
            if(!HasPolarity)missing.Add("polarity");
            if(!HasLengths)missing.Add("lead length");
            string text=missing.Count==0?(Edited?"User settings.":"Box positions estimated from the drawing."):"Estimated "+string.Join(", ",missing)+".";
            var detail=Note??"";
            int cut=detail.IndexOf("https://",StringComparison.OrdinalIgnoreCase);
            if(cut>=0)detail=detail[..cut].Replace("Box count per ","").Replace("Alternate source for this drawing: ","").TrimEnd();
            return text+(detail==""?"":" "+detail);
        }
    }
    public static float EdgeAt(int index)=>index switch {0=>.165f,1=>.430f,2=>.565f,_=>.818f};
    public static Dictionary<(string,string),RearSpec> Load()
    {
        Dictionary<(string,string),RearSpec> entries=[];
        var assembly=typeof(Module).Assembly;
        var resource=assembly.GetManifestResourceNames().FirstOrDefault(r=>r.EndsWith(".Rear.tsv"));
        if(resource==null)return entries;
        using var rows=new StreamReader(assembly.GetManifestResourceStream(resource)!);
        rows.ReadLine();
        while(rows.ReadLine() is string line)
        {
            var c=line.Split('\t');
            if(c.Length<9)continue;
            float? F(int i)=>float.TryParse(c[i],NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&float.IsFinite(v)?v:null;
            entries[(c[0],c[7].Split('#')[0])]=new((int?)F(1),F(2),F(3),c[4],F(5),F(6),c[8]);
        }
        return entries;
    }
}

partial record Module
{
    [JsonIgnore] public RearSpec RearData=>Rear??Generic;
    static readonly RearSpec Generic=new();
    [JsonIgnore] public string RearStatus=>RearData.Status;
    public float LengthOf(bool plus)=>(plus?Rear?.Plus:Rear?.Minus)??Lead;
}

partial record Unit
{
    [JsonIgnore] public int BoxCount=>Module.Rear?.Boxes??3;
    public Vector3 RearPoint(Face f,float horizontal,float vertical,float depth)
    {
        // A back-view drawing is mirrored when seen from the panel's front.
        float x=(.5f-horizontal)*Module.Width,y=(vertical-.5f)*Module.Height;
        return Landscape?f.Point(-y,x,depth):f.Point(x,y,depth);
    }
    public Vector3 BoxPoint(Face f,int index)
    {
        var r=Module.RearData;
        if(r.EdgeGroup)return RearPoint(f,.966f,RearSpec.EdgeAt(index),-.054f);
        float inset=r.Inset??.18f;
        float x=BoxCount<=1?r.Inset??.5f:inset+(1-2*inset)*index/(BoxCount-1);
        return RearPoint(f,x,r.Row??.5f,-.054f);
    }
    public Vector3 Outward(Face f,bool plus) =>
        Module.RearData.EdgeGroup?(Landscape?-f.U:f.V)*(plus?1:-1):(Landscape?f.V:f.U)*(plus==(Module.Rear?.Side!="R")?1:-1);
    public Vector3 Port(Face panel,bool positive)
    {
        bool left=Module.RearData.EdgeGroup?!positive:positive==(Module.Rear?.Side!="R");
        var p=BoxPoint(panel,left?0:BoxCount-1)-panel.N*.009f;
        float exit=BoxCount==1?Math.Min(.06f,Module.Width*.08f):0;
        // A bulkhead has no flexible lead. Put its mating face outside the box.
        if(Module.LengthOf(positive)==0)exit+=BoxCount==1?.038f:.06f;
        return p+Outward(panel,positive)*exit;
    }
    public Vector3 FreeTip(Face plane,bool plus,Face deck)
    {
        var root=Port(plane,plus);
        float len=Module.LengthOf(plus);
        if(len<=0)return root;
        if((plus?PositiveTip:NegativeTip) is LeadOffset offset)
        {
            var (across,along)=LeadAxes(plane);
            var saved=root+across*offset.Across+along*offset.Along+plane.N*offset.Normal;
            return ParkedTip(root,saved,len,deck);
        }
        var orient=Outward(plane,plus);
        var gravity=Vector3.Normalize(orient*.7f+plane.V*(plus?.42f:-.42f)-plane.N*.09f);
        var tip=root+gravity*Math.Min(len*.78f,.44f);
        return LeadPhysics.Limit(root,tip+deck.N*Math.Max(0,.014f-Vector3.Dot(tip-deck.Center,deck.N)),len);
    }
}
