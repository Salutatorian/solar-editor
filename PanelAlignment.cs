namespace SolarEditor;

partial class Project
{
    // Build a temporary layout only when the extra geometry can affect fasteners.
    // It keeps slot transfer, cut extents and seating identical to commit-time tests.
    public string? PlacementIssue(Unit candidate)
    {
        if(Fit(candidate) is string error)return error;
        if(Clamps.Count==0)return null;
        var trial=new Project{Roofs=Roofs,Units=Units.Where(u=>u.Id!=candidate.Id).ToList(),Clamps=Clamps};
        trial.Units.Add(candidate);
        trial.RestPanels();
        return new ClampTracks(trial).Validate();
    }

    // A mid clamp already staged against one frame supplies the centerline.
    // Do not overwrite an end clamp or replace it with a different fastener.
    float NextGap(Unit anchor,Unit incoming,int side,ClampTracks? layout)
    {
        float gap=ClampLayout.MidGap;
        if(layout==null || anchor.Empty || incoming.Empty)return gap;
        float edge=anchor.X+side*anchor.Width/2;
        var frame=anchor.Plane(Surface(anchor));
        bool end=false,staged=false;
        float minimum=ClampLayout.MinGap,maximum=ClampLayout.MaxGap;
        foreach(var part in Clamps)
        {
            if(layout.Resolve(part.Key) is not ClampSite site ||
               site.Plane.Roof.Id!=anchor.RoofId || site.Plane.Index!=anchor.Side ||
               layout.SystemFor(part.Key).Fixed())continue;
            var pt=site.Plane.Point(site.X,site.Y);
            var local=frame.Local(pt);
            if(Math.Abs(local.Y)>frame.H/2+.0001f || Math.Abs(Vector3.Dot(frame.Center-pt,frame.N))>.003f ||
               Vector3.Dot(frame.N,site.Plane.N)<.99999f)continue;
            float d=side*(local.X-side*anchor.Width/2);
            if(d<.0059f || d>.0201f)continue;
            if(!part.Key.Mid)end=true;
            else
            {
                staged=true;
                minimum=Math.Max(minimum,d+ClampLayout.MinGap/2);
                maximum=Math.Min(maximum,d+ClampLayout.MaxGap/2);
                gap=2*d;
            }
        }
        // Existing fitted end slots reserve their own 50 mm overhangs.
        if(end)return anchor.HasMount?.1f:2*ClampLayout.EndOffset+.043f;
        if(staged && minimum<=maximum)return Math.Clamp(gap,minimum,maximum);
        if(incoming.HasMount)return gap;
        // Look on either side of a cut for a supported joint. Prefer both
        // rows, then the nearest spacing to the nominal cap geometry.
        var runs=layout.Runs.Where(r=>r.Host.RoofId==anchor.RoofId && r.Host.Side==anchor.Side &&
            !r.System.Fixed() && r.Host.X+r.Left<=edge+.021f && r.Host.X+r.Right>=edge-.021f &&
            (!anchor.HasMount || ClampHardware.SystemOf(anchor.Mount.Type)==r.System) &&
            Vector3.Dot(r.Plane.N,frame.N)>.99999f &&
            Math.Abs(Vector3.Dot(frame.Center-r.Plane.Point(0,r.Y),r.Plane.N))<=.003f &&
            Math.Abs(frame.Local(r.Plane.Point(0,r.Y)).Y)<=Math.Min(frame.H,incoming.Height)/2+.0001f).ToArray();
        if(runs.Length==0)return gap;
        int best=0;
        for(int step=0;step<=18;step++)
        {
            foreach(int sign in new[]{1,-1})
            {
                float test=ClampLayout.MidGap+step*sign*.001f;
                if(test<ClampLayout.MinGap-.00001f || test>ClampLayout.MaxGap+.00001f)continue;
                int mask=0;
                foreach(var run in runs)
                {
                    float x=edge+side*test/2-run.Host.X;
                    if(run.Contains(x) && layout.Supported(run.At(x,true)))mask|=1<<run.Row;
                }
                if(mask==3)return test;
                if(mask!=0 && best==0){best=mask;gap=test;}
            }
        }
        return gap;
    }

    public Unit Align(Unit unit,Vector2 point,bool dragging,out float? spacing)
    {
        spacing=null;
        var at=Resting(unit with {X=point.X,Y=point.Y});
        if(dragging && Vector2.DistanceSquared(point,new(unit.X,unit.Y))<.00000001f)return unit;
        // Compare the cursor with candidate placement positions, not support
        // centres. An empty rack directly under the cursor never wins a panel snap.
        float best=float.PositiveInfinity;
        Unit? neighbor=null;
        bool horizontal=false;
        int direction=1;
        foreach(var other in Units)
        {
            if(other.Id==unit.Id || other.RoofId!=unit.RoofId || other.Side!=unit.Side ||
               (unit.Empty?!other.HasMount:other.Empty))continue;
            float x=point.X-other.X,y=point.Y-other.Y;
            var dx=Math.Abs(x)-(unit.Width+other.Width)/2-ClampLayout.MidGap;
            var dy=Math.Abs(y)-(at.Footprint+other.Footprint)/2-.05f;
            float lateral=dx*dx+y*y,vertical=dy*dy+x*x;
            bool across=lateral<=vertical;
            float distance=across?lateral:vertical;
            // Shift away from all neighbors stays local instead of pulling a
            // module across a detached array. Dragging falls back to axis lock.
            float reach=dragging?Math.Clamp(unit.Width*.53f,.12f,.75f):
                Math.Clamp((across?unit.Width:at.Footprint)*.68f,.18f,1.4f);
            if(distance>reach*reach || distance>best || distance==best && other.Id>neighbor?.Id)continue;
            neighbor=other;best=distance;horizontal=across;direction=(across?x:y)<0?-1:1;
        }
        if(neighbor==null)
        {
            if(!dragging)return at;
            return Resting(Math.Abs(unit.X-point.X)>Math.Abs(unit.Y-point.Y)?
                at with {Y=unit.Y}:at with {X=unit.X});
        }
        Unit next;
        if(horizontal)
        {
            bool checkRails=unit.Loose && Units.Any(r=>r.HasMount && r.RoofId==unit.RoofId && r.Side==unit.Side);
            float gap=NextGap(neighbor,unit,direction,checkRails || Clamps.Count>0?new ClampTracks(this):null);
            next=Resting(unit with {X=neighbor.X+direction*((neighbor.Width+unit.Width)/2+gap),Y=neighbor.Y});
            spacing=gap;
        }
        else
        {
            next=at;
            for(int step=0;step<2;step++)
                next=Resting(unit with {X=neighbor.X,Y=neighbor.Y+direction*((neighbor.Footprint+next.Footprint)/2+.05f)});
            spacing=.05f;
        }
        // Never skip an occupied position and snap to the far side of the blocker.
        if(Fit(next)!=null){spacing=null;return at;}
        return next;
    }
}
