namespace SolarEditor;

// Each support owns its local part of a long run. LeadIn keeps the stock
// boundaries measured from the left end of the entire row, even after reload.
sealed record Extrusion(float Length=0,float Offset=0,float Stock=0,float LeadIn=0)
{
    public static bool Allowed(Support type)
    {
        var hardware=ClampHardware.SystemOf(type);
        return !hardware.Fixed() && hardware!=ClampSystem.Pedestal;
    }

    public static float Automatic(Unit host)=>host.Width+.1f;
    public float Size(Unit host)=>Length==0?Automatic(host):Length;
    public static (float Left,float Right) Bounds(Unit host)
    {
        if(host.Mount.Rail is not Extrusion cut)
        {
            float halfWidth=host.Width/2+(Allowed(host.Mount.Type)?.05f:0);
            return (-halfWidth,halfWidth);
        }
        var half=cut.Size(host)/2;
        return (cut.Offset-half,cut.Offset+half);
    }

    public string? Issue(Unit host,Face deck)
    {
        if(!Allowed(host.Mount.Type))return "This attachment uses fixed points instead of a rail.";
        if(!float.IsFinite(Length) || !float.IsFinite(Offset) || !float.IsFinite(Stock) || !float.IsFinite(LeadIn) ||
           Length!=0 && Length is <.05f or >500f || Stock!=0 && Stock is <.05f or >500f ||
           Math.Abs(Offset)>250 || LeadIn is <0 or >500)
            return "Check rail length, offset and stock size.";
        var (left,right)=Bounds(host);
        float feet=host.Width*host.Mount.Span/2;
        bool Reaches(float x)=>Pieces(left,right).Any(p=>x>=p.Left-.00003f && x<=p.Right+.00003f);
        if(!Reaches(-feet) || !Reaches(feet))
            return "The cut would miss a support. Keep both feet under the rail or reduce the foot span.";
        float row=host.Footprint*host.Mount.RailGap/2;
        foreach(int sign in new[]{-1,1})
            if(!deck.Contains(host.X+Offset,host.Y+sign*row,Size(host),.045f))
                return "A rail crosses the roof edge or a cutout. Shorten or shift the extrusion.";
        return null;
    }

    // Real cuts interrupt the visible channel. A boundary between co-linear
    // supports in one continuous length is not a cut.
    public IEnumerable<(float Left,float Right)> Pieces(float left,float right)
    {
        if(Stock<=0){yield return (left,right);yield break;}
        const float kerf=.001f;
        int index=(int)MathF.Floor(LeadIn/Stock);
        for(;index<21000;index++)
        {
            float start=left+(index*Stock-LeadIn);
            if(start>=right)yield break;
            float end=left+((index+1)*Stock-LeadIn);
            var a=Math.Max(left,start+(index>0?kerf:0));
            var b=Math.Min(right,end-kerf);
            if(b>a+.00003f)yield return (a,b);
            if(end>=right)yield break;
        }
    }

    public static Unit[] Row(Project scene,Unit host)=>scene.Units
        .Where(u=>u.HasMount && u.RoofId==host.RoofId && u.Side==host.Side && u.Mount.Type==host.Mount.Type &&
            Math.Abs(u.Mount.Tilt-host.Mount.Tilt)<.001f && Math.Abs(u.Y-host.Y)<.0005f &&
            Math.Abs(u.Height*u.Mount.RailGap-host.Height*host.Mount.RailGap)<.001f &&
            Math.Abs((u.Mount.Lift+u.HalfRise)-(host.Mount.Lift+host.HalfRise))<.0005f)
        .OrderBy(u=>u.X).ToArray();

    public static float Span(Unit[] row)=>row[^1].X-row[0].X+(row[^1].Width+row[0].Width)/2+.1f;
    // Recover the complete editable length only while all portions still meet.
    public static Extrusion? Combined(Unit[] row)
    {
        if(row.Length<2 || row[0].Mount.Rail is not Extrusion first)return null;
        float start=row[0].X+first.Offset-first.Length/2,total=0;
        foreach(var member in row)
        {
            if(member.Mount.Rail is not Extrusion part || part.Length<=0 ||
               Math.Abs(part.Stock-first.Stock)>.00003f || Math.Abs(part.LeadIn-total)>.0001f ||
               Math.Abs(member.X+part.Offset-part.Length/2-start-total)>.0001f)return null;
            total+=part.Length;
        }
        float center=(row[0].X-row[0].Width/2+row[^1].X+row[^1].Width/2)/2;
        return new(total,start+total/2-center,first.Stock);
    }

    public static void Apply(Project scene,Unit[] row,Extrusion? spec)
    {
        if(row.Length==0)return;
        var center=(row[0].X-row[0].Width/2+row[^1].X+row[^1].Width/2)/2;
        float length=spec is {Length:>0}?spec.Length:Span(row);
        float begin=center+(spec?.Offset??0)-length/2;
        float left=begin;
        for(int i=0;i<row.Length;i++)
        {
            var member=row[i];
            var right=i==row.Length-1?begin+length:
                (member.X+member.Width/2+row[i+1].X-row[i+1].Width/2)/2;
            if(spec!=null && right-left<.04999f)throw new InvalidOperationException("The cut misses a rack in this row.");
            var rail=spec==null || row.Length==1?spec:
                spec with {Length=right-left,Offset=(right+left)/2-member.X,LeadIn=left-begin};
            int index=scene.Units.FindIndex(u=>u.Id==member.Id);
            scene.Units[index]=member with {Mount=member.Mount with {Rail=rail}};
            left=right;
        }
    }
}
