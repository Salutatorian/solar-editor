namespace SolarEditor;

partial class Scene
{
    void DrawHouse(BoardPart item,bool selected,float lid,IReadOnlyCollection<HouseTrip>? trips,Vector3? origin=null)
    {
        var mesh=new DeviceMesh(this,item.Spec,origin??item.Center,item.Open,selected,item.On);
        if(HousePanel.IsOutlet(item))mesh.WallPlate(item);
        else mesh.HouseCabinet(item,lid<0?(item.Open?1:0):Math.Clamp(lid,0,1),trips);
    }

    sealed partial class DeviceMesh
    {
        public void WallPlate(BoardPart plate)
        {
            bool ev=plate.Model==HousePanel.Large;
            float w=spec.WidthMm,h=spec.HeightMm;
            Housing(0,0,3,w-1,h-1,6,.48f,6);
            Housing(0,0,ev?7:5,w-.35f,h-.35f,ev?12:6,.90f,6);
            Housing(0,0,ev?11:7,w-5,h-5,ev?7:3,.97f,5);
            if(ev)
            {
                Stud(0,0,20.3f,36,6,.153f,32);
                Stud(0,0,20.5f,34,3,.048f,32);
                foreach(float s in new[]{-1,1})foreach(float t in new[]{-1,1})
                    Fastener(42*s,48*t,14.9f,3.5f);
                Print("14-50R",0,-45,14.9f,6,.29f);
            }
            else
            {
                Fastener(0,0,8.7f,2.3f);
                for(int i=0;i<2;i++)
                {
                    var p=HousePanel.Contact(spec,i);
                    Stud(p.X,p.Y,8.9f,18.6f,2,.37f,28);
                    Stud(p.X,p.Y,9,17.5f,2,.067f,28);
                    Print((i+1).ToString(),-24,p.Y,8.7f,4.7f,.42f);
                }
            }
            var insert=ServiceInsert.Faces[ev?2:plate.Model==HousePanel.Duplex?3:4];
            for(int i=0;i<spec.Ports.Length;i++)
                insert.Draw(scene,HousePanel.Terminal(spec,center,i));
            if(plate.PanelId!=0)
            {
                float top=ev?45:47,z=ev?14.94f:8.86f;
                Pad(0,top,z,ev?62:51,12,.64f,.8f);
                Print($"P{plate.PanelId} - {plate.CircuitSlot}",0,top,z+.45f,5.45f,.184f);
            }
        }

        // PN3030B1100C-W cut sheet, 2020. The trim and can have separate
        // footprints. The interior and simulated feed lanes are schematic.
        public void HouseCabinet(BoardPart p,float fraction,IReadOnlyCollection<HouseTrip>? trips)
        {
            HousePan(p.Interior);
            if(p.Interior)HouseInterior();
            else HouseTrim();
            HouseBreakers(p,trips);
            if(!p.Interior)HouseDoor(p,fraction);
        }

        void HousePan(bool interior)
        {
            Housing(0,0,3,361.9f,660.4f,5.8f,.43f,4);
            Pad(0,0,6,355,655,1,.526f);
            Pad(0,328,49.2f,361.9f,4.3f,98.5f,.532f);
            Pad(0,-328,38.3f,361.9f,4.3f,64,.399f);
            // Four board leads share the same CAD entries as the cable solver.
            scene.EntryPlates(spec,center);
            foreach(int side in new[]{-1,1})
            {
                Pad(side*179,0,49.3f,3.8f,656,98.5f,.486f);
                Pad(side*173,0,97.3f,14,652,2.4f,.612f);
                foreach(int sign in new[]{-1,1})
                {
                    Fastener(side*174,sign*305,98.6f,3.1f);
                    // Nested stamped knockouts viewed from either side.
                    Vector3 axis=X*side;
                    void Ring(float y,float z,float r)
                    {
                        var tip=Body(side*181.3f,sign*y,z);
                        Pin(tip,axis,r*Mm,.0011f,.23f,24);
                        Pin(tip+axis*.0003f,axis,(r-.9f)*Mm,.001f,.56f,24);
                    }
                    foreach(float r in new[]{37,31,25,18})Ring(274,49,r);
                    Ring(216,32,16);Ring(216,32,12);
                    for(int k=0;k<3;k++)Ring(187-33*k,68,10.5f);
                    Ring(167,32,10.5f);Ring(135,32,10.5f);
                    if(!interior)continue;
                    for(int i=0;i<3;i++)
                    {
                        float r=31-i*6;
                        Stud(side*130,sign*278,7+i*.4f,r,1,.235f,24);
                        Stud(side*130,sign*278,7.2f+i*.4f,r-1,1,.558f,24);
                    }
                    Stud(side*65,sign*304,7,15,1,.238f,20);
                    Stud(side*65,sign*304,7.4f,13.8f,1,.549f,20);
                }
            }
        }

