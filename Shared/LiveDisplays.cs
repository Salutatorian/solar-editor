namespace SolarEditor;

partial class Scene
{
    // Numeric LCD faces are a separate, cheap mesh. Orbiting preserves their
    // projection and the cases can stay in the renderer across energy ticks.
    public void BoardScreens(PowerBoard board,EnergyReading? m,Dictionary<int,int> pages)
    {
        if(m==null)return;
        var x=Vector3.UnitX;var y=Vector3.UnitY;var z=Vector3.UnitZ;
        foreach(var d in board.Parts)
        {
            var s=d.Spec;
            bool pack=s.Style=="eg4ll",box=s.Style=="metered-box";
            if(!pack && !box && !BoardSession.IsHybrid(d))continue;
            bool xp=d.Model=="inv-eg4-6000xp",large=d.Model=="inv-eg4-18kpv";
            var point=d.Center+(pack?LLScale(s)*new Vector3(0,-11,188):
                box?new Vector3(-.078f,.047f,.114f-s.DepthMm*.0005f):
                DeviceSize(s)*new Vector3(xp?0:-.012f,xp?.232f:large?.16f:.083f,.495f));
            float width=pack?.055f:box?.038f:s.WidthMm*.001f*(xp?.17f:.177f);
            float height=pack?.029f:box?.032f:s.HeightMm*.001f*(xp?.067f:large?.065f:.073f);
            bool lit=d.On && (pack || m.Powered.Contains(d.Id) || m.ChargingOnly.Contains(d.Id));
            Box(point,x,y,z,width,height,.00012f,!lit?new(.038f):box?new(.336f,.448f,.361f):new(.026f,.146f,.239f),11);
            if(!lit)continue;
            var label=new DeviceMesh(this,s,d.Center,d.Open,false,d.On);
            void Row(string value,float v,float size=.205f)
            {
                float h=Math.Min(size*height,width*1.07f/value.Length);
                label.Legend(value,point+z*.00028f+y*(v*height),h,box?.026f:.998f);
            }
            float watts=m.DeviceW.GetValueOrDefault(d.Id);
            int page=pages.GetValueOrDefault(d.Id);
            if(box){Row("AC",.26f);Row($"{watts:0} W",-.13f,.30f);continue;}
            int[] ids=pack?[d.Id]:m.ReportingByInverter.GetValueOrDefault(d.Id)??[];
            double wh=ids.Sum(id=>m.State.StoredWh.GetValueOrDefault(id));
            float capacity=ids.Sum(id=>EnergySimulation.CapacityWh(board.Part(id)));
            string soc=capacity==0?"NO BMS":$"{100*wh/capacity:0.0}%";
            float flow=ids.Sum(id=>m.DeviceW.GetValueOrDefault(id));
            if(page==1){
                Row("BAT "+ids.Length,.29f);
                Row(soc,0);
                Row(capacity>0?$"{wh/1000:0.00} KWH":"--",-.29f);
            }
            else if(page==2){
                Row(pack?"LOCAL":"DATA",.29f);
                Row(ids.Length==0?"NO BMS":flow>0?"CHARGING":flow<0?"DRAIN":"IDLE",0);
                Row($"{flow:0} W",-.29f);
            }
            else if(pack){
                Row(soc,.22f,.29f);
                Row($"{watts:+0;-0;0} W",-.2f,.24f);
            }
            else{
                Row($"PV {m.SolarByInverter.GetValueOrDefault(d.Id):0} W",.29f);
                float import=m.GridByInverter.GetValueOrDefault(d.Id);
                Row(m.ChargingOnly.Contains(d.Id)?"AC PAUSED":import>0?$"GRID {import:0} W":$"AC {watts:0} W",0);
                Row("BAT "+soc,-.29f);
            }
        }
    }
}
