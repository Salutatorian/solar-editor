namespace SolarEditor;

partial record PowerBoard
{
    public List<Vector3> Path(BoardWire w)=>Trace(w).Points;
    public record Run(List<Vector3> Points,List<int> Grips,int First,int Last,int DuctStart,int DuctEnd,string? Error);

    // Exact segment vs. inflated case box, including long spans that pass across
    // a narrow breaker without either point falling inside its footprint.
    static bool Hits(Vector3 a,Vector3 b,BoardPart item,float padding)
    {
        var s=item.Spec;
        float near=0,far=1;
        bool InSlab(float v,float change,float size)
        {
            if(Math.Abs(change)<1e-8f)return Math.Abs(v)<=size;
            float x=(-size-v)/change,y=(size-v)/change;
            near=Math.Max(near,Math.Min(x,y));far=Math.Min(far,Math.Max(x,y));
            return near<=far;
        }
        var d=b-a;
        return InSlab(a.Z-s.DepthMm*.0005f,d.Z,s.DepthMm*.0005f+padding)
            && InSlab(a.X-item.X,d.X,s.WidthMm*.0005f+padding)
            && InSlab(a.Y-item.Y,d.Y,s.HeightMm*.0005f+padding);
    }

    Vector3 Clear(Vector3 p,float r)
    {
        p.Z=Math.Max(p.Z,r+.004f);
        foreach(var part in Parts)
            if(Hits(p,p,part,r+.003f))p.Z=Math.Max(p.Z,part.Spec.DepthMm*.001f+r+.008f);
        return p;
    }

