using System.Net.Http;
using System.Text.Json;
namespace SolarEditor;

enum Mode { Custom, Location, Weather, Unlimited }
record Sky(Mode Mode=Mode.Custom, float Azimuth=218, float Elevation=48, float Direct=850, float Diffuse=105,
    float Ambient=24, string Place="Nairobi, Kenya", float Latitude=-1.286f, float Longitude=36.817f,
    float Offset=3, DateTime Local=default, DateTime? WeatherTime=null, float LiveDirect=0, float LiveDiffuse=0,
    float LiveTemperature=0, float LiveGlobal=0, string Zone="", float? WeatherOffset=null)
{
    // An unfetched weather observation has no irradiance to freeze. Both
    // the live clock and comparisons follow local clear sky in that case.
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Moving=>Mode==Mode.Location || Mode==Mode.Weather && WeatherTime==null;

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
    // Both the Sun tool and the day study preserve the instant if the
    // weather service and the selected location use different offsets.
    public Sky LocationDay()=>Mode==Mode.Weather && WeatherTime is DateTime stamp?
        AtUtc(stamp.AddHours(-(WeatherOffset??Offset))):AtLocal(Time);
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

    public static Dictionary<int,Power> Estimate(Project p)=>Prepare(p).Estimate(p.Sun);
    public static SceneSample Prepare(Project p,CancellationToken cancellation=default)=>new(p,cancellation);

    // Capture the geometry once. The live meter and daily studies use the same
    // DC calculation and the same twelve front-face rays at every time step.
    public sealed class SceneSample
    {
        public readonly Face[] Roofs;
        public readonly (Unit Unit,Face Plane)[] Panels;
        readonly Shadows? shadows;

        internal SceneSample(Project p,CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            Roofs=p.Roofs.SelectMany(r=>r.Faces()).ToArray();
            var surfaces=Roofs.ToDictionary(f=>(f.Roof.Id,f.Index));
            Panels=p.Units.Where(u=>!u.Empty).Select(u=>(u,u.Front(surfaces[(u.RoofId,u.Side)]))).ToArray();
            if(Panels.Length==0)return;
            var obstacles=Roofs.Where(f=>f.Roof.Style!=RoofStyle.Carport).Concat(Panels.Select(p=>p.Plane)).ToArray();
            shadows=new(obstacles,0,obstacles.Length,cancellation);
        }

        public Dictionary<int,Power> Estimate(Sky sky,CancellationToken cancellation=default)
        {
            Dictionary<int,Power> result=new(Panels.Length);
            Sample(sky.At(),result,null,cancellation);
            return result;
        }

        // report(panel index, shaded watts, unobstructed watts). Avoid allocating
        // a dictionary and two Power records per panel on every map sample.
        public void Compare(Light light,Action<int,float,float> report,CancellationToken cancellation=default)=>
            Sample(light,null,report,cancellation);

        void Sample(Light light,Dictionary<int,Power>? result,Action<int,float,float>? report,CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            for(int index=0;index<Panels.Length;index++)
            {
                cancellation.ThrowIfCancellationRequested();
                var (u,plane)=Panels[index];
                var m=u.Module;
                if(light.Ideal)
                {
                    if(result!=null)result[u.Id]=new(m.Watts,1000,1);
                    report?.Invoke(index,m.Watts,m.Watts);
                    continue;
                }
                float cos=Math.Max(0,Vector3.Dot(plane.N,light.Sun));
                bool direct=cos>0 && light.Sun.Y>0 && light.Dni>0;
                float exposure=0;
                if(direct)
                {
                    int visible=0;
                    for(int i=0;i<3;i++)
                    for(int j=0;j<4;j++)
                    {
                        var origin=plane.Point((i-1)*plane.W/3,(j-1.5f)*plane.H/4,.005f);
                        if(!shadows!.Blocked(plane,origin,light.Sun))visible++;
                    }
                    exposure=visible/12f;
                }
                float tilt=Math.Clamp(plane.N.Y,-1,1);
                float Irradiance(float visible)=>light.Dni*cos*visible+light.Dhi*(1+tilt)*.5f+.2f*light.Ghi*(1-tilt)*.5f;
                float Dc(float poa)
                {
                    float cellTemp=light.Temp+(m.Noct-20)*poa/800;
                    return m.Watts*poa/1000*Math.Max(0,1+m.Gamma*.01f*(cellTemp-25));
                }
                float poa=Irradiance(exposure),watts=Dc(poa);
                if(result!=null)result[u.Id]=new(watts,poa,exposure);
                report?.Invoke(index,watts,direct && exposure<1 ? Dc(Irradiance(1)) : watts);
            }
        }
    }

    // A small bounding-volume tree rejects groups of distant panels, leaving
    // Face.Hit to decide the actual intersection (including concave cutouts).
    sealed class Shadows
    {
        readonly Vector3 min,max;
        readonly Shadows? left,right;
        readonly Face[] faces;
        readonly int start,end;
        public Shadows(Face[] faces,int start,int end,CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            this.faces=faces;this.start=start;this.end=end;
            min=new(float.PositiveInfinity);max=new(float.NegativeInfinity);
            for(int i=start;i<end;i++)
            {
                var f=faces[i];
                // Allow for Face.Contains edge tolerance, steep tapers and
                // floating-point roundoff when the site is far from the origin.
                var pad=new Vector3(.001f+.0001f*f.W/f.H)+Vector3.Abs(f.Center)*.000002f;
                var half=(Vector3.Abs(f.U)*f.W+Vector3.Abs(f.V)*f.H)*.5f+pad;
                min=Vector3.Min(min,f.Center-half);
                max=Vector3.Max(max,f.Center+half);
            }
            if(end-start<=6)return;
            var span=max-min;
            int axis=span.X>=span.Y && span.X>=span.Z?0:span.Y>=span.Z?1:2;
            Array.Sort(faces,start,end-start,Comparer<Face>.Create((a,b)=>a.Center[axis].CompareTo(b.Center[axis])));
            int middle=(start+end)/2;
            left=new(faces,start,middle,cancellation);
            right=new(faces,middle,end,cancellation);
        }

        static bool Slab(float lo,float hi,float origin,float ray,ref float near,ref float far)
        {
            if(ray==0)return lo<=origin && origin<=hi;
            float a=(lo-origin)/ray,b=(hi-origin)/ray;
            near=Math.Max(near,Math.Min(a,b));
            far=Math.Min(far,Math.Max(a,b));
            return near<=far;
        }
        public bool Blocked(Face plane,Vector3 origin,Vector3 ray)
        {
            float near=0,far=float.PositiveInfinity;
            if(!Slab(min.Y,max.Y,origin.Y,ray.Y,ref near,ref far) ||
               !Slab(min.X,max.X,origin.X,ray.X,ref near,ref far) ||
               !Slab(min.Z,max.Z,origin.Z,ray.Z,ref near,ref far))return false;
            if(left!=null)return left.Blocked(plane,origin,ray) || right!.Blocked(plane,origin,ray);
            for(int i=start;i<end;i++)
            {
                var other=faces[i];
                if(ReferenceEquals(other,plane))continue;
                if(Vector3.Dot(other.Center-origin,ray)<-(other.W+other.H)*.5f)continue;
                if(float.IsFinite(other.Hit(origin,ray)))return true;
            }
            return false;
        }
    }
}