        void HouseTrim()
        {
            // A folded perimeter surrounds a recessed dead front. Leave the
            // service entries open behind the lower flange.
            Housing(0,0,75,356,646,17,.595f,8);
            Pad(0,-54,83.69f,126,383,.3f,.17f);
            Pad(0,HousePanel.MainY,83.69f,69,52,.3f,.087f);
            // Raised lower return conceals the four simulated wire tails.
            Housing(0,-283,99.6f,275,72,12,.549f,3);
            Pad(0,-248,96,275,2,23,.467f);
            Print("PN3030B1100C",0,-269,106,6,.191f);
            foreach(int s in new[]{-1,1})
            {
                Pad(0,s*337,111,393.7f,15.1f,4.4f,.497f);
                Pad(s*189.3f,0,111,15.1f,659,4.4f,.497f);
                Pad(s*183,0,106,6,659,11,.611f);
                Pad(0,s*326.5f,106,370,6,11,.611f);
                Pad(s*160,0,99.4f,40,648,3.4f,.594f);
                Pad(0,s*306,s>0?99.4f:105.1f,280,36,3.4f,.594f);
                Pad(0,s*288,91,283,4,19,.465f);
                Pad(s*139,0,91,4,572,19,.465f);
                Pad(s*166,0,101.5f,2,620,1.5f,.377f);
                Pad(0,s*310,101.5f,334,2,1.5f,.377f);
                foreach(int t in new[]{-1,1})Fastener(s*175,t*297,101.9f,4);
                Fastener(0,s*299,s>0?102:107.1f,4.4f);
            }
        }

        void HouseInterior()
        {
            var copper=new Vector3(.764f,.445f,.249f);
            Housing(0,-35,14,241,411,14,.188f,5);
            Housing(0,181,18,124,95,22,.245f,5);
            foreach(int side in new[]{-1,1})
            {
                Pad(60*side,-50,25,25,386,9,.244f);
                Pad(44*side,-50,30,10,387,5,.738f);
                Plate(28*side,-50,34,9,387,4,copper);
                Pad(85*side,-50,28,21,386,9,.447f);
                Pad(103*side,67,36,13,160,19,.647f);
                Pad(160*side,132,19,12,185,16,.663f);
                for(int k=0;k<17;k++)
                {
                    float y=208-k*10;
                    Fastener(side*160,y,28,3.5f);
                    if(k<15)Fastener(side*103,135-k*10,46,3.5f);
                }
                Pad(side*158,232,22,19,22,22,.468f);
                Fastener(side*158,232,34,6.5f);
                Print("G",side*139,232,9,8);
                Pad(side*37,165,47,25,30,30,.466f);
                Fastener(side*37,165,62,8);
                for(int row=0;row<15;row++)
                {
                    float y=HousePanel.RowY(2*row+1);
                    Pad(side*82,y,38,15,19,14,.181f);
                    Pad(side*72,y,47,14,13,7,.67f);
                    Pad(side*64,y,49,5,14,8,.153f);
                }
            }
            for(int row=0;row<15;row++)
            {
                float y=HousePanel.RowY(2*row+1);
                int sign=row%2==0?-1:1;
                Plate(12*sign,y,37,35,11,5,copper);
                Plate(1*sign,y,45,5,14,15,copper);
            }
            // A distinct dark recess keeps the four editor connections
            // visually separate from the descriptive bars and stamped sheet.
            Housing(0,-278,45,190,60,50,.172f,4);
            for(int i=0;i<4;i++)
            {
                var p=HousePanel.Contact(spec,i);
                Pad(p.X,p.Y,70,37,28,9,.077f);
                Stud(p.X,p.Y,p.Z-2,10,9,.547f);
                Fastener(p.X,p.Y,p.Z-.4f,5.7f);
                Pad(p.X,p.Y+20,70,36,11,3,.867f);
                Print(spec.Ports[i][6..],p.X,p.Y+20,71.8f,6);
            }
            Print("AC IN",0,-298,70.6f,6,.882f);
        }

