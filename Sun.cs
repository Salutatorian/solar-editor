using System.Net.Http;
using System.Text.Json;
namespace SolarEditor;

enum Mode { Custom, Location, Weather, Unlimited }
record Sky(Mode Mode=Mode.Custom, float Azimuth=218, float Elevation=48, float Direct=850, float Diffuse=105,
    float Ambient=24, string Place="Nairobi, Kenya", float Latitude=-1.286f, float Longitude=36.817f,
    float Offset=3, DateTime Local=default, DateTime? WeatherTime=null, float LiveDirect=0, float LiveDiffuse=0,
    float LiveTemperature=0, float LiveGlobal=0, string Zone="", float? WeatherOffset=null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime Time => Local==default
        ? DateTime.SpecifyKind(DateTime.UtcNow.AddHours(Offset).Date.AddHours(12), DateTimeKind.Unspecified)
        : Local;

    public static bool TryClock(string text, out TimeOnly time) =>
        TimeOnly.TryParseExact(text.Trim(), ["HHmm", "HH:mm", "H:mm"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out time);

    public Sky AtLocal(DateTime local, float? preferredOffset = null)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        float offset = Offset;
        if (!string.IsNullOrEmpty(Zone) && TimeZoneInfo.TryFindSystemTimeZoneById(Zone, out var zone))
        {
            if (zone.IsInvalidTime(local))
                throw new InvalidOperationException($"{local:HH:mm} is skipped by a clock change here. Choose another time.");
            offset = (float)zone.GetUtcOffset(local).TotalHours;
            // In a repeated hour retain the selected occurrence, including when using Now.
            if (zone.IsAmbiguousTime(local))
                foreach (var choice in zone.GetAmbiguousTimeOffsets(local))
                    if (choice.TotalHours == (preferredOffset ?? Offset)) offset = (float)choice.TotalHours;
        }
        return this with { Mode=Mode.Location, Local=local, Offset=offset,
            WeatherOffset=WeatherTime.HasValue ? WeatherOffset ?? Offset : null };
    }

    public Sky AtUtc(DateTime utc)
    {
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        float offset = !string.IsNullOrEmpty(Zone) && TimeZoneInfo.TryFindSystemTimeZoneById(Zone, out var zone)
            ? (float)zone.GetUtcOffset(utc).TotalHours : Offset;
        var wall = utc.AddHours(offset);
        return AtLocal(wall.Date.AddHours(wall.Hour).AddMinutes(wall.Minute), offset);
    }
    public Light At()
    {
        if(Mode==Mode.Unlimited) return new((Bearing(Azimuth)*.46f+Up).Normalized(),1000,0,25,1000,true);
        if(Mode==Mode.Custom)
        {
            var sun=Bearing(Azimuth)*MathF.Cos(Elevation*Rad)+Up*MathF.Sin(Elevation*Rad);
            return new(sun,Direct,Diffuse,Ambient,Diffuse+Direct*sun.Y);
        }
        bool weather=Mode==Mode.Weather && WeatherTime!=null;
        var local=weather?WeatherTime!.Value:Time;
        var direction=SolarDirection(local,Latitude,Longitude,weather ? WeatherOffset ?? Offset : Offset);
        if(direction.Y<=0) return new(direction,0,0,weather?LiveTemperature:Ambient,0);
        if(weather) return new(direction,LiveDirect,LiveDiffuse,LiveTemperature,LiveGlobal);
        var zenith=MathF.Acos(direction.Y)/Rad;
        var airMass=1/(direction.Y+.50572f*MathF.Pow(96.07995f-zenith,-1.6364f));
        var beam=1361*MathF.Pow(.7f,MathF.Pow(airMass,.678f));
        var diffuse=.1f*beam*direction.Y;
        return new(direction,beam,diffuse,Ambient,beam*direction.Y+diffuse);
    }

    // NOAA fractional-year approximation. Longitude is positive east of Greenwich.
    public static Vector3 SolarDirection(DateTime local, double latitude, double longitude, double offset)
    {
        double hour=local.TimeOfDay.TotalHours;
        double g=2*Math.PI/(DateTime.IsLeapYear(local.Year)?366:365)*(local.DayOfYear-1+(hour-12)/24);
        double eq=229.18*(.000075+.001868*Math.Cos(g)-.032077*Math.Sin(g)-.014615*Math.Cos(2*g)-.040849*Math.Sin(2*g));
        double d=.006918-.399912*Math.Cos(g)+.070257*Math.Sin(g)-.006758*Math.Cos(2*g)+
            .000907*Math.Sin(2*g)-.002697*Math.Cos(3*g)+.00148*Math.Sin(3*g);
        double h=(hour*15+eq/4+longitude-15*offset-180)*Math.PI/180;
        double l=latitude*Math.PI/180;
        return new((float)(-Math.Cos(d)*Math.Sin(h)),(float)(Math.Sin(l)*Math.Sin(d)+Math.Cos(l)*Math.Cos(d)*Math.Cos(h)),
            (float)(Math.Sin(l)*Math.Cos(d)*Math.Cos(h)-Math.Cos(l)*Math.Sin(d)));
    }
}