    public Run Trace(BoardWire w)
    {
        // Solve a connected route from a stable end. Pulling either plug
        // preserves all geometric bends, even around asymmetric obstructions.
        if(w.To is not Jack to || w.From.Device<=to.Device)return BuildTrace(w);
        var run=BuildTrace(w.Reverse());
        int n=run.Points.Count-1;
        run.Points.Reverse();
        run.Grips.Reverse();
        for(int i=0;i<run.Grips.Count;i++)run.Grips[i]=n-run.Grips[i];
        return run with {First=n-run.Last,Last=n-run.First,
            DuctStart=run.DuctEnd<0?-1:n-run.DuctEnd,DuctEnd=run.DuctStart<0?-1:n-run.DuctStart};
    }
    Run BuildTrace(BoardWire w)
    {
        var r=Jacket(w);float pad=r+.0015f;
        string? problem=null;
        var pts=new List<Vector3>(64);var grips=new List<int>();
        bool Free(Vector3 a,Vector3 b)
        {
            foreach(var block in Parts)if(Hits(a,b,block,pad))return false;
            return true;
        }
        void Push(Vector3 p)
        {
            if(pts.Count==0 || Vector3.DistanceSquared(p,pts[^1])>1e-12f)pts.Add(p);
        }
        // Fixed strain-relief portions turn inside the service cavity and cross
        // the plate axially. Only this housing's own socket may cross its box.
        List<Vector3> Tail(Jack jack)
        {
            var part=Part(jack.Device);var s=part.Spec;
            var p=Pin(jack);
            var list=new List<Vector3>{p};
            var slots=CableEntry.For(s);
            var z=Vector3.UnitZ;
            if(s.Style=="dhm1b")
            {
                if(r>Dihool.Clearance)problem="This jacket is too wide for the recessed lug.";
                var axis=p.Y<part.Y?-Up:Up;
                list.Add(p+axis*(s.HeightMm*.0005f-Math.Abs(p.Y-part.Y)+.017f+r));
            }
            else if(s.Style=="pv-box")
            {
                if(r>(jack.Name.StartsWith("PV")?.0058f:.0088f))problem="This jacket is too wide for the combiner entry.";
                list.Add(p-Up*(.016f+2*r));
            }
            else if(s.Style=="metered-box" && jack.Name.StartsWith("AC IN "))
            {
                // Bring the three tails through distinct lanes in the open bottom gland.
                // The last 35 mm inside the cabinet remain parallel to its axis.
                int lane=jack.Name switch {"AC IN L"=>-1,"AC IN N"=>0,_=>1};
                if(r>.00525f)problem="The jacket cannot fit its lane in the bottom opening.";
                var throat=new Vector3(part.X+lane*.011f,part.Y-.190f,.076f);
                var lift=p+z*.009f;
                list.Add(lift);
                for(int j=1;j<=10;j++)
                {
                    float t=j*.1f,u=1-t;
                    list.Add(lift*(u*u*u)+(lift+z*.007f)*(3*t*u*u)+(throat+Up*.014f)*(3*t*t*u)+throat*(t*t*t));
                }
                list.Add(throat-Up*.035f);
                list.Add(throat-Up*(.058f+2*r));
            }
            else if(slots.Length>0 && !jack.Name.StartsWith("OUTLET "))
            {
                var e=slots[Array.IndexOf(s.Ports,jack.Name)];
                if(r>e.Clearance-.00012f)problem="This jacket is too wide for the simulated entry. Choose a smaller jacket or another device.";
                var hole=part.Center+e.Lane;var axis=e.Axis;
                float room=Math.Abs(hole.Y-p.Y);
                float maxFace=s.DepthMm*.000955f-r*1.2f;
                float zFace=Math.Max(p.Z+.001f,Math.Clamp(maxFace,s.DepthMm*.000865f,s.DepthMm*.000903f));
                if(zFace>maxFace)
                    problem="This jacket would touch the closed service cover.";
                if(PlugFit.Service(s) || s.Style=="portable-box")
                {
                    // Turn just in front of the terminals, then pass axially
                    // through the gland. Each jacket stays in its own lane.
                    var lift=p with {Z=Math.Min(zFace,hole.Z+.006f)};
                    list.Add(lift);
                    var neck=hole-axis*.007f;
                    for(int k=1;k<=12;k++)
                    {
                        float t=k/12f,u=1-t;
                        list.Add(lift*(u*u*u)+(lift+axis*.004f)*(3*t*u*u)+
                                 (neck-axis*.008f)*(3*t*t*u)+neck*(t*t*t));
                    }
                    list.Add(hole);
                    list.Add(hole+axis*.011f);
                    list.Add(hole+axis*(.029f+2*r)+Vector3.UnitX*(e.Offset*.7f));
                }
                else
                {
                var turn=p with {Z=zFace};
                var inside=hole-axis*Math.Min(room*.24f,.009f);
                var start=Vector3.Lerp(p,turn,.63f);
                list.Add(start);
                // Smooth bend with an axial approach to the gland. The last
                // straight section cannot slide sideways when dragging outside.
                for(int j=1;j<=8;j++){
                    float t=j/8f,u=1-t;
                    list.Add(start*(u*u*u)+turn*(3*t*u*u)+(inside-axis*room*.39f)*(3*t*t*u)+inside*(t*t*t));
                }
                list.Add(hole);list.Add(hole+axis*(.023f+2*r));
                }
            }
            else if((PlugFit.Hinged(s) || s.Style is "extension" or "portable-box" or "wall-outlet") && jack.Name.StartsWith("OUTLET "))
                list.Add(p+z*(r>.007f?.092f:.051f));
            else if(s.Style is "din" or "molded")
            {
                if(r*1.08f>.000098f*s.DepthMm)problem="Jacket would intersect the breaker cover.";
                var axis=p.Y<part.Y?-Up:Up;
                list.Add(p+z*(s.DepthMm*.000045f));
                list.Add(list[^1]+axis*(s.HeightMm*.0005f-Math.Abs(p.Y-part.Y)+.016f+r));
            }
            else if(s.Style is "post" or "upright" || s.Id.StartsWith("eg4-wall-"))
                list.Add(p+Up*(.024f+r));
            else
            {
                // Leave the occupied bay straight out of its open front. From
                // there the entire rack, including its top lip, blocks routing.
                float face=part.Rack==0?s.DepthMm:Part(part.Rack).Spec.DepthMm;
                list.Add(p with {Z=Math.Max(face*.001f+.017f+r,p.Z+.025f)});
            }
            foreach(var other in Parts)
                if(other.Id!=part.Id && other.Id!=part.Rack && Hits(list[^2],list[^1],other,pad))problem="Cable entry blocked. Leave space at the opening.";
            return list;
        }
        var source=Tail(w.From);
        var dest=w.To is Jack target?Tail(target):[Clear(w.Tip.Point,r)];
        pts.AddRange(source);
        int first=pts.Count-1,ductStart=-1,ductEnd=-1;
        // Find the shortest clear walk around the corners of the obstructing
        // cases. A waypoint in front of a case can still be routed over it.
        List<Vector3> Detour(Vector3 a,Vector3 b)
        {
            var points=new List<Vector3>{a,b};
            if(Free(a,b))return points;
            float spacing=pad+.018f;
            var visited=new HashSet<int>();
            for(int pass=0;pass<Math.Min(Parts.Length,32);pass++)
            {
                bool grew=false;
                for(int i=0;i<points.Count-1;i++)
                {
                    var start=points[i];var end=points[i+1];
                    foreach(var box in Parts)
                    {
                        if(!Hits(start,end,box,pad) || visited.Contains(box.Id))continue;
                        float x=box.Spec.WidthMm*.0005f+spacing,y=box.Spec.HeightMm*.0005f+spacing;
                        float z=box.Spec.DepthMm*.001f+spacing;
                        // Candidate side paths, including corners around two edges.
                        float depth=Math.Min(start.Z,end.Z);
                        Vector3[] corners=[new(box.X-x,box.Y-y,depth),new(box.X+x,box.Y-y,depth),
                            new(box.X+x,box.Y+y,depth),new(box.X-x,box.Y+y,depth)];
                        float best=float.MaxValue;
                        List<Vector3>? winner=null;
                        void Try(Vector3 u,Vector3 v,float penalty)
                        {
                            if(Hits(start,u,box,pad)||Hits(u,v,box,pad)||Hits(v,end,box,pad))return;
                            float score=Vector3.Distance(start,u)+Vector3.Distance(u,v)+Vector3.Distance(v,end)+penalty;
                            if(!Free(start,u)||!Free(u,v)||!Free(v,end))score+=.20f;
                            if(score>=best)return;
                            best=score;winner=u==v?[u]:[u,v];
                        }
                        for(int j=0;j<4;j++)
                        {
                            var u=corners[j];var v=corners[(j+1)%4];
                            Try(u,u,0);Try(u,v,0);Try(v,u,0);
                        }
                        Try(start with {Z=Math.Max(start.Z,z)},end with {Z=Math.Max(end.Z,z)},.24f);
                        if(winner==null)continue;
                        visited.Add(box.Id);points.InsertRange(i+1,winner);grew=true;break;
                    }
                    if(grew)break;
                }
                if(!grew)break;
            }
            for(int i=1;i<points.Count;i++)
            {
                if(Free(points[i-1],points[i]))continue;
                float top=Parts.Max(t=>t.Spec.DepthMm)*.001f+spacing;
                return [a,a with {Z=Math.Max(top,a.Z)},b with {Z=Math.Max(top,b.Z)},b];
            }
            return points;
        }
        void Sweep(Vector3 end,float amount,Vector3 leaving=default,Vector3 arriving=default)
        {
            var start=pts[^1];float span=(end-start).Length();
            if(span<.0001f){Push(end);return;}
            var bow=new Vector3(0,-Math.Min(.065f,span*.094f),Math.Min(.026f,span*.095f))*amount;
            if(bow.LengthSquared()<1e-10f){Push(end);return;}
            // Start and finish along the socket or channel axis. If a wide
            // curve grazes an obstacle, pull in its two handles before falling
            // back to the collision-checked shortest span.
            var travel=end-start;
            var reach=Math.Min(span*.49f,.162f);
            var handleA=leaving.LengthSquared()>1e-9f?Vector3.Normalize(leaving)*reach:travel/3;
            var handleB=arriving.LengthSquared()>1e-9f?Vector3.Normalize(arriving)*reach:travel/3;
            int mark=pts.Count;
            for(float f=1;f>=.12f;f*=.5f)
            {
                bool clear=true;
                int steps=Math.Clamp((int)(span*65),16,48);
                for(int j=1;j<=steps;j++)
                {
                    float t=(float)j/steps,u=1-t;
                    var next=Vector3.Lerp(start,end,t*t*(3-2*t))+
                        3*t*u*f*(u*handleA-t*handleB)+bow*(16*t*t*u*u*f);
                    if(next.Z<pad || !Free(pts[^1],next)){clear=false;break;}
                    Push(next);
                }
                if(clear)return;
                pts.RemoveRange(mark,pts.Count-mark);
            }
            Push(end);
        }
        void Route(Vector3 end,float slack,Vector3 exit=default)
        {
            var travel=Detour(pts[^1],end);
            var entry=pts.Count>1?pts[^1]-pts[^2]:default;
            for(int i=1;i<travel.Count-1;i++)
            {
                var prev=travel[i-1];var mid=travel[i];var next=travel[i+1];
                float left=(prev-mid).Length(),right=(next-mid).Length();
                float trim=Math.Min(.029f,Math.Min(left,right)*.38f);
                if(trim<.00001f){Push(mid);continue;}
                var a=Vector3.Lerp(mid,prev,trim/left);var b=Vector3.Lerp(mid,next,trim/right);
                if(!Free(a,b)){Sweep(mid,slack);continue;}
                Sweep(a,slack,entry,mid-a);
                entry=b-mid;
                for(int j=1;j<=6;j++)
                {
                    float t=j/6f,u=1-t;
                    Push(a*(u*u)+mid*(2*t*u)+b*(t*t));
                }
            }
            Sweep(end,slack,entry,exit);
        }
        Run Make(float slack)
        {
            pts.RemoveRange(first+1,pts.Count-first-1);grips.Clear();
            void Guide(int index)
            {
                Route(Clear(w.Via[index].Point,r),slack);
                grips.Add(pts.Count-1);
            }
            int split=w.Way==0?w.Via.Length:w.Split;
            for(int k=0;k<split;k++)Guide(k);
            if(w.Way!=0)
            {
                var duct=Part(Math.Abs(w.Way));var (a,b)=Wireways.Ends(duct);
                if(w.Way<0)(a,b)=(b,a);
                var axis=Vector3.Normalize(b-a);
                var cross=new Vector3(axis.Y,axis.X,0);
                // Keep individual conductors in separate lanes even with the lid closed.
                float span=(Math.Abs(axis.X)>.5f?duct.Spec.HeightMm:duct.Spec.WidthMm)*.001f;
                float cursor=-span/2+.005f;
                foreach(var other in Wires)
                {
                    if(Math.Abs(other.Way)!=duct.Id)continue;
                    if(other.From==w.From || other.To==w.From)break;
                    cursor+=Jacket(other)*2+.002f;
                }
                if(cursor+2*r>span/2-.005f || 2*r>duct.Spec.DepthMm*.001f-.01f)problem="Wireway full. Enlarge the channel or route this cable outside.";
                var shift=cross*(cursor+r)*Math.Sign(w.Way);
                a+=shift;b+=shift;
                Route(a-axis*(.017f+r),slack,axis);ductStart=pts.Count-1;
                Push(a);Push(b);Push(b+axis*(.017f+r));ductEnd=pts.Count-1;
            }
            for(int k=split;k<w.Via.Length;k++)Guide(k);
            Route(dest[^1],slack,dest.Count>1?dest[^2]-dest[^1]:default);
            int last=pts.Count-1;
            for(int i=first+1;i<=last;i++)
            {
                if(i>ductStart && i<=ductEnd)continue;
                if(!Free(pts[i-1],pts[i])){problem="Blocked path. Leave space at both ends or move the bend.";break;}
            }
            for(int i=dest.Count-2;i>=0;i--)Push(dest[i]);
            return new(pts,grips,first,last,ductStart,ductEnd,problem);
        }
        var run=Make(1);
        return w.Limit>0 && Project.PolylineLength(pts)>w.Limit?Make(0):run;
    }
}
