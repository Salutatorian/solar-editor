namespace SolarEditor;

partial class Scene
{
    // Illustrative frames, scaled to the selected panel and the two rail lines.
    // SUNGOLDPOWER 1x2 Solar Mounting System, pp. 2–4 (inclined beams and sliding columns)
    // https://cdn.shopify.com/s/files/1/0323/4090/2025/files/1x2_solar_mounting_system_20251023.pdf
    // https://www.renogy.com/products/rv-tilt-mount-brackets
    // https://www.sic-solar.com/adjustable-legs-solar-tilt-roof-mount_p264.html
    public static (float Width,float Length) FrameFootprint(Support type) => type switch
    {
        Support.SunGoldFrame => (170,210),
        Support.HingedTriangle => (68,95),
        Support.SocketLegs => (90,110),
        _ => (100,80)
    };

    void FramePreview(Rack rack,bool installed)
    {
        var roof=Roof.Create(0,RoofStyle.Ground) with {Finish=Finish.Concrete};
        var deck=roof.Faces().First();
        bool ground=rack.Type==Support.SunGoldFrame;
        // Two bays form the example ground frame. On site the actual unit sets the dimensions.
        var sample=ground?Module.Default with {Width=2.4f,Height=2f}:Module.Default;
        var unit=new Unit(0,0,0,0,0,sample,rack);
        var plane=unit.Plane(deck);
        AdjustableFrame(unit,deck,plane,true,false,null);
        if(!installed)return;
        // Show the bearing surface and open module frames so the pivots remain visible.
        float depth=Math.Max(.046f,Math.Min(.13f,rack.Bolt));
        Block(deck,0,0,-depth*.5f,unit.Width+.16f,unit.Footprint+.30f,depth,new(.73f));
        int bays=ground?2:1;
        float w=unit.Width/bays-.012f;
        for(int i=0;i<bays;i++)
        {
            float x=(i-(bays-1)*.5f)*unit.Width/bays;
            for(int j=0;j<2;j++)
            {
                Block(plane,x+Sign(j)*(w-.026f)*.5f,0,-.022f,.026f,unit.Height,.044f,Trim);
                Block(plane,x,Sign(j)*(unit.Height-.026f)*.5f,-.022f,w-.052f,.026f,.044f,Trim);
            }
        }
    }