        void HouseBreakers(BoardPart p,IReadOnlyCollection<HouseTrip>? trips)
        {
            float y=HousePanel.MainY;
            Housing(0,y,55,96,59,51,.107f,4);
            Housing(0,y,82,65,47,6,.15f,3);
            Pad(0,y,85,40,37,2,.044f);
            var main=HousePanel.Lever(p,0);
            Housing(main.X,y,90,17,35,10,.235f,2);
            Pad(main.X,y,95,15,33,6,.107f);
            int stamp=scene.Vertices.Count;
            Print("100",main.X,y,98.4f,9.1f,.961f);
            Hinge(stamp,Body(main.X,y,98.4f),Matrix4x4.CreateRotationZ(MathF.PI*.5f));
            Print(on?"ON":"OFF",-main.X,y,86.3f,6.4f,.906f);
            if(!p.Interior)
            {
                Print("MAIN",62,y+7,84.3f,8);
                Print("100 A",62,y-7,84.3f,7);
            }
            for(int slot=1;slot<=HousePanel.Spaces;slot++)
            {
                var c=HousePanel.At(p,slot);
                int side=HousePanel.Side(slot);
                y=HousePanel.RowY(slot);
                if(!p.Interior)
                {
                    Print(slot.ToString(),side*75,y,84.4f,7.6f,.11f);
                    if(c==null)
                    {
                        Pad(side*32,y,83,59.5f,24.2f,4,.523f);
                        Pad(side*32,y+11.75f,85,59.5f,.78f,.55f,.741f);
                        Pad(side*32,y-11.65f,85,59.5f,.74f,.55f,.287f);
                    }
                }
                if(c==null)continue;
                if(p.Interior)
                {
                    Pad(side*49,y,59,87,24.75f,39,.108f);
                    Pad(side*84,y,77,14,19,10,.168f);
                    Fastener(side*84,y,82,5.4f);
                }
                Pad(side*32,y,80,59,24.5f,9,.081f);
                Pad(side*32,y,84.8f,55,21.5f,1.7f,.152f);
                Pad(side*31,y,86.4f,33,15,3,.036f);
                for(int k=-1;k<=1;k++)Pad(side*54,y+4*k,86,5,.96f,1,.29f);
                bool trip=trips?.Contains(new(p.Id,c.Slot))==true;
                var lever=HousePanel.Lever(p,slot,trip);
                Pad(lever.X,y,90,10,13,6,.227f);
                if(!trip)Print(c.On?"ON":"OFF",side*(c.On?40:22),y,88.4f,5.75f,.931f);
                if(slot!=c.Slot)continue;
                float length=c.Poles==2?42:16;
                Housing(lever.X,lever.Y,93,15,length,6,.095f,1.5f);
                Pad(lever.X-side*6.4f,lever.Y,96,1.1f,length-1,.5f,.43f);
                Print(c.Amps.ToString(),lever.X,lever.Y,96.6f,6.75f,.967f);
                if(trip)Plate(lever.X+side*7,lever.Y,96.4f,2.7f,length-2,.75f,new(1,.345f,.035f));
            }
        }

