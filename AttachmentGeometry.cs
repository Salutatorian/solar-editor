namespace SolarEditor;

partial class Scene
{
    public void AttachmentGeometry(Rack rack, bool installed, bool layout=false)
    {
        if(MountFit.Adjustable(rack.Type))
        {
            FramePreview(rack,installed);
            return;
        }
        // Local drawings use millimetres. Only horizontal dimensions follow the two footprint scales.
        float sx = Math.Max(.001f, rack.FootWidth / .1f);
        float sz = Math.Max(.001f, rack.FootLength / .08f);
        var right = Vector3.UnitX;
        var front = Vector3.UnitZ;
        var alloy = new Vector3(.72f);
        var polish = new Vector3(.88f);
        var steel = new Vector3(.44f);
        var dark = new Vector3(.23f);
        var rubber = new Vector3(.095f);
        var sheet = new Vector3(.54f);

        Vector3 At(float x, float y, float z) => new(x * sx * .001f, y * .001f, z * sz * .001f);
        void Plate(float x, float y, float z, float w, float h, float d, Vector3 color) =>
            Box(At(x,y,z), right, front, Up, w * sx * .001f, d * sz * .001f, h * .001f, color);
        void Strut(Vector3 a, Vector3 b, float width, float thickness, Vector3 color)
        {
            var axis = Vector3.Normalize(b - a);
            Box((a + b) / 2, right, axis, Vector3.Cross(axis, right), width * sx * .001f,
                Vector3.Distance(a,b), thickness * .001f, color);
        }

        // A capped, tapered extrusion with elliptical sections for scaled collars and flashing.
        void Turn(Vector3 start, Vector3 axis, float length, float bottom, float top, Vector3 color,
                  int sides = 32, bool stretch = false)
        {
            var end = start + axis * length;
            var u = Math.Abs(axis.Y) > .95f ? right : Up;
            var v = Vector3.Cross(axis, u);
            if (stretch) { u *= sx; v *= sz; }
            Vector3 Radial(int i)
            {
                float a = i * MathF.Tau / sides;
                return u * MathF.Cos(a) + v * MathF.Sin(a);
            }
            var prev = Radial(0);
            for (int i = 1; i <= sides; i++)
            {
                var next = Radial(i);
                var a = start + prev * bottom;
                var b = start + next * bottom;
                var c = end + next * top;
                var d = end + prev * top;
                var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
                Quad(a,b,c,d,n,color);
                Quad(start,b,a,start,-axis,color);
                Quad(end,d,c,end,axis,color);
                prev = next;
            }
        }
        void Collar(float y, float height, float r1, float r2, Vector3 color) =>
            Turn(At(0,y,0), Up, height * .001f, r1 * .001f, r2 * .001f, color, 48, true);

        void Head(Vector3 seat, Vector3 axis, float r)
        {
            Turn(seat, axis, .34f*r, 2.28f*r, 2.28f*r, dark);
            Turn(seat+axis*(.34f*r), axis, .4f*r, 2.4f*r, 2.32f*r, polish);
            Turn(seat+axis*(.74f*r), axis, 1.25f*r, 1.88f*r, 1.88f*r, alloy, 6);
            Turn(seat+axis*(1.99f*r), axis, .21f*r, 1.88f*r, 1.58f*r, polish, 6);
            Turn(seat+axis*(2.2f*r), axis, .02f*r, .81f*r, .81f*r, dark, 6);
        }
        void Anchor(float x, float y, float z)
        {
            var seat = At(x,rack.Stack*1000,z);
            if (rack.Stack > y*.001f)
                Turn(At(x,y,z),Up,rack.Stack-y*.001f,rack.Diameter,rack.Diameter,steel,12);
            float radius = Math.Max(.0005f, rack.Diameter / 2);
            float length = Math.Max(.001f, rack.Bolt);
            var end = seat - Up * length;
            float taper = Math.Min(length * .35f, radius * 1.9f);
            Head(seat, Up, radius);
            Turn(end + Up*taper, Up, length - taper, radius*.82f, radius*.82f, steel, 20);
            Turn(end, Up, taper, radius * (rack.Xpt ? 1.08f : .04f), radius*.82f, alloy, 20);
            if (rack.Xpt)
            {
                Turn(end + Up*taper, Up, Math.Min(.018f, length*.35f), radius*1.1f, radius, polish, 20);
                Turn(seat + Up*(radius*2.2f), Up, radius*.8f, radius*.88f, radius*.88f, steel, 16);
            }
            if(layout)return;
            // Helical crest, with a bounded subdivision count for unusually long anchors.
            float start = rack.Xpt ? Math.Max(taper, length * .63f) : taper;
            float pitch = Math.Max(radius * .76f, length / 48);
            int steps = (int)((length - start) * 16 / pitch);
            for (int i = 0; i < steps; i++)
            {
                float phase = MathF.Tau * i / 16;
                Vector3 r0 = new(MathF.Cos(phase), 0, MathF.Sin(phase));
                Vector3 r1 = new(MathF.Cos(phase + MathF.Tau / 16), 0, MathF.Sin(phase + MathF.Tau / 16));
                var a = end + Up*(start + i*pitch/16);
                var b = a + Up*(pitch/16);
                for (int flank=0; flank<2; flank++)
                {
                    float sign = Sign(flank);
                    var slope = Up*(pitch * .24f * sign);
                    var normal = Vector3.Normalize(r0 + r1 + Up*(sign*2));
                    Quad(a+r0*radius, b+r1*radius, b+r1*(radius*.79f)+slope, a+r0*(radius*.79f)+slope, normal, polish);
                }
            }
        }
        void Rail(float y, float z = 0, float length = 224)
        {
            if (installed) PreviewRail(At(0,y,z), Math.Max(.13f, length * sx * .001f));
        }
        void Roof(float w, float d, float h, Vector3 color)
        {
            if (installed) Plate(0,-h/2,0,w,h,d,color);
        }
        // Closed strips make profiles readable from the underside as well as from above.
        void Profile(float x0, float y0, float x1, float y1, float z, float depth, float gauge, Vector3 color)
        {
            var a = At(x0,y0,z-depth/2);
            var b = At(x1,y1,z-depth/2);
            var dz = front * (depth*sz*.001f);
            var down = Up * (gauge*.001f);
            var n = Vector3.Normalize(Vector3.Cross(front,b-a)) * Math.Sign(x1 - x0);
            Quad(a,b,b+dz,a+dz,n,color);
            Quad(a-down,b-down,b+dz-down,a+dz-down,-n,color*.82f);
            Quad(a,b,b-down,a-down,-front,color*.87f);
            Quad(a+dz,b+dz,b+dz-down,a+dz-down,front,color*.87f);
            Quad(a,a+dz,a+dz-down,a-down,-right,color*.87f);
            Quad(b,b+dz,b+dz-down,b-down,right,color*.87f);
        }
        void RibRoof(float flat, float outside, float half, float depth)
        {
            if (!installed) return;
            Plate(0,-.8f,0,2*flat,1.6f,depth,sheet);
            foreach (float s in new[] { -1f, 1f })
            {
                Profile(s*flat,0,s*outside,-23,0,depth,1.6f,sheet);
                Plate(s*(outside+half)/2,-23.8f,0,half-outside,1.6f,depth,sheet);
            }
        }

        // Vertical slotted cheek, with semicircular ends cut through the full thickness.
        void SlottedFoot(float y, float z, float width)
        {
            const float radius = 6;
            float cheek = width/2 - radius;
            foreach (float sign in new[] { -1f, 1f })
            {
                Plate(sign*(radius+cheek/2), y+34, z, cheek, 68, 7, alloy);
                for (int i=0; i<4; i++)
                    Plate(sign*(width/2-2-i*2),y+34,z+3.7f,.75f,64,.4f,polish);
                for (int i=0; i<16; i++)
                {
                    float t = i*MathF.PI/16;
                    float next = (i+1)*MathF.PI/16;
                    float limit = sign>0 ? y+68 : y;
                    var a = At(MathF.Cos(t)*radius,y+34+sign*(15+MathF.Sin(t)*radius),z-3.5f);
                    var b = At(MathF.Cos(next)*radius,y+34+sign*(15+MathF.Sin(next)*radius),z-3.5f);
                    var c = b with {Y=limit*.001f};
                    var d = a with {Y=limit*.001f};
                    var dz = front*(.007f*sz);
                    Quad(a,b,c,d,-front,alloy);
                    Quad(a+dz,b+dz,c+dz,d+dz,front,alloy);
                    Quad(a,b,b+dz,a+dz,Vector3.Normalize(Vector3.Cross(front,b-a)*sign),steel);
                    Quad(c,d,d+dz,c+dz,Up*sign,polish);
                }
            }
            if (installed)
            {
                var seat = At(0,y+37,z+3.5f);
                Head(seat,front,.0045f);
                Turn(seat,-front,.007f*sz+.008f,.004f,.004f,steel,20);
                PreviewRail(At(0,y+17,z-3.5f)-front*.0225f,Math.Max(.15f,.22f*sx));
            }
        }
        void Flashing(bool tall)
        {
            float width = tall ? 230 : 225;
            float depth = tall ? 300 : 290;
            Plate(0,1,0,width,2,depth,steel);
            for (int i=0; i<2; i++) Plate(Sign(i)*(width/2-2),3,0,4,2,depth,alloy);
            Collar(2,5,74,68,dark);
            Collar(7,14,68,47,steel);
            Collar(21,5,46,44,rubber);
            if (installed)
            {
                Plate(0,-11,0,width+75,22,depth+90,dark);
                Plate(0,-48,0,78,52,depth+90,sheet);
                Plate(0,3,-depth*.44f,width+75,5,depth*.36f,dark);
            }
        }

        switch (rack.Type)
        {
            case Support.CrossRail:
                Plate(0,1.5f,0,106,3,85,rubber);
                Plate(0,7,0,106,8,85,alloy);
                SlottedFoot(11,-36,78);
                Anchor(0,11,12);
                Roof(208,172,19,sheet);
                if (installed) Plate(0,-44,0,75,50,172,steel);
                break;

            case Support.TPost:
                Plate(0,1.5f,0,165,3,67,rubber);
                Plate(0,9,0,165,12,67,alloy);
                Plate(0,46,0,34,62,45,steel);
                Plate(0,81,0,146,8,59,alloy);
                for (int i=0; i<2; i++)
                {
                    float side = Sign(i);
                    Profile(side*17,53,side*46,20,0,9,5,steel);
                    Plate(side*65,86,0,10,2,57,polish);
                    Anchor(side*62,15,0);
                }
                Roof(245,143,72,Concrete);
                Rail(87);
                break;

            case Support.FlashFoot:
                Flashing(false);
                Collar(26,7,41,39,polish);
                Plate(0,36,0,61,6,67,alloy);
                SlottedFoot(39,-30,54);
                Anchor(0,39,7);
                break;

            case Support.TileHook:
                Plate(0,4,-47,125,8,150,steel);
                foreach (float s in new[] { -1f, 1f })
                {
                    Anchor(s*44,8,-88);
                    Anchor(s*44,8,0);
                    Plate(s*16,12,-42,5,8,118,polish);
                }
                Plate(0,35,-80,29,54,8,alloy);
                Strut(At(0,58,-83),At(0,65,72),29,8,alloy);
                Plate(0,77,69,29,30,8,alloy);
                Plate(0,89,50,43,7,45,polish);
                if (installed)
                {
                    Plate(0,-27,-45,168,54,160,sheet);
                    for (int i=0; i<36; i++)
                    {
                        float x0 = (i-18)*5, x1 = x0+5;
                        float Tile(float x) => 35 - 12*MathF.Cos(x*MathF.Tau/85);
                        Profile(x0,Tile(x0),x1,Tile(x1),32,190,11,dark);
                    }
                }
                Rail(92.5f,50);
                break;

            case Support.SeamClamp:
                if (installed)
                {
                    Plate(0,-1,0,184,2,184,sheet);
                    Plate(0,15,0,5,30,184,sheet);
                    Plate(0,31,0,12,7,184,sheet);
                }
                for (int i=0; i<2; i++)
                {
                    float s = Sign(i);
                    Plate(s*20,28,0,25,48,89,alloy);
                    Plate(s*5.5f,15,0,4,17,89,dark);
                    Plate(s*34,31,0,3,38,88,steel);
                    for (int j=0; j<3; j++) Plate(s*20,18+j*5,45,17,1.6f,1,steel);
                    var seat = At(35.5f,20,s*24);
                    Turn(seat,-right,.067f*sx,.005f,.005f,steel,20);
                    Head(seat,right,.005f);
                    Head(At(-35.5f,20,s*24),-right,.005f);
                }
                Plate(0,56,0,74,8,95,steel);
                Plate(0,63,0,57,6,73,alloy);
                for (int i=0; i<2; i++)
                    Plate(0,69,Sign(i)*16,57,6,9,polish);
                Head(At(0,66,0), Up,.004f);
                if (installed) Plate(0,76,0,136,8,52,alloy);
                break;

            case Support.MiniRail:
                RibRoof(38,61,99,174);
                Plate(0,1.5f,0,106,3,85,rubber);
                Plate(0,5,0,106,4,85,alloy);
                for (int i=0; i<2; i++)
                {
                    float s=Sign(i);
                    Plate(0,23,s*16,106,32,4,steel);
                    Plate(0,40,s*14,106,4,17,polish);
                    Plate(0,35,s*7,106,7,3,alloy);
                    Plate(0,22,s*18,106,3,2,polish);
                    for (int j=0; j<2; j++) Anchor(Sign(j)*24,7,s*30);
                }
                if (installed)
                {
                    Plate(0,45,0,30,6,53,steel);
                    Head(At(0,48,0), Up,.004f);
                }
                break;

            case Support.Ballast:
                Plate(0,5,0,290,10,320,rubber);
                Plate(0,13,0,290,6,320,steel);
                for (int i=0; i<2; i++)
                {
                    float s=Sign(i);
                    Plate(s*141,35,0,8,42,320,alloy);
                    Plate(s*76,57,0,111,82,291,Concrete);
                    Plate(s*76,100,0,104,4,284,sheet);
                    Plate(0,36,s*157,282,40,6,alloy);
                    Plate(0,42,s*161,32,4,4,steel);
                }
                Strut(At(0,16,-139),At(0,144,0),27,23,steel);
                Strut(At(0,16,139),At(0,144,0),27,23,steel);
                Plate(0,144,0,88,10,65,alloy);
                Head(At(14,130,0),right,.007f);
                Roof(403,400,28,dark);
                Rail(149,0,380);
                break;

            case Support.Tripod:
                Plate(0,4,0,160,8,170,alloy);
                Plate(0,14,0,45,12,160,steel);
                for (int i=0; i<2; i++)
                {
                    Anchor(Sign(i)*59,8,-57);
                    Anchor(Sign(i)*59,8,57);
                }
                float apex = 52+135*MathF.Tan(Math.Clamp(Math.Abs(rack.Tilt),8,52)*Rad);
                Strut(At(0,21,-66), At(0,apex,-66),22,20,steel);
                Strut(At(0,23,64), At(0,apex,-66),24,15,steel);
                Strut(At(0,apex,-74), At(0,49,74),36,10,alloy);
                Plate(0,31,66,28,35,23,alloy);
                Plate(0,apex+6,-66,58,7,49,polish);
                Head(At(13,apex-8,-66),right,.006f);
                Head(At(15,35,66),right,.006f);
                Roof(218,225,65,Concrete);
                Rail(apex+9.5f,-66);
                break;

            case Support.BalconyHook:
                if (installed)
                {
                    Turn(At(-114,0,0), right, .228f*sx,.026f,.026f,sheet,44);
                    Plate(-78,-72,0,21,123,21,steel);
                }
                for (int i=0; i<24; i++)
                {
                    float angle = MathF.PI*i/24;
                    float next = MathF.PI*(i+1)/24;
                    var a = At(0,30*MathF.Sin(angle),30*MathF.Cos(angle));
                    var b = At(0,30*MathF.Sin(next),30*MathF.Cos(next));
                    Strut(a,b,54,8,alloy);
                }
                Plate(0,-28,-30,54,57,8,alloy);
                Plate(0,-66,30,54,133,8,alloy);
                Plate(0,-125,53,63,10,54,alloy);
                for(int i=0; i<2; i++)
                {
                    float x=Sign(i)*15;
                    Turn(At(x,-33,34),-front,.071f*sz,.004f,.004f,steel,16);
                    Head(At(x,-33,34),front,.004f);
                    Head(At(x,-33,-34),-front,.004f);
                }
                Plate(0,-77,35,19,44,2,dark);
                Rail(-120,57);
                break;

            case Support.GroundPost:
                Plate(0,7,0,160,14,170,alloy);
                for (int i=0; i<4; i++) Anchor(Sign(i%2)*59,14,Sign(i/2)*63);
                float height = Math.Clamp(rack.Lift*1000-85,115,800);
                Collar(14,27,51,46,steel);
                Collar(41,height-41,36,36,alloy);
                Collar(height-35,34,42,42,steel);
                Head(At(0,height-20,42),front,.007f);
                Plate(0,height+5,0,151,12,83,polish);
                for (int i=0; i<2; i++) Profile(Sign(i)*39,height-33,Sign(i)*70,height,0,12,8,steel);
                Roof(290,265,110,Concrete);
                Rail(height+11,0,335);
                break;

            case Support.RibBracket:
                RibRoof(15,34,75,165);
                for (int i=0; i<2; i++)
                {
                    float s=Sign(i);
                    Profile(s*15,2,s*34,-21,0,91,2,rubber);
                    Profile(s*15,7,s*36,-18,0,91,5,alloy);
                    var normal = Vector3.Normalize(new Vector3(s*25,21*sx,0));
                    for (int j=0; j<2; j++) Head(At(s*27,7-25*12/21f,Sign(j)*27),normal,.003f);
                }
                Plate(0,1,0,30,2,91,rubber);
                Plate(0,4.5f,0,31,5,91,alloy);
                Anchor(0,7,-30);
                Anchor(0,7,30);
                Plate(0,12,0,32,10,41,steel);
                Plate(0,20,0,51,6,45,polish);
                Rail(23,0,169);
                break;

            case Support.CorrugatedSaddle:
                float Wave(float x) => 9*(MathF.Cos(x*MathF.Tau/68)-1);
                if (installed)
                    for (int i=-34; i<34; i++)
                        Profile(i*2.5f,Wave(i*2.5f),(i+1)*2.5f,Wave((i+1)*2.5f),0,125,1.6f,sheet);
                for(int i=-15; i<15; i++)
                {
                    float x0=30.5f*i/15, x1=30.5f*(i+1)/15;
                    Profile(x0,Wave(x0)+2,x1,Wave(x1)+2,0,44.45f,2,rubber);
                    Profile(x0,Wave(x0)+6,x1,Wave(x1)+6,0,44.45f,4,alloy);
                }
                Plate(0,8,0,32,5,44.45f,alloy);
                for (int i=0; i<2; i++) Anchor(0,10.5f,Sign(i)*13);
                Plate(0,18,0,31,15,11,steel);
                Plate(0,28,0,41,5,44,polish);
                Rail(30.5f,0,140);
                break;

            case Support.BondedBase:
                Plate(0,3,0,127,6,203.2f,rubber);
                Plate(0,11,0,127,10,203.2f,alloy);
                for (int i=0; i<2; i++)
                {
                    float s=Sign(i);
                    Profile(s*49,21,s*36,110,0,203.2f,7,steel);
                    Plate(s*48,18,0,20,5,203.2f,polish);
                    Plate(s*38,107,0,19,8,203.2f,alloy);
                    Plate(s*58,113,0,7,13,203.2f,steel);
                    for (int j=0; j<4; j++) Plate(s*(48-j*3),28+j*20,0,6,3,203,polish);
                }
                Plate(0,114.6f,0,116,10,203.2f,alloy);
                Plate(0,121,0,50,3,61,dark);
                if (!installed) Head(At(0,122,0), Up,.004f);
                Roof(238,269,17,steel);
                Rail(122.5f,0,265);
                break;

            case Support.Stanchion:
                Flashing(true);
                Collar(26,8,44,41,polish);
                Collar(34,6,40,34,rubber);
                Collar(40,98,33,33,alloy);
                Collar(132,14,37,37,steel);
                Collar(146,5,38,34,polish);
                Plate(0,156,0,97,10,68,alloy);
                for (int i=0; i<2; i++) Anchor(Sign(i)*92,2,0);
                Head(At(0,138,37),front,.005f);
                Rail(161,0,289);
                break;
        }
    }
}
