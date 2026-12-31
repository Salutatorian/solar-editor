using SolarEditor;
using System.Numerics;

static class ShadeMapTests
{
    static void Check(bool value,string why)
    {
        if(!value)throw new Exception("Shade map · "+why);
    }
    static void Near(double a,double b,string why,double tolerance=1e-5)=>
        Check(Math.Abs(a-b)<tolerance,$"{why} ({a}, expected {b})");
    public static void Run()
    {
        var demo=ShadeMap.Example();
        Check(demo.Validate()==null,"example fits the roof");
        var source=demo.Snapshot();
        var study=ShadeMap.Calculate(ShadeMap.Snapshot(demo));
        Check(source==demo.Snapshot(),"read-only study");
        Check(study.Panels.Length==16 && study.Total.Day.LossPercent is >0 and <100,"mixed shade");
        var east=study.Panels.Single(p=>p.Id==6);
        var west=study.Panels.Single(p=>p.Id==1);
        Check(east.Dc.Day.LossWh>west.Dc.Day.LossWh && east.Dc.Day.LossWh>300,"eastern wing shades the nearest panels more");
        Near(east.Dc.Day.UnshadedWh,west.Dc.Day.UnshadedWh,"same unobstructed panel, tilt and temperature model");
        Check(study.Total.PeakSample is int peak && study.SampleTime(peak).Time.Hour is >=7 and <12,"morning peak");
        Check(study.IsNight(0) && !study.IsNight(12) && study.Total[0].LossPercent==null && study.Total[0].AvailableWh==0,"night has no reference");
        Near(study.Total.Day.AvailableWh,Enumerable.Range(0,24).Sum(h=>study.Total[h].AvailableWh),"hourly sum");
        Near(study.Total.Day.LossWh,study.Panels.Sum(p=>p.Dc.Day.LossWh),"sum over panels");
        Near(study.Total.Day.LossPercent!.Value,100*study.Total.Day.LossWh/study.Total.Day.UnshadedWh,"energy-weighted loss");
        var low=ShadeMap.Calculate(ShadeMap.Example(lower:true));
        Check(low.Start==study.Start && low.Panels.Length==study.Panels.Length,"demo changes only the obstruction");
        Near(low.Total.Day.UnshadedWh,study.Total.Day.UnshadedWh,"lowering the roof retains the reference");
        Near(low.Total.Day.LossWh,0,"lower roof no longer shades the wing");
        Near(study.Total.Day.LossWh,3044,"documented example result",1);
        Check(study.Total.PeakSample/12==10,"peak hour in the example");

        var relocated=ShadeMap.Example();
        var vacant=relocated.Units[6];
        relocated.Units.Remove(vacant);
        var initial=ShadeMap.Calculate(relocated).Panels.Single(p=>p.Id==6);
        relocated.Units[5]=relocated.Units[5] with {X=vacant.X,Y=vacant.Y};
        Check(relocated.Validate()==null,"valid moved panel");
        var revised=ShadeMap.Calculate(relocated).Panels.Single(p=>p.Id==6);
        Check(revised.Dc.Day.LossWh<initial.Dc.Day.LossWh,"refresh after moving an individual panel");
        Near(revised.Dc.Day.UnshadedWh,initial.Dc.Day.UnshadedWh,"solar reference unchanged after moving");

        // A saved comparison must survive subsequent changes to the project.
        var snapshot=ShadeMap.Snapshot(demo);
        demo.Roofs[0].Outline!.Clear();
        demo.Units.Clear();
        Near(ShadeMap.Calculate(snapshot).Total.Day.LossWh,study.Total.Day.LossWh,"snapshot owns all mutable geometry");
        snapshot.Roofs.RemoveAt(1);
        var moved=ShadeMap.Calculate(snapshot);
        Check(moved.Total.Day.LossWh<study.Total.Day.LossWh,"new layout recalculates the shade");
        Near(moved.Total.Day.UnshadedWh,study.Total.Day.UnshadedWh,"same weather and panel reference");
        Check(ShadeMap.Calculate(new Project()).Panels.Length==0,"empty project");
        try
        {
            ShadeMap.Calculate(snapshot,cancellation:new CancellationToken(true));
            throw new Exception("Shade map ignored cancellation.");
        }
        catch(OperationCanceledException){}
        LightingModes();
        ElapsedDay();
        CheckIntersections();
    }