    // A frame spans both clamp rails. All dimensions here are metres. Positions are
    // solved from the inclined panel plane, then projected onto the actual deck.
    void AdjustableFrame(Unit unit,Face deck,Face panel,bool detail,bool focus,
                         ClampTracks? tracks)
    {
        var rack=unit.Mount;
        bool ground=rack.Type==Support.SunGoldFrame, triangle=rack.Type==Support.HingedTriangle;
        var xAxis=deck.U;
        var up=deck.N;
        float facing=rack.Tilt<0?-1:1;
        var towardFront=deck.V*facing;
        var light=new Vector3(.78f);
        var alloy=focus?Highlight:new Vector3(.60f);
        var steel=new Vector3(.39f);
        var recess=new Vector3(.095f);
        float span=panel.W*rack.Span;
        float railDistance=panel.H*rack.RailGap;
        var size=FrameFootprint(rack.Type);
        float plateW=size.Width*.001f*(rack.FootWidth/.1f);
        float plateD=size.Length*.001f*(rack.FootLength/.08f);
        float Height(Vector3 point)=>Vector3.Dot(point-deck.Center,up);
        Vector3 OnDeck(Vector3 point)=>point-up*Height(point);
        Vector3 At(float x,float along,float beneath) => panel.Point(x,along*facing,-.084f-beneath);
        float half=railDistance*.5f;
        float clearance=Height(At(0,half,0));
        // Preserve the panel/rail interface for shallow custom heights and folded supports.
        float fit=Math.Clamp(clearance/(ground?.118f:.082f),.045f,1);
        float beamH=(ground?.055f:.024f)*fit;
        float beamW=ground?.045f:.036f;
        float plateH=(ground?.008f:.004f)*fit;

        for(int row=0;row<2;row++)
        {
            if(ClampHardware.SystemOf(rack.Type).Fixed())Block(panel,0,Sign(row)*half,-.064f,panel.W,.045f,.04f,alloy);
            else if(tracks!=null)
                foreach(var run in tracks.For(unit.Id,row))LayoutRail(panel,run.Left,run.Right,run.Y,alloy);
            else LayoutRail(panel,-panel.W*.5f,panel.W*.5f,Sign(row)*half,alloy);
        }

        void Bar(Vector3 a,Vector3 b,float width,float h,Vector3 color)
        {
            var delta=b-a;
            float len=delta.Length();
            if(len<1e-5f)return;
            var axis=delta/len;
            Box((a+b)*.5f,xAxis,axis,Vector3.Normalize(Vector3.Cross(xAxis,axis)),width,len,h,color);
        }
        void Bolt(Vector3 point,Vector3 axis,float radius)
        {
            if(detail)
                Beam(point,point+axis*(radius*.44f),radius*2.2f,steel,10);
            Beam(point+axis*(radius*.32f),point+axis*(radius*1.74f),radius*1.65f,light,6);
        }
        void Pivot(Vector3 p,float width,float radius)
        {
            var side=xAxis*(width*.5f);
            Beam(p-side,p+side,radius,steel,detail?10:6);
            if(!detail)return;
            Bolt(p+side,xAxis,radius);
            Bolt(p-side,-xAxis,radius);
        }

        void Foot(Vector3 p,bool front)
        {
            if(deck.Roof.Style==RoofStyle.Carport)CarportFoot(deck,deck.Local(p));
            Box(p+up*(plateH*.19f),xAxis,deck.V,up,plateW,plateD,plateH*.38f,recess);
            Box(p+up*(plateH*.68f),xAxis,deck.V,up,plateW,plateD,plateH*.64f,alloy);
            if(!detail || !rack.Drilled)return;
            float r=Math.Min(rack.Diameter*.5f,Math.Min(plateW,plateD)*.081f);
            for(int k=0;k<2;k++)
            {
                var seat=p+up*plateH+xAxis*(Sign(k)*plateW*.34f)+towardFront*((front?1:-1)*plateD*.27f);
                Beam(seat-up*rack.Bolt,seat,r,steel,6);
                Bolt(seat,up,r);
            }
        }

        // Two cheeks and a through-bolt form a fork at each hinged bearing.
        void Fork(Vector3 seat,Vector3 eye,float width,float size)
        {
            float ear=Math.Min(.006f,width*.17f);
            for(int k=0;k<2;k++)
            {
                var shift=xAxis*(Sign(k)*(width+ear)*.5f);
                var dir=eye-seat;
                if(dir.LengthSquared()>1e-10f)
                    Bar(seat+shift,eye+shift+Vector3.Normalize(dir)*(size*.34f),ear,size,alloy);
            }
            Pivot(eye,width+2*ear,Math.Min(.006f,size*.18f));
        }
        // A rectangular perforated inner member. Solid strips border actual through-slots.
        void IndexBar(Vector3 a,Vector3 b,float width,float height)
        {
            var axis=b-a;
            float len=axis.Length();
            if(len<.045f || !detail){Bar(a,b,width,height,light);return;}
            axis/=len;
            var across=Vector3.Normalize(Vector3.Cross(xAxis,axis));
            float slot=height*.34f;
            for(int i=0;i<2;i++)
            {
                var shift=across*(Sign(i)*(height+slot)*.25f);
                Bar(a+shift,b+shift,width,(height-slot)*.5f,light);
            }
            int count=Math.Clamp((int)(len/.052f),1,12);
            float step=len/count;
            float stop=0;
            for(int i=0;i<count;i++)
            {
                float pos=step*(i+.5f);
                float cut=Math.Min(.010f,step*.19f);
                Bar(a+axis*stop,a+axis*(pos-cut),width,slot,light);
                stop=pos+cut;
            }
            Bar(a+axis*stop,b,width,slot,light);
        }

        void Slide(Vector3 bottom,Vector3 top,float width,bool round)
        {
            float length=Vector3.Distance(bottom,top);
            if(length<.002f)return;
            var axis=(top-bottom)/length;
            var neck=bottom+axis*(length*.56f);
            var ring=axis*Math.Min(.009f,length*.08f);
            float inner=width*.74f;
            if(round)
            {
                Beam(bottom,neck,width*.5f,steel,detail?14:7);
                Beam(neck,top,inner*.5f,light,detail?14:7);
                Beam(neck-ring,neck+ring,width*.58f,Trim,detail?14:7);
            }
            else
            {
                Bar(bottom,neck,width,width,alloy);
                IndexBar(neck,top,inner,inner);
                Bar(neck-ring,neck+ring,width+.004f*fit,width+.004f*fit,steel);
            }
            if(length>.065f && detail)Pivot(neck-ring*1.9f,width+.004f*fit,.0045f*fit);
        }

        for(int col=0;col<2;col++)
        {
            float x=Sign(col)*span*.5f;
            if(ground || triangle)
            {
                // Continuous inclined side member carries both transverse rails.
                float reach=Math.Min(panel.H*.5f,half+.032f);
                var a=At(x,-reach,beamH*.5f);
                var b=At(x,reach,beamH*.5f);
                Bar(a,b,beamW,beamH,alloy);
                if(detail)
                {
                    var inset=xAxis*(Sign(col)*beamW*.51f);
                    Bar(a+inset,b+inset,.0015f,beamH*.36f,steel);
                    for(int i=0;i<2;i++)
                        Pivot(At(x,Sign(i)*half,beamH*.5f),beamW+.003f,.004f*fit);
                }
            }

            if(ground)
            {
                // The projected base spacing contracts with tilt. The front sleeve
                // changes extension while the rear upright meets the same beam.
                var back=At(x,-half*.70f,beamH*.65f);
                var front=At(x,half*.70f,beamH*.65f);
                var rearFoot=OnDeck(back);
                var frontFoot=OnDeck(front);
                Foot(rearFoot,false);Foot(frontFoot,true);
                var bottom=rearFoot+up*plateH;
                Bar(bottom,back,.048f,.048f*fit,steel);
                Slide(frontFoot+up*plateH,front,.043f*fit,false);
                Pivot(back,.056f,.006f*fit);
                Pivot(front,.056f,.006f*fit);
                var shift=xAxis*(Sign(col)*.031f);
                var heel=Vector3.Lerp(bottom,back,.32f)+shift;
                var knee=At(x,half*.22f,beamH*.63f)+shift;
                Bar(heel,knee,.018f,.028f*fit,alloy);
                if(detail)
                {
                    Pivot(heel,.021f,.0045f*fit);Pivot(knee,.021f,.0045f*fit);
                    foreach(var p in new[]{frontFoot,rearFoot})
                    {
                        var seat=p+up*plateH;
                        for(int k=0;k<2;k++)
                        {
                            var toe=seat+towardFront*(Sign(k)*Math.Min(.068f,plateD*.36f));
                            Bar(toe,seat+up*Math.Min(.063f*fit,Height(front)*.56f),.013f,.011f*fit,steel);
                        }
                    }
                }
            }
            else if(triangle)
            {
                // A deck channel, a front hinge and a pin-indexed rear link form each triangle.
                var hinge=At(x,half,beamH*.55f);
                var upper=At(x,-half*.64f,beamH*.55f);
                var toe=OnDeck(hinge);
                var heel=toe-towardFront*railDistance;
                Foot(toe,true);Foot(heel,false);
                var lift=up*(plateH+.008f*fit);
                Bar(heel+lift,toe+lift,.045f,.016f*fit,steel);
                Fork(toe+lift,hinge,beamW,.025f*fit);
                var lower=heel+up*(plateH+.039f*fit);
                Fork(heel+lift,lower,.027f,.025f*fit);
                Slide(lower,upper,.027f*fit,false);
                Pivot(upper,beamW+.012f,.0048f*fit);
            }
            else
            {
                for(int i=0;i<2;i++)
                {
                    var seat=At(x,Sign(i)*half,0);
                    var socket=seat-panel.N*(.020f*fit);
                    float offset=Math.Min(.072f,Height(socket)*.16f);
                    var foot=OnDeck(socket)+towardFront*(Sign(i)*offset);
                    Foot(foot,i==1);
                    var pivot=foot+up*(plateH+.024f*fit);
                    var plate=foot+up*plateH;
                    Beam(plate,plate+up*(.006f*fit),.027f*fit,steel,detail?14:7);
                    Fork(plate+up*(.006f*fit),pivot,.032f*fit,.026f*fit);
                    Slide(pivot,socket,.031f*fit,true);
                    Box(seat-panel.N*(.002f*fit),xAxis,panel.V,panel.N,.052f,.044f,.004f*fit,alloy);
                    Fork(seat,socket,.024f*fit,.022f*fit);
                }
            }
        }
    }
}