record Light(Vector3 Sun,float Dni,float Dhi,float Temp,float Ghi,bool Ideal=false)
{
    public float Altitude=>MathF.Asin(Math.Clamp(Sun.Y,-1,1))/Rad;
    public float BearingDegrees=>(MathF.Atan2(Sun.X,-Sun.Z)/Rad+360)%360;
}
record Power(float Watts,float Irradiance,float Exposure);
record Place(string Name,float Lat,float Lon,string Zone)
{
    public override string ToString()=>Name;
    public float Offset(DateTime local)
    {
        try {return (float)TimeZoneInfo.FindSystemTimeZoneById(Zone).GetUtcOffset(DateTime.SpecifyKind(local,DateTimeKind.Unspecified)).TotalHours;}
        catch(TimeZoneNotFoundException){return MathF.Round(Lon/15);}
    }
}

static class Solar
{
    static readonly HttpClient Client=new(){Timeout=TimeSpan.FromSeconds(15)};
    public static Vector3 Normalized(this Vector3 v)=>Vector3.Normalize(v);
    public static async Task<List<Place>> Find(string query)
    {
        using var doc=JsonDocument.Parse(await Client.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=8&language=en&name="+Uri.EscapeDataString(query)));
        List<Place> places=[];
        if(doc.RootElement.TryGetProperty("results",out var results))
        foreach(var item in results.EnumerateArray())
        {
            string Field(string key)=>item.TryGetProperty(key,out var v)?v.GetString()??"":"";
            string name=string.Join(", ",new[]{Field("name"),Field("admin1"),Field("country")}.Where(s=>s.Length>0).Distinct());
            places.Add(new(name,item.GetProperty("latitude").GetSingle(),item.GetProperty("longitude").GetSingle(),Field("timezone")));
        }
        return places;
    }
    public static async Task<Sky> Weather(Sky sky)
    {
        string url=FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={sky.Latitude}&longitude={sky.Longitude}&current=direct_normal_irradiance_instant,diffuse_radiation_instant,shortwave_radiation_instant,temperature_2m&timezone=auto");
        using var doc=JsonDocument.Parse(await Client.GetStringAsync(url));
        var root=doc.RootElement;
        var now=root.GetProperty("current");
        float Read(string key)=>now.GetProperty(key).GetSingle();
        return sky with {Mode=Mode.Weather, WeatherOffset=root.GetProperty("utc_offset_seconds").GetSingle()/3600,
            LiveDirect=Read("direct_normal_irradiance_instant"), LiveDiffuse=Read("diffuse_radiation_instant"),
            LiveGlobal=Read("shortwave_radiation_instant"),LiveTemperature=Read("temperature_2m"),
            WeatherTime=now.GetProperty("time").GetDateTime()};
    }

    public static Dictionary<int,Power> Estimate(Project p)
    {
        var light=p.Sun.At();
        var roofs=p.Roofs.SelectMany(r=>r.Faces()).ToList();
        var cells=p.Units.Where(u=>!u.Empty).ToDictionary(u=>u,u=>u.Front(p.Surface(u)));
        var obstacles=roofs.Where(f=>f.Roof.Style!=RoofStyle.Carport).Concat(cells.Values).ToList();
        Dictionary<int,Power> result=[];
        foreach(var (u,plane) in cells)
        {
            float cos=Math.Max(0,Vector3.Dot(plane.N,light.Sun));
            float exposure=0;
            if(!light.Ideal && cos>0 && light.Sun.Y>0 && light.Dni>0)
            {
                int visible=0;
                for(int i=0;i<3;i++)
                for(int j=0;j<4;j++)
                {
                    var origin=plane.Point((i-1)*plane.W/3,(j-1.5f)*plane.H/4,.005f);
                    bool blocked=false;
                    foreach(var other in obstacles)
                    {
                        if(ReferenceEquals(other,plane)) continue;
                        if(Vector3.Dot(other.Center-origin,light.Sun)<-(other.W+other.H)*.5f) continue;
                        if(float.IsFinite(other.Hit(origin,light.Sun))) {blocked=true;break;}
                    }
                    if(!blocked)visible++;
                }
                exposure=visible/12f;
            }
            float tilt=Math.Clamp(plane.N.Y,-1,1);
            float poa=light.Dni*cos*exposure+light.Dhi*(1+tilt)*.5f+.2f*light.Ghi*(1-tilt)*.5f;
            float cellTemp=light.Temp+(u.Module.Noct-20)*poa/800;
            float dc=u.Module.Watts*poa/1000*Math.Max(0,1+u.Module.Gamma*.01f*(cellTemp-25));
            result[u.Id]=light.Ideal?new(u.Module.Watts,1000,1):new(dc,poa,exposure);
        }
        return result;
    }
}