        void HouseDoor(BoardPart panel,float fraction)
        {
            foreach(float y in new[]{-210,0,210})
            {
                Pad(-143,y,103.4f,13,16,5,.375f);
                Pin(Body(-139,y+11,106),Y,.0048f,.022f,.549f,14);
                Pin(Body(-139,y+11.5f,106),Y,.0021f,.023f,.257f,10);
            }
            int first=scene.Vertices.Count;
            Housing(0,0,107.9f,278,574,4.4f,.551f,10);
            Housing(0,0,105.5f,277,571,2.1f,.647f,10);
            void Rib(float x,float y,float width,float height)
            {
                Housing(x,y,110.3f,width,height,1.6f,.337f,3);
                Housing(x,y,110.9f,width-2,height-2,1.4f,.637f,2);
                Housing(x,y,111.5f,width-4,height-4,1.4f,.547f,2);
            }
            Rib(-49,0,152,546);Rib(47,0,23,546);
            foreach(float x in new[]{80,113})foreach(int sign in new[]{-1,1})Rib(x,sign*165,23,216);
            Stud(89,36,110.6f,9,2,.297f,20);
            Stud(89,36,110.9f,8,1,.603f,20);
            Housing(101,0,110.3f,74,40,1.8f,.181f,3);
            Housing(101,0,111.1f,70,36,1.2f,.471f,3);
            Pad(88,0,111.6f,28,26,1,.14f);
            Pad(84,0,112.4f,17,23,1.5f,.714f);
            Pad(113,0,112,19,29,1,.23f);
            int mark=scene.Vertices.Count;
            Print("SIEMENS",113,0,112.8f,4.55f,.945f);
            Hinge(mark,Body(113,0,112.8f),Matrix4x4.CreateRotationZ(MathF.PI*.5f));

            // Print the entire circuit card as one group in its own reading
            // orientation, then turn it over and attach it to the door.
            if(fraction>0)
            {
                Pad(129,0,102.4f,15,38,5,.198f);
                Pad(129,0,99.4f,9,28,2,.456f);
                for(int k=-1;k<=1;k++)Pad(129,k*5,98.2f,8,1,1,.66f);
                int card=scene.Vertices.Count;
                Pad(0,0,102.95f,239,480,1.1f,.188f);
                Plate(0,0,103.75f,235,476,.64f,new(.968f,.948f,.872f));
                Plate(0,210,104.3f,221,34,.4f,new(.213f,.256f,.275f));
                Print("CIRCUIT DIRECTORY",0,210,104.7f,10.8f,.985f);
                for(int row=0;row<=15;row++)Pad(0,177-row*25.4f,104.4f,220,1.16f,.45f,.35f);
                foreach(float x in new[]{-110,-91,0,19,110})Pad(x,-13.5f,104.4f,1.16f,381,.45f,.344f);
                for(int n=1;n<=30;n++)
                {
                    float x=n%2==1?-110:0;
                    float y=177-((n-1)/2+.5f)*25.4f;
                    Print(n.ToString(),x+9.5f,y,104.8f,7.7f,.126f);
                    if(HousePanel.At(panel,n) is not { } c)continue;
                    string name=c.Slot==n?c.Name.ToUpperInvariant():$"2P - {c.Slot}";
                    if(name.Length>14)name=name[..13]+".";
                    Print(name,x+64.5f,y,104.8f,Math.Min(8.5f,96f/name.Length),.144f);
                }
                Print("PN3030B1100C    100 A    120-240 V",0,-221,104.8f,5.8f,.245f);
                Hinge(card,Body(0,0,102.4f),Matrix4x4.CreateRotationY(MathF.PI));
            }
            if(fraction>0)Hinge(first,Body(-139,0,106),Matrix4x4.CreateRotationY(HousePanel.DoorAngle*fraction));
        }
    }
}
