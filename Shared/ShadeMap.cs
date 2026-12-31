namespace SolarEditor;

readonly record struct ShadeEnergy(double AvailableWh,double UnshadedWh)
{
    public double LossWh=>Math.Max(0,UnshadedWh-AvailableWh);
    public double? LossPercent=>UnshadedWh>0 ? 100*LossWh/UnshadedWh : null;
    public static ShadeEnergy operator +(ShadeEnergy a,ShadeEnergy b)=>
        new(a.AvailableWh+b.AvailableWh,a.UnshadedWh+b.UnshadedWh);
}

sealed class ShadeSeries
{
    readonly ShadeEnergy[] hours=new ShadeEnergy[24];
    public ShadeEnergy Day {get;private set;}
    public ShadeEnergy this[int hour]=>hour<0 ? Day : hours[hour];
    public double PeakWatts {get;private set;}
    public int? PeakSample {get;private set;}

    public void Add(int sample,double availableW,double unshadedW,bool fixedSun)
    {
        if(fixedSun)
        {
            // A fixed sky has no preferred hour or peak time.
            Array.Fill(hours,new ShadeEnergy(availableW,unshadedW));
            Day=new(availableW*24,unshadedW*24);
            return;
        }
        double lossW=unshadedW-availableW;
        if(lossW>PeakWatts){PeakWatts=lossW;PeakSample=sample;}
        var energy=new ShadeEnergy(availableW/ShadeMap.PerHour,unshadedW/ShadeMap.PerHour);
        hours[sample/ShadeMap.PerHour]+=energy;
        Day+=energy;
    }
}

sealed record ShadePanel(Unit Unit,Face Plane)
{
    public readonly ShadeSeries Dc=new();
    public int Id=>Unit.Id;
    public float Tilt=>MathF.Acos(Math.Clamp(Plane.N.Y,-1,1))/Rad;
    public float Bearing=>(MathF.Atan2(Plane.N.X,-Plane.N.Z)/Rad+360)%360;
}

sealed class ShadeMap
{
    public const int PerHour=12;
    public readonly string Name;
    public readonly Sky Start,End;
    public readonly Face[] Roofs;
    public readonly ShadePanel[] Panels;
    public readonly ShadeSeries Total=new();
    readonly bool[] daylight=new bool[24];
    public bool Fixed=>Start.Mode!=Mode.Location;
    public bool Bypassed=>Start.Mode==Mode.Unlimited;
    public bool HasBeam {get;private set;}
    public bool IsNight(int hour)=>Start.Mode is Mode.Location or Mode.Weather &&
        (hour<0 ? !daylight.Contains(true) : !daylight[hour]);
    public Sky Hour(int hour)=>EnergySimulation.SkyAt(Start,hour*3600);
    public Sky SampleTime(int sample)=>EnergySimulation.SkyAt(Start,(sample+.5)*3600/PerHour);

    // Take copies of the editable collections on the UI thread. No project
    // serialization, validation, wiring changes or live equipment ticks.
    public static Project Snapshot(Project site)=>new(){
        Name=site.Name,Sun=site.Sun,
        Roofs=site.Roofs.Select(r=>r.Outline==null?r:r with {Outline=[..r.Outline]}).ToList(),
        Units=[..site.Units]
    };

    // Some time zones skip local midnight or repeat it. Start at the first
    // valid occurrence. Subsequent samples always advance in elapsed seconds.
    public static Sky ClearDay(Sky sky)
    {
        var date=(sky.Mode==Mode.Weather ? sky.WeatherTime??sky.Time : sky.Time).Date;
        date=DateTime.SpecifyKind(date,DateTimeKind.Unspecified);
        if(!string.IsNullOrEmpty(sky.Zone) && TimeZoneInfo.TryFindSystemTimeZoneById(sky.Zone,out var zone))
        {
            while(zone.IsInvalidTime(date))date=date.AddMinutes(1);
            if(zone.IsAmbiguousTime(date))return sky.AtLocal(date,(float)zone.GetAmbiguousTimeOffsets(date).Max().TotalHours);
        }
        return sky.AtLocal(date);
    }

    public static ShadeMap Calculate(Project site,Sky? start=null,CancellationToken cancellation=default,IProgress<int>? progress=null)
    {
        cancellation.ThrowIfCancellationRequested();
        start??=site.Sun.Mode==Mode.Location?ClearDay(site.Sun):site.Sun;
        if(start.Mode==Mode.Weather && start.WeatherTime==null)
            throw new InvalidOperationException("The project has no weather snapshot. Choose clear sky or refresh the weather in Sun.");
        if(start.Mode==Mode.Location && start.Local==default)start=start with {Local=start.Time};
        var geometry=Solar.Prepare(site,cancellation);
        var map=new ShadeMap(site.Name,start,geometry);
        int count=map.Fixed?1:24*PerHour;
        double total=0,unshaded=0;
        int sample=0;
        void Read(int index,float available,float clear)
        {
            total+=available;
            unshaded+=clear;
            map.Panels[index].Dc.Add(sample,available,clear,map.Fixed);
        }
        Action<int,float,float> read=Read;
        for(;sample<count;sample++)
        {
            total=unshaded=0;
            var light=map.SampleTime(sample).At();
            if(map.Fixed)Array.Fill(map.daylight,light.Sun.Y>0);
            else map.daylight[sample/PerHour]|=light.Sun.Y>0;
            map.HasBeam|=light.Sun.Y>0 && light.Dni>0;
            geometry.Compare(light,read,cancellation);
            map.Total.Add(sample,total,unshaded,map.Fixed);
            if((sample+1)%PerHour==0 || sample==count-1)progress?.Report((sample+1)*100/count);
        }
        return map;
    }

    ShadeMap(string name,Sky start,Solar.SceneSample geometry)
    {
        Name=name;Start=start;End=Hour(24);
        Roofs=geometry.Roofs;
        Panels=geometry.Panels.Select(p=>new ShadePanel(p.Unit,p.Plane)).ToArray();
    }

    public static Project Example(bool lower=false)
    {
        // A taller eastern roof shades the low wing before solar noon.
        var wing=Roof.FromOutline(1,[new(0,0),new(9,0),new(9,6),new(3,6),new(3,4),new(0,4)],
            0,3,Finish.Concrete,.15f);
        var east=Roof.Create(2,RoofStyle.Flat,6) with {Width=2.5f,Depth=4.8f,Z=-.6f,Height=lower?3:8.5f};
        var site=new Project{Name="East wing",Roofs=[wing,east],
            Sun=new(Mode.Location,Place:"Nairobi, Kenya",Local:new DateTime(2026,3,21),Zone:"Africa/Nairobi")};
        var rack=MountFit.FirstMatch(wing)!;
        for(int row=0;row<3;row++)
        for(int col=row==2?2:0;col<6;col++)
            site.Units.Add(new(site.Units.Count+1,1,0,(col-2.5f)*1.35f,(row-1)*1.94f,Module.Default,rack));
        return site;
    }
}
