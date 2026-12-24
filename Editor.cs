using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
namespace SolarEditor;

partial class Studio
{
    void Edit(Action mutate)
    {
        var before=project.Snapshot();
        var mount=project.FreeBoardPose();
        var existing=project.UnsupportedMounts();
        try
        {
            mutate();
            project.ReconcileEquipment(mount);
            project.RestPanels();
            if(project.Validate(existing) is string error)throw new InvalidOperationException(error);
        }
        catch(Exception e)
        {
            project=Project.Read(before);
            Select(selected);
            Refresh();Notice(e.Message);
            return;
        }
        if(project.Snapshot()!=before)
        {
            undo.Push(before);redo.Clear();dirty=true;
        }
        Refresh();
    }
    void History(bool ahead)
    {
        var src=ahead?redo:undo;
        if(src.Count==0)return;
        (ahead?undo:redo).Push(project.Snapshot());
        project=Project.Read(src.Pop());
        if(path!=null)project.Name=Path.GetFileNameWithoutExtension(path);
        dirty=true;placing=false;ResetWire();Select(selected);Refresh();
    }
    void Select(int id)
    {
        selected=id;
        if(Selected is not Unit unit){selected=0;if(Active is Roof active)Defaults(active);return;}
        roofId=unit.RoofId; side=unit.Side; module=unit.Module;
        if(Active is Roof roof)Defaults(roof);
        if(unit.HasMount && Active!=null && MountFit.Issue(Active,unit.Mount)==null)rack=unit.Mount;
        landscape=unit.Landscape;
    }
    void Remove()
    {
        if(Selected==null)return;
        Edit(()=>{
            project.Cables.RemoveAll(c=>c.Positive==selected||c.Negative==selected);
            project.Clamps.RemoveAll(c=>c.Key.UnitId==selected || c.Key.NeighborId==selected);
            project.Units.RemoveAll(u=>u.Id==selected);
            selected=0;placing=false;ResetWire();
        });
    }
    void DeleteRoof()
    {
        if(Active==null)return;
        var ids=project.Units.Where(u=>u.RoofId==roofId).Select(u=>u.Id).ToHashSet();
        if(ids.Count>0 && MessageBox.Show(this,$"Remove this structure, its {ids.Count} units and attached cables?","Remove structure",
            MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        Edit(()=>{
            project.Cables.RemoveAll(c=>ids.Contains(c.Positive)||ids.Contains(c.Negative)||c.Via.Any(pt=>pt.RoofId==roofId));
            project.Clamps.RemoveAll(c=>ids.Contains(c.Key.UnitId) || ids.Contains(c.Key.NeighborId));
            project.Units.RemoveAll(u=>ids.Contains(u.Id));
            project.Roofs.RemoveAll(r=>r.Id==roofId);
            selected=0;side=0;roofId=project.Roofs.FirstOrDefault()?.Id??0;
            if(Active is Roof remaining)Defaults(remaining);
        });
    }
    void SitePanel()
    {
        Heading("Roof");
        var types=Enum.GetNames<RoofStyle>();
        var add=Btn("Add roof…",()=>{});
        var list=new ContextMenu();
        foreach(RoofStyle type in Enum.GetValues<RoofStyle>())
        {
            var item=new MenuItem{Header=type==RoofStyle.Outline?"Draw outline…":type.ToString()};
            item.Click+=(_,_)=>{if(type==RoofStyle.Outline)Draw(null);else Place(Roof.Create(0,type));};
            list.Items.Add(item);
        }
        add.Click+=(_,_)=>{list.PlacementTarget=add;list.IsOpen=true;};
        Row(add,Btn("Draw roof…",()=>Draw(null)));
        Row(Btn("Roof examples…",()=>{if(PickRegionalRoof() is Roof sample)Place(sample,true);}),
            Btn("Site plan…",OpenSitePlan));

        void Place(Roof template,bool replaceStarter=false)
        {
            bool replace=replaceStarter && IsStarter;
            int id=replace?1:Next(project.Roofs.Select(r=>r.Id));
            float Radius(Roof face)=>MathF.Sqrt(face.Width*face.Width+face.Depth*face.Depth)/2;
            float offset=replace || project.Roofs.Count==0?0:project.Roofs.Max(r=>r.X+Radius(r))+Radius(template)+1;
            var roof=template with {Id=id,X=offset,Z=0};
            Edit(()=>{
                if(replace)project.Roofs[0]=roof;
                else project.Roofs.Add(roof);
                roofId=id;side=0;selected=0;Defaults(roof);FitCamera(false);
            });
        }
        void Draw(Roof? original)
        {
            bool fresh=original==null && IsStarter;
            var roofs=fresh?new List<Roof>():project.Roofs.ToList();
            var changes=DrawRoofPlan(original,Next(roofs.Select(r=>r.Id)),roofs);
            if(changes==null)return;
            if(original!=null)roofs.Remove(original);
            roofs.AddRange(changes);
            ApplyPlan(roofs,changes[0].Id);
        }
        if(Active is not Roof r)return;
        Label("Selected face");
        var faces=project.Roofs.SelectMany(s=>s.Faces()).ToList();
        Add(Choice(faces.Select(f=>$"{f.Roof.Style} {f.Roof.Id}   /   Face {f.Index+1}   ·   {f.W:0.#} × {f.H:0.#} m").ToArray(),
            faces.FindIndex(f=>f.Roof.Id==roofId&&f.Index==side),i=>{
                var face=faces[i];roofId=face.Roof.Id;side=face.Index;selected=0;Defaults(face.Roof);
                FaceView(face);Refresh();
            }));
        if(r.Style==RoofStyle.Outline)Add(Btn("Edit outline…",()=>Draw(r),true));
        var shape=Choice(types,(int)r.Style);
        var finish=Choice(Materials,(int)r.Finish);
        shape.Width=147;
        var shapeRow=new DockPanel();
        DockIn(shapeRow,shape,Dock.Right);shapeRow.Children.Add(Text("Shape",12,true));Add(shapeRow);
        TextBox? pitchEntry=null;
        CoverControls(finish,Add,()=>(RoofStyle)shape.SelectedIndex,()=>pitchEntry==null?r.Pitch:Read(pitchEntry,0,80),r);
        var thickness=Number("Thickness (mm)",r.Thickness*1000);
        finish.SelectionChanged+=(_,_)=>{
            if(finish.SelectedIndex>=0)thickness.Text=LayerSize[finish.SelectedIndex].ToString();
        };
        shape.SelectionChanged+=(_,_)=>{
            if(shape.SelectedIndex<0)return;
            var sample=Roof.Create(0,(RoofStyle)shape.SelectedIndex);
            finish.SelectedIndex=(int)sample.Finish;
            thickness.Text=(sample.Thickness*1000).ToString();
        };
        var width=Number("Width (m)",r.Width);
        var depth=Number("Depth (m)",r.Depth);
        var h=Number("Elevation (m)",r.Height);
        var pitch=pitchEntry=Number("Pitch (°)",r.Pitch);
        void EnablePitch()
        {
            var kind=(RoofStyle)shape.SelectedIndex;
            var preset=Roof.Create(0,kind);
            pitch.Text=preset.Pitch.ToString();
            if(kind is RoofStyle.Balcony or RoofStyle.Carport or RoofStyle.Ground)
            {
                width.Text=preset.Width.ToString();
                depth.Text=preset.Depth.ToString();
                h.Text=preset.Height.ToString();
            }
            else if(h.Text=="0")h.Text=preset.Height.ToString();
            pitch.IsEnabled=kind is not (RoofStyle.Balcony or RoofStyle.Flat or RoofStyle.Ground);
            if(!pitch.IsEnabled)pitch.Text="0";
        }
        shape.SelectionChanged+=(_,_)=>EnablePitch();
        pitch.IsEnabled=r.Style is not (RoofStyle.Balcony or RoofStyle.Flat or RoofStyle.Ground);
        var bearing=Number("Front bearing (°)",r.Heading);
        var x=Number("East (m)",r.X);
        var z=Number("South (m)",r.Z);
        Add(Btn("Apply",()=>{
            var kind=(RoofStyle)shape.SelectedIndex;
            bool level=kind is RoofStyle.Balcony or RoofStyle.Flat or RoofStyle.Ground;
            var change=r with {Style=kind,Outline=kind==RoofStyle.Outline?r.Outline??Roof.Create(0,kind).Outline:null,
                Finish=(Finish)finish.SelectedIndex,Thickness=Read(thickness,.1f,3000)/1000,Width=Read(width,.5f,500),
                Depth=Read(depth,.5f,500),Height=kind==RoofStyle.Ground?0:Read(h,0,150),
                Pitch=level?0:Read(pitch,0,80),Heading=Read(bearing,0,360),X=Read(x,-2000,2000),Z=Read(z,-2000,2000)};
            if(change.Style!=r.Style || change.Finish!=r.Finish || change.PreferredMount is Rack pref && MountFit.Issue(change,pref)!=null)
                change=change with {PreferredMount=null};
            Edit(()=>{
                project.Roofs[project.Roofs.IndexOf(r)]=change;
                if(change.Style!=r.Style)side=0;
                if(change.Style!=r.Style || change.Finish!=r.Finish || change.Pitch!=r.Pitch || change.Thickness!=r.Thickness || change.PreferredMount!=r.PreferredMount)Defaults(change);
                FitCamera(false);
            });
        },true));
        Row(Btn("Face view",()=>FaceView(project.Surface(roofId,side))),Btn("Remove",DeleteRoof));
        if(r.Style==RoofStyle.Carport)CarportSettings(r);
        Label("Mounting");
        Hint(MountInfo(r));
        foreach(var group in project.Units.Where(u=>u.HasMount && u.RoofId==r.Id)
            .GroupBy(u=>MountFit.Issue(r,u.Mount)).Where(g=>g.Key!=null))
            Hint($"Review mount {string.Join(", ",group.Select(u=>u.Id))}. {group.Key}");
        Add(Btn("Mount settings…",()=>Switch(Tool.Mounts)));
    }
    static readonly string[] Materials=Enum.GetValues<Finish>().Select(x=>RoofCover.For(x).Name).ToArray();
    static readonly float[] LayerSize=Enum.GetValues<Finish>().Select(x=>RoofCover.For(x).LayerMm).ToArray();
    static string MountInfo(Roof r)
    {
        var names=MountFit.Options(r).Where(x=>x.Reason==null).Select(x=>x.Name).ToArray();
        return names.Length==0?"No modeled match. "+MountFit.NoMatch(r):string.Join("  ·  ",names);
    }
    void Defaults(Roof r)
    {
        rack=MountFit.FirstMatch(r)??new Rack();
        if(MountFit.Issue(r,rack)!=null)includeMount=false;
        landscape=r.Style==RoofStyle.Balcony;
    }
    Unit MakeUnit(Face face,int id,float x,float y)=>new(id,face.Roof.Id,face.Index,x,y,module,rack,landscape,rackOnly,HasMount:rackOnly||includeMount);
    void Fill()
    {
        if(Active==null){Notice("Add a roof first.");return;}
        var face=project.Surface(roofId,side);
        int id=Next(project.Units.Select(u=>u.Id));
        var template=MakeUnit(face,id,0,0);
        if(template.HasMount && MountFit.Issue(face.Roof,rack) is string issue){Notice(issue);return;}
        float dx=template.Width+ClampLayout.MidGap,dy=template.Footprint+.05f;
        int cols=(int)((face.W+ClampLayout.MidGap+.0001f)/dx),rows=(int)((face.H+.0501f)/dy);
        int count=0;
        Edit(()=>{
            for(int j=0;j<rows;j++)
            for(int i=0;i<cols;i++)
            {
                var next=template with {Id=id,X=(i-(cols-1)*.5f)*dx,Y=(j-(rows-1)*.5f)*dy};
                if(project.Fit(next)!=null)continue;
                project.Units.Add(next);id++;count++;
                if(count==500)return;
            }
        });
        Notice(count==0?"No free space for this size and orientation.":$"Added {count} units."+(count==500?" Fill again to continue.":""));
    }
    bool meshDirty;
    DispatcherOperation? pending;
    void Rebuild()
    {
        zoomPlanes=null;
        meshDirty=true;
        InvalidateWires();
        QueueDraw();
    }
    // Coalesce input bursts. Newly arrived pointer events and the final release
    // get a chance to update the view before another draw starts.
    void QueueDraw()
    {
        pending??=Dispatcher.BeginInvoke(DispatcherPriority.Input,DrawViewport);
    }
    void StopFrames()
    {
        pending?.Abort();
        pending=null;
        CompositionTarget.Rendering-=FlightFrame;
    }
    void DrawViewport()
    {
        pending=null;
        if(previewOpen || !IsLoaded || viewport.ActualWidth<2 || viewport.ActualHeight<2)return;
        if(meshDirty)
        {
            renderer.Upload(new Scene(project,selected,tool==Tool.Site?roofId:0,cutaway||tool==Tool.Wiring,tool==Tool.Wiring,prefs.Grid,side));
            meshDirty=false;
        }
        var dpi=VisualTreeHelper.GetDpi(viewport);
        int w=(int)(viewport.ActualWidth*dpi.DpiScaleX),h=(int)(viewport.ActualHeight*dpi.DpiScaleY);
        if(Interactive && (long)w*h>1_500_000)
        {
            double ratio=Math.Sqrt(1_500_000d/((long)w*h));
            w=Math.Max(1,(int)Math.Round(w*ratio));h=Math.Max(1,(int)Math.Round(h*ratio));
        }
        if(tool==Tool.Wiring)UpdateWireMeshes();
        var frame=renderer.Draw(PreviewSkyProject,w,h,prefs.Quality && !Interactive,prefs.Shadows);
        if(!ReferenceEquals(surface.Source,frame))surface.Source=frame;
        RenderOverlay();
        if(clampTool!=ClampTool.None)
        {
            DrawClampSites();
            if(gesture==Gesture.None && !flightReady && (flying || viewport.IsMouseOver))ClampHover(flying?Aim:Mouse.GetPosition(viewport));
        }
        if(placing && gesture==Gesture.None && !flightReady && (flying || viewport.IsMouseOver))
            PreviewAt(flying?Aim:Mouse.GetPosition(viewport));
    }
    float Aspect=>(float)(viewport.ActualWidth/Math.Max(1,viewport.ActualHeight));
    View? projectionCamera;
    float projectedAspect;
    Matrix4x4 projection;
    Point? Screen(Vector3 target)
    {
        float aspect=Aspect;
        if(!ReferenceEquals(projectionCamera,project.Camera) || projectedAspect!=aspect)
        {
            projectionCamera=project.Camera;
            projectedAspect=aspect;
            projection=projectionCamera.Matrix(aspect);
        }
        var clip=Vector4.Transform(new Vector4(target,1),projection);
        if(clip.W<=0)return null;
        return new((1+clip.X/clip.W)*viewport.ActualWidth/2,(1-clip.Y/clip.W)*viewport.ActualHeight/2);
    }
    Vector3 Ray(Point point)
    {
        var clip=new Vector4((float)(2*point.X/viewport.ActualWidth-1),(float)(1-2*point.Y/viewport.ActualHeight),.5f,1);
        Matrix4x4.Invert(project.Camera.Matrix(Aspect),out var inverse);
        var v=Vector4.Transform(clip,inverse);
        return (new Vector3(v.X,v.Y,v.Z)/v.W-project.Camera.Eye).Normalized();
    }
    void FrontView()
    {
        var v=project.Camera;
        project.Camera=v with {Azimuth=0,Elevation=1};
        QueueDraw();
    }
    void TopView()
    {
        project.Camera=project.Camera with {Azimuth=0,Elevation=89.95f};QueueDraw();
    }
    void FaceView(Face f)
    {
        float yaw=MathF.Atan2(f.N.X,f.N.Z)/Rad;
        float alt=Math.Clamp(MathF.Asin(Math.Clamp(f.N.Y,-1,1))/Rad,2,89.9f);
        project.Camera=new(yaw,alt,Math.Max(f.H,f.W/Math.Max(.3f,Aspect))*2.08f,f.Center.X,f.Center.Y,f.Center.Z);
        QueueDraw();
    }
    void FitCamera(bool all)
    {
        if(project.Roofs.Count==0 && project.Equipment==null){project.Camera=new();return;}
        var roofs=all || project.Roofs.Count==0?project.Roofs:[Active??project.Roofs[0]];
        var min=new Vector3(float.MaxValue);var max=new Vector3(float.MinValue);
        foreach(var r in roofs)
        {
            var span=Vector3.Abs(r.East)*r.Width/2+Vector3.Abs(r.South)*r.Depth/2;
            min=Vector3.Min(min,r.Origin-span-Up*(r.Style==RoofStyle.Carport?r.Height:r.Thickness));
            max=Vector3.Max(max,r.Origin+span+Up*(r.Style==RoofStyle.Balcony?1.25f:r.Rise+.3f));
        }
        if((all || roofs.Count==0) && project.Equipment is PowerBoard board)
            foreach(var v in board.Corners(project)){min=Vector3.Min(min,v);max=Vector3.Max(max,v);}
        var center=(min+max)/2;
        float extent=Math.Max((max-min).Length(),2);
        bool parking=roofs.Count==1 && roofs[0].Style==RoofStyle.Carport;
        project.Camera=new(38,parking?18:37,Math.Clamp(extent*1.62f/Math.Clamp(Aspect,.35f,1),2,4800),center.X,center.Y,center.Z);
    }
    void FocusSite(bool all)
    {
        if(!all && Selected is Unit u)
        {
            var plane=u.Front(project.Surface(u));
            var p=plane.Center;
            project.Camera=project.Camera with {Distance=Math.Max(u.Height,u.Width)*2.4f,X=p.X,Y=p.Y,Z=p.Z};
        }
        else FitCamera(all);
        QueueDraw();
    }
    Unit? moving;
    Vector2 grab;
    Face? picked;
    void Press(Point start,bool dragOnly=false,ModifierKeys? clickModifiers=null)
    {
        if(clampTool!=ClampTool.None){UseClampAt(start,clickModifiers);return;}
        if(tool==Tool.Wiring)
        {
            if(!BeginWire(start))Notice("Drag a plug, connector or cable. Right-click to disconnect.");
            return;
        }
        moving=null;picked=null;
        int hitId=0;
        var ray=Ray(start);var eye=project.Camera.Eye;float best=float.PositiveInfinity;
        foreach(var f in project.Roofs.SelectMany(r=>r.Faces()))
        {
            float t=f.Hit(eye,ray);
            if(t<best){picked=f;best=t;}
        }
        if(placing){picked=PlacementDeck(ray,picked,best);ClickScene(start,0,clickModifiers);return;}
        foreach(var u in project.Units)
        {
            if(cutaway && u.Loose)continue;
            var face=project.Surface(u);
            var plane=u.Front(face);
            float t=plane.Hit(eye,ray);
            if(u.HasMount && u.Mount.Rail is Extrusion rail && !float.IsFinite(t))
            {
                var top=plane.Point(0,0,ClampRun.Top-u.FrontHeight);
                float depth=(plane with {Center=top}).Hit(eye,ray,false);
                if(depth>=best)continue;
                var p=plane.Local(eye+ray*depth);
                var ends=Extrusion.Bounds(u);
                if(Math.Abs(Math.Abs(p.Y)-u.Height*u.Mount.RailGap/2)>.026f ||
                   !rail.Pieces(ends.Left,ends.Right).Any(segment=>p.X>=segment.Left && p.X<=segment.Right))continue;
                t=depth;
            }
            if(t>=best)continue;
            best=t;hitId=u.Id;picked=face;
            if((dragOnly || flying) && selected==hitId && !u.Locked && tool is Tool.Panels or Tool.Mounts)
            {
                moving=u;
                grab=face.Local(eye+ray*face.Hit(eye,ray,false))-new Vector2(u.X,u.Y);
            }
            else moving=null;
        }
        if(moving!=null && project.Clamps.Count!=0 &&
            (project.Clamps.Any(c=>(c.Seated || c.Key.Along==null) && (c.Key.UnitId==hitId || c.Key.NeighborId==hitId)) ||
             !moving.Empty && new ClampTracks(project).Gripped(hitId)))
        {
            moving=null;Notice("Remove this panel’s clamps before moving it.");return;
        }
        if(!dragOnly && moving==null)ClickScene(start,hitId);
    }
    float? alignedGap;
    Unit PositionUnit(Unit unit,Vector2 point,bool draggingExisting=false) =>
        Positioned(unit,point,draggingExisting,Keyboard.Modifiers);
    Unit Positioned(Unit unit,Vector2 point,bool draggingExisting,ModifierKeys modifiers)
    {
        alignedGap=null;
        bool snap=modifiers.HasFlag(ModifierKeys.Control);
        bool align=modifiers.HasFlag(ModifierKeys.Shift);
        if(snap && unit.Loose && RackUnder(unit,point) is Unit support)
            return project.Resting(unit with {X=support.X,Y=support.Y});
        if(snap && prefs.Snap)
            point=new(MathF.Round(point.X*20)/20,MathF.Round(point.Y*20)/20);
        if(align && !snap)return project.Align(unit,point,draggingExisting,out alignedGap);
        return project.Resting(unit with {X=point.X,Y=point.Y});
    }
    void LockControl(Unit? unit)
    {
        if(unit==null)return;
        var toggle=new CheckBox{Content="Lock position (L)",IsChecked=unit.Locked,Margin=new(1,3,0,6)};
        toggle.Click+=(_,_)=>ToggleLock();
        Add(toggle);
    }
    void ToggleLock()
    {
        if(Selected is not Unit u)return;
        Edit(()=>project.Units[project.Units.IndexOf(u)]=u with {Locked=!u.Locked});
    }
    readonly System.Windows.Shapes.Polygon preview=new(){StrokeThickness=2,IsHitTestVisible=false};
    void HidePreview() => overlay.Children.Remove(preview);
    Unit? RackUnder(Unit panel,Vector2 at)=>project.Units
        .Where(r=>r.Empty && r.HasMount && r.RoofId==panel.RoofId && r.Side==panel.Side &&
            Math.Abs(at.X-r.X)<=r.Width/2 && Math.Abs(at.Y-r.Y)<=r.Footprint/2)
        .MinBy(r=>Vector2.DistanceSquared(at,new(r.X,r.Y)));

    Unit? RaySupport(Vector3 ray,float nearest,Face? restrict=null)
    {
        Unit? result=null;
        foreach(var rack in project.Units)
        {
            if(!rack.Empty || !rack.HasMount ||
                (restrict!=null && (rack.RoofId!=restrict.Roof.Id || rack.Side!=restrict.Index)))continue;
            var plane=rack.Front(project.Surface(rack));
            float hit=plane.Hit(project.Camera.Eye,ray);
            if(hit<nearest){nearest=hit;result=rack;}
        }
        return result;
    }
    Face? PlacementDeck(Vector3 ray,Face? deck,float nearest)
    {
        if(!rackOnly && !includeMount && RaySupport(ray,nearest) is Unit hit)return project.Surface(hit);
        return deck;
    }
    Unit PositionedFromRay(Face deck,Vector3 ray,int id,ModifierKeys? clickModifiers=null)
    {
        var modifiers=clickModifiers??Keyboard.Modifiers;
        alignedGap=null;
        var eye=project.Camera.Eye;
        var unit=MakeUnit(deck,id,0,0);
        float depth=deck.Hit(eye,ray);
        if(unit.Loose && RaySupport(ray,depth,deck) is Unit hit)
        {
            if(modifiers.HasFlag(ModifierKeys.Control))
                return project.Resting(unit with {X=hit.X,Y=hit.Y});
            depth=hit.Front(deck).Hit(eye,ray);
        }
        var point=deck.Local(eye+ray*depth);
        // Keep the centre under the pointer on the actual module plane, even over a raised rail.
        for(int i=0;i<2;i++)
        {
            var candidate=project.Resting(unit with {X=point.X,Y=point.Y});
            var plane=candidate.Front(deck);
            float t=plane.Hit(eye,ray,false);
            if(!float.IsFinite(t))break;
            point=deck.Local(eye+ray*t);
        }
        return Positioned(unit,point,false,modifiers);
    }

    void FitLoose(Unit panel,Unit support)
    {
        Edit(()=>{
            project.Units.Remove(support);
            for(int i=0;i<project.Clamps.Count;i++)
            {
                var c=project.Clamps[i];
                project.Clamps[i]=c with {Key=c.Key.Transfer(support.Id,panel.Id)};
            }
            var fit=panel with {X=support.X,Y=support.Y,Mount=support.Mount,HasMount=true};
            project.Units[project.Units.IndexOf(panel)]=fit;
            Select(fit.Id);
            placing=false;
        });
    }

    void SeparateRack(Unit panel)
    {
        if(project.Clamps.Any(c=>c.Key.UnitId==panel.Id || c.Key.NeighborId==panel.Id))
        {Notice("Remove the panel clamps before separating the rack.");return;}
        Edit(()=>{
            project.Units[project.Units.IndexOf(panel)]=panel with {HasMount=false};
            project.Units.Add(panel with {Id=Next(project.Units.Select(u=>u.Id)),Empty=true});
            placing=false;
        });
    }

    void PreviewAt(Point point)
    {
        if(!placing){HidePreview();return;}
        var eye=project.Camera.Eye;
        var ray=Ray(point);
        float best=float.PositiveInfinity;
        Face? deck=null;
        foreach(var f in project.Roofs.SelectMany(r=>r.Faces()))
        {
            float t=f.Hit(eye,ray);
            if(t>=best)continue;
            deck=f;best=t;
        }
        deck=PlacementDeck(ray,deck,best);
        if(deck==null){HidePreview();return;}
        var unit=PositionedFromRay(deck,ray,-1);
        var plane=unit.Front(deck);
        string? issue=project.PlacementIssue(unit);
        bool valid=issue==null;
        AlignmentStatus(issue);
        preview.Points.Clear();
        var width=unit.Empty && unit.Mount.Rail!=null?unit.Mount.Rail.Size(unit):plane.W;
        var offset=unit.Empty?unit.Mount.Rail?.Offset??0:0;
        var height=unit.Empty?plane.H*unit.Mount.RailGap+.045f:plane.H;
        foreach(var sign in new (int X,int Y)[]{(-1,-1),(1,-1),(1,1),(-1,1)})
        {
            if(Screen(plane.Point(offset+sign.X*width/2,sign.Y*height/2)) is not Point q)
            {HidePreview();return;}
            preview.Points.Add(q);
        }
        preview.Stroke=valid?Ink:White;
        preview.StrokeDashArray=valid?null:new DoubleCollection{3,2};
        preview.Fill=valid?Paint("#55FFFFFF"):Paint("#77000000");
        if(!overlay.Children.Contains(preview))overlay.Children.Add(preview);
    }
    void AlignmentStatus(string? issue)
    {
        if(toast.IsEnabled)return;
        if(issue!=null)status.Text=issue;
        else if(alignedGap is float gap)status.Text=$"Aligned   ·   {gap*1000:0.##} mm gap   |   Release Shift for free placement";
        else Status();
    }
    void MoveHeld(Point pointer)
    {
        if(moving==null || picked==null)return;
        var ray=Ray(pointer);var eye=project.Camera.Eye;
        float t=picked.Hit(eye,ray,false);
        if(!float.IsFinite(t))return;
        var local=picked.Local(eye+ray*t)-grab;
        if(moving.Loose && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) &&
            RaySupport(ray,t,picked) is Unit hit)local=new(hit.X,hit.Y);
        var moved=PositionUnit(moving,local,true);
        var issue=project.PlacementIssue(moved);
        AlignmentStatus(issue);
        if(issue!=null || moved==Selected)return;
        project.Units[project.Units.FindIndex(u=>u.Id==selected)]=moved;
        project.RestPanels();Rebuild();
    }
    void CancelDrag()
    {
        if(moving==null)return;
        int index=project.Units.FindIndex(u=>u.Id==moving.Id);
        if(index>=0)project.Units[index]=moving;
        moving=null;
        project.RestPanels();Rebuild();
    }
    void Release()
    {
        if(moving==null || Selected is not Unit moved)return;
        int index=project.Units.IndexOf(moved);
        project.Units[index]=moving;
        moving=null;
        Edit(()=>project.Units[index]=moved);
    }
    void ClickScene(Point start,int hitId,ModifierKeys? clickModifiers=null)
    {
        if(hitId!=0)
        {
            Select(hitId);Switch(tool==Tool.Mounts?Tool.Mounts:Tool.Panels);return;
        }
        if(picked==null){selected=0;Refresh();return;}
        var ray=Ray(start);var eye=project.Camera.Eye;
        if(placing)
        {
            var unit=PositionedFromRay(picked,ray,Next(project.Units.Select(u=>u.Id)),clickModifiers);
            if(project.PlacementIssue(unit) is string error){Notice(error);return;}
            Edit(()=>{side=picked.Index;roofId=picked.Roof.Id;project.Units.Add(unit);});
            return;
        }
        side=picked.Index;roofId=picked.Roof.Id;
        Defaults(picked.Roof);
        selected=0;Refresh();
    }
    void Duplicate()
    {
        if(Selected==null)return;
        if(Selected.HasMount && Active!=null && MountFit.Issue(Active,Selected.Mount) is string reason){Notice(reason);return;}
        includeMount=Selected.HasMount;rackOnly=Selected.Empty;selected=0;Switch(rackOnly?Tool.Mounts:Tool.Panels);
        placing=true;Refresh();
    }
    void RotateUnit()
    {
        if(Selected is Unit u)Edit(()=>{
            project.Units[project.Units.IndexOf(u)]=u with {Landscape=!u.Landscape};
            Select(u.Id);
        });
        else {landscape=!landscape;Refresh();}
    }
    internal static bool RemovalKey(Key key)=>key is Key.Delete or Key.Back;
    void DeleteSelected()
    {
        if(tool==Tool.Mounts && clampTool==ClampTool.Move && relocating is Clamp chosen)
        {
            relocating=null;
            Edit(()=>project.Clamps.RemoveAll(c=>c.Key==chosen));
            return;
        }
        if(tool==Tool.Site){LeaveFlight();DeleteRoof();}
        else if(Selected!=null)Remove();
        else if(placing)Notice("Press Esc, select the part, then press Backspace or Delete.");
    }
    void Keys(object sender,KeyEventArgs e)
    {
        bool removal=RemovalKey(e.Key);
        if(removal && (e.OriginalSource is TextBox or ComboBox || Keyboard.FocusedElement is TextBox or ComboBox))return;
        if(HandlingWire && (removal || e.Key is Key.G or Key.Escape))
        {
            if(e.Key==Key.Escape){if(flying)EndWire(false);else EndGesture(false);}
            else if(!e.IsRepeat)WireGuide(removal);
            e.Handled=true;return;
        }
        if(gesture!=Gesture.None)
        {
            if(e.Key==Key.Escape)EndGesture(false);
            if(e.Key is not (Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl))e.Handled=true;
            return;
        }
        if(e.Key==Key.Escape && flightReady)
        {
            flightReady=false;Status();e.Handled=true;return;
        }
        if(e.Key==Key.Escape && flying)
        {
            LeaveFlight();e.Handled=true;return;
        }
        if(flying && e.Key is Key.LeftAlt or Key.RightAlt or Key.System){LeaveFlight();return;}
        if(!flying && Keyboard.FocusedElement is TextBox or ComboBox &&
            !Keyboard.Modifiers.HasFlag(ModifierKeys.Control))return;
        if(e.Key==Key.Tab)
        {
            if(!e.IsRepeat){if(flying)LeaveFlight();else EnterFlight();}
            e.Handled=true;return;
        }
        if(flying && IsDirection(e.Key))
        {
            if(!e.IsRepeat)MoveCamera(input.Change(e.Key,true,FlightTime.Event(e.Timestamp),Sprint),Vector2.Zero);
            e.Handled=true;
            return;
        }
        if(moving!=null || HandlingWire)return;
        if(flying && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key is Key.O or Key.N)LeaveFlight();
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if(e.Key==Key.S){Save(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));e.Handled=true;return;}
            if(e.Key==Key.O){Attempt(Open);e.Handled=true;return;}
            if(e.Key==Key.N){NewProject();e.Handled=true;return;}
        }
        if(e.Key==Key.Escape)
        {clampTool=ClampTool.None;placing=false;ResetWire();selected=0;surface.Focus();Refresh();e.Handled=true;return;}
        if(Keyboard.FocusedElement is TextBox or ComboBox)return;
        if(Keyboard.Modifiers==ModifierKeys.Control)
        {
            if(e.Key==Key.Z)History(false);
            if(e.Key==Key.Y)History(true);
            if(e.Key==Key.D)Duplicate();
        }
        else if(e.Key==Key.L)ToggleLock();
        else if(e.Key==Key.F)FocusSite(false);
        else if(removal)
        {
            e.Handled=true;
            if(!e.IsRepeat)DeleteSelected();
        }
        else if(e.Key==Key.R)RotateUnit();
    }
}
