namespace SolarEditor;

static class RoofRidge
{
    // Fraction is measured in the horizontal plan, from the left for a front-to-back
    // ridge and from the top for a left-to-right ridge. The first piece keeps the ID.
    public static List<Roof> Split(Roof roof,int nextId,bool alongDepth,float fraction,float pitch)
    {
        if(roof is not {Style:RoofStyle.Outline})
            throw new InvalidOperationException("Draw a roof outline before adding a ridge.");
        if(!float.IsFinite(fraction) || fraction is <=0 or >=1)
            throw new InvalidOperationException("Place the ridge between the two edges.");
        if(!float.IsFinite(pitch) || pitch is <0 or >80)
            throw new InvalidOperationException("Choose a pitch between 0° and 80°.");
        if(Roof.OutlineIssue(roof.Outline) is string problem)throw new InvalidOperationException(problem);

        // A quarter turn makes the cut horizontal and preserves the contour winding.
        var plan=roof.PlanOutline().Select(p=>alongDepth?new Vector2(-p.Y,p.X):new Vector2(p.X,p.Y)).ToList();
        if(plan.Count<3)throw new InvalidOperationException("Check the width and depth of this outline.");
        var across=alongDepth?-roof.South:roof.East;
        var run=alongDepth?roof.East:roof.South;
        float min=plan.Min(p=>p.Y),max=plan.Max(p=>p.Y);
        float cut=(float)(min+((double)max-min)*fraction);
        // Snap an exactly intended corner hit after converting a percentage to metres.
        float nearest=plan.MinBy(p=>Math.Abs(p.Y-cut)).Y;
        if(Math.Abs(cut-nearest)<=(max-min)*1e-7f)cut=nearest;
        if(Math.Min(cut-min,max-cut)<.5f)
            throw new InvalidOperationException("Move the ridge inward so both runs are at least 0.5 m.");

        double area=0;
        for(int i=0;i<plan.Count;i++)
        {
            var a=plan[i];var b=plan[(i+1)%plan.Count];
            area+=(double)a.X*b.Y-(double)a.Y*b.X;
        }
        if(area<0)plan.Reverse();
        float longest=Math.Max(max-cut,cut-min);
        double rise=longest*Math.Tan(pitch*Math.PI/180);
        List<Roof> result=[];
        long next=nextId;
        foreach(int side in new[]{-1,1})
        {
            // New local Y runs downhill from the ridge. Reversing the upper
            // half's two axes keeps both the roof heading and its plan consistent.
            float heading=(float)(((double)roof.Heading%360+(alongDepth?-90:0)+(side<0?180:0)+720)%360);
            var half=plan.Select(p=>new Vector2(side*p.X,side*(p.Y-cut))).ToArray();
            foreach(var piece in Components(half))
            {
                float low=piece.Min(p=>p.X),high=piece.Max(p=>p.X),depth=piece.Max(p=>p.Y);
                if(high-low<.5f || depth<.5f)
                    throw new InvalidOperationException("A ridge section is narrower than 0.5 m. Move the ridge or turn it 90°.");
                float slope=depth==longest?pitch:(float)(Math.Atan(rise/depth)*180/Math.PI);
                if(slope>80)
                    throw new InvalidOperationException("The short side would exceed 80°. Reduce the pitch or move the ridge toward the centre.");
                var center=roof.Origin+across*(side*(low+high)*.5f)+run*(cut+side*depth*.5f);
                if(next==roof.Id)next++;
                if(result.Count>0 && next>int.MaxValue)throw new InvalidOperationException("No roof IDs remain.");
                int id=result.Count==0?roof.Id:(int)next++;
                if(Roof.OutlineIssue(piece) is string issue)
                    throw new InvalidOperationException($"Move the ridge away from the nearest corner. {issue}");
                var section=Roof.FromOutline(id,piece,slope,roof.Height,roof.Finish,roof.Thickness,heading,center.X,center.Z);
                result.Add(section with {PreferredMount=roof.PreferredMount is Rack pref && MountFit.Issue(section,pref)==null?pref:null});
            }
        }
        return result;
    }

    // Clip directed edges to Y >= 0, then close open chains along the actual
    // intervals inside the polygon. Closing each chain independently would
    // bridge a notch or lose an island when the cut crosses more than twice.
    static IEnumerable<List<PlanPoint>> Components(Vector2[] ring)
    {
        const string invalid="Move the ridge slightly away from a corner or overlapping edge.";
        List<(Vector2 A,Vector2 B)> edges=[];
        List<int> starts=[],ends=[];
        for(int i=0;i<ring.Length;i++)
        {
            var a=ring[i];var b=ring[(i+1)%ring.Length];
            if(a.Y<=0 && b.Y<=0)continue;
            if(a.Y<0 || b.Y<0)
            {
                double t=a.Y/((double)a.Y-b.Y);
                var crossing=new Vector2((float)(a.X+t*((double)b.X-a.X)),0);
                if(a.Y<0)a=crossing;else b=crossing;
            }
            if(a.Y==0)starts.Add(edges.Count);
            if(b.Y==0)ends.Add(edges.Count);
            edges.Add((a,b));
        }
        if(ends.Count==0 || starts.Count!=ends.Count)throw new InvalidOperationException(invalid);
        ends.Sort((i,j)=>edges[i].B.X.CompareTo(edges[j].B.X));
        starts.Sort((i,j)=>edges[i].A.X.CompareTo(edges[j].A.X));
        var next=new int[edges.Count];
        for(int i=0;i<edges.Count;i++)next[i]=(i+1)%edges.Count;
        for(int i=0;i<ends.Count;i++)
        {
            if(edges[ends[i]].B.X>edges[starts[i]].A.X)throw new InvalidOperationException(invalid);
            next[ends[i]]=starts[i];
        }
        var used=new bool[edges.Count];
        for(int first=0;first<edges.Count;first++)
        {
            if(used[first])continue;
            List<PlanPoint> piece=[];
            int k=first;
            do
            {
                if(used[k])throw new InvalidOperationException(invalid);
                used[k]=true;
                var (a,b)=edges[k];
                piece.Add(new(a.X,a.Y));
                k=next[k];
                if(b!=edges[k].A)piece.Add(new(b.X,b.Y));
            }while(k!=first);
            yield return piece;
        }
    }
}