    static void LightingModes()
    {
        var project=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)],
            Units=[new(7,1,0,0,0,Module.Default,new Rack(Tilt:25)),new(9,1,0,3,0,Module.Default,new(),Empty:true)],
            Sun=new(Mode.Custom,Azimuth:180,Elevation:80)};
        var open=Solar.Estimate(project)[7];
        project.Roofs.Add(Roof.Create(2,RoofStyle.Flat) with {Height=6});
        var shaded=Solar.Estimate(project)[7];
        var study=ShadeMap.Calculate(project);
        Check(study.Panels.Single().Id==7 && study.Fixed && study.Total.PeakSample==null,"exclude empty racks and fixed-sky peaks");
        Check(shaded.Exposure==0 && shaded.Watts>0,"fully blocked beam retains diffuse and reflected components");
        Near(study.Total.Day.AvailableWh,24d*shaded.Watts,"fixed sun matches instantaneous panel DC");
        Near(study.Total.Day.UnshadedWh,24d*open.Watts,"recompute cell temperature at unobstructed irradiance");
        project.Sun=project.Sun with {Direct=0};
        var diffuse=ShadeMap.Calculate(project);
        Check(!diffuse.HasBeam && !diffuse.IsNight(-1) && diffuse.Total.Day.AvailableWh>0 && diffuse.Total.Day.LossPercent==0,"diffuse-only light");
        project.Sun=project.Sun with {Diffuse=0};
        Check(ShadeMap.Calculate(project).Total.Day.LossPercent==null,"no light");
        project.Sun=new(Mode.Unlimited);
        var ideal=ShadeMap.Calculate(project);
        Check(ideal.Bypassed && ideal.Total.Day.AvailableWh==24*Module.Default.Watts && ideal.Total.Day.LossWh==0,"ideal mode bypasses shade");
        project.Sun=new(Mode.Weather,WeatherTime:new DateTime(2026,3,21,12,0,0),LiveDirect:710,LiveDiffuse:80,
            LiveGlobal:770,LiveTemperature:30);
        var weather=ShadeMap.Calculate(project);
        Check(weather.Fixed && weather.Total.Day.LossWh>0 && weather.Total.PeakSample==null,"weather is one snapshot");
        Near(weather.Total.Day.AvailableWh,24d*Solar.Estimate(project)[7].Watts,"weather stays fixed");
        project.Sun=project.Sun with {WeatherTime=project.Sun.WeatherTime!.Value.Date};
        Check(ShadeMap.Calculate(project).Total.Day.LossPercent==null,"weather at night");
        project.Sun=project.Sun with {WeatherTime=null};
        try
        {
            ShadeMap.Calculate(project);
            throw new Exception("Shade map silently substituted weather.");
        }
        catch(InvalidOperationException){}
        project.Sun=new(Mode.Location,Local:new DateTime(2026,12,21),Latitude:89);
        var polar=ShadeMap.Calculate(project);
        Check(polar.IsNight(-1) && polar.Total.Day.LossPercent==null,"polar night");
    }

    static void ElapsedDay()
    {
        var project=ShadeMap.Example();
        var clock=project.Sun.AtLocal(new DateTime(2026,3,21,15,36,21));
        var study=ShadeMap.Calculate(project,clock);
        Check(study.Start==clock && study.End.Time==clock.Time.AddHours(24),"explicit start follows Day Test");
        Check(study.SampleTime(0).Time==clock.Time.AddSeconds(150),"sample at interval midpoint");
        Check(ShadeMap.ClearDay(clock).Time==clock.Time.Date,"Stats uses local day start");
        if(!TimeZoneInfo.TryFindSystemTimeZoneById("America/New_York",out _))return;
        var zone=new Sky(Mode.Location,Zone:"America/New_York",Latitude:40,Longitude:-74,Offset:-5);
        project.Sun=zone.AtLocal(new DateTime(2026,3,8,12,0,0));
        var spring=ShadeMap.Calculate(project);
        Check(spring.Start.Offset==-5 && spring.Hour(2).Time.Hour==3 && spring.End.Time.Hour==1 && spring.End.Offset==-4,"spring gap");
        project.Sun=zone.AtLocal(new DateTime(2026,11,1,12,0,0));
        var fall=ShadeMap.Calculate(project);
        Check(fall.Hour(1).Time==fall.Hour(2).Time && fall.Hour(1).Offset!=fall.Hour(2).Offset && fall.End.Time.Hour==23,"autumn fold");
    }

    // Guard the spatial index against accidentally rejecting real intersections.
    // This test walks every surface, including the irregular roof and edge-on rays.
    static void CheckIntersections()
    {
        var project=ShadeMap.Example();
        project.Roofs.Add(Roof.Create(3,RoofStyle.Ground));
        project.Roofs.Add(Roof.Create(4,RoofStyle.Carport));
        project.Units.Add(new(20,3,0,-2.65f,2,Module.Default,new(),Landscape:true));
        var prepared=Solar.Prepare(project);
        var notch=ShadePlan.Outline(prepared.Roofs.First());
        Check(notch.Length==6 && notch.Any(v=>Vector2.Distance(v,new Vector2(-1.5f,1))<.0001f),"L-shaped roof cutout in plan");
        var front=prepared.Panels[0].Plane;
        var corners=ShadePlan.Outline(front);
        Near(Vector2.Distance(corners[0],corners[1]),front.W,"panel width in plan");
        Near(Vector2.Distance(corners[0],corners[3]),front.H*front.N.Y,"tilt foreshortening in plan");
        var rotated=ShadePlan.Outline((project.Roofs[1] with {Heading=90}).Faces().Single());
        Near(Math.Abs(rotated[0].Y-rotated[1].Y),project.Roofs[1].Width,"rotation preserved in plan");
        var obstacles=prepared.Roofs.Where(f=>f.Roof.Style!=RoofStyle.Carport).Concat(prepared.Panels.Select(p=>p.Plane)).ToList();
        foreach(float altitude in new[]{.01f,10,37,75,90})
        foreach(float bearing in new[]{0f,47,90,135,180,221,270,319})
        {
            var sky=new Sky(Mode.Custom,Azimuth:bearing,Elevation:altitude);
            var values=prepared.Estimate(sky);
            var sun=sky.At().Sun;
            foreach(var (unit,plane) in prepared.Panels)
            {
                int rays=0;
                if(Vector3.Dot(sun,plane.N)>0)
                for(int i=0;i<3;i++)
                for(int j=0;j<4;j++)
                {
                    var origin=plane.Point((i-1)*plane.W/3,(j-1.5f)*plane.H/4,.005f);
                    if(!obstacles.Any(o=>!ReferenceEquals(o,plane) && float.IsFinite(o.Hit(origin,sun))))rays++;
                }
                Near(values[unit.Id].Exposure,rays/12f,"indexed rays match direct hits");
            }
        }
    }
}
