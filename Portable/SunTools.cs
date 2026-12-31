using Avalonia.Controls;
using System.Globalization;

namespace SolarEditor;

internal sealed partial class PortableWindow
{
    void InspectorSun()
    {
        var sky=project.Sun;
        var light=sky.At();
        var revision=inspectorRevision;
        ITitle(sky.Mode switch {
            Mode.Weather=>"Current weather snapshot",Mode.Unlimited=>"Unlimited sunlight",
            Mode.Location=>"Clear sky",_=>"Custom sunlight"});
        if(sky.Mode is Mode.Location or Mode.Weather)
            INote($"{sky.Place}\n{(sky.Mode==Mode.Weather?sky.WeatherTime:sky.Time):yyyy-MM-dd HH:mm} local time");
        if(light.Ideal)INote("All panels produce their rated power regardless of time, tilt or shade.");
        else INote($"Azimuth {light.BearingDegrees:0.#}°   ·   Altitude {light.Altitude:0.#}°\nHorizontal {light.Ghi:0} W/m²   ·   {light.Temp:0.#} °C");
        IAdd(IButton("Use unlimited sunlight",()=>Edit(()=>project.Sun=sky with {Mode=Mode.Unlimited})));
        var ambient=IField("Ambient (°C)",sky.Ambient);

        ITitle("Place and time");
        var query=new TextBox{Watermark="City or town",Text=sky.Place.Split(',')[0]};
        IAdd(query);
        List<Place> places=[];
        var list=IList([], -1);list.IsVisible=false;
        var placeName=IText(sky.Place);
        var find=IButton("Search places");
        IAdd(find);IAdd(list);IAdd(placeName);
        var lat=IField("Latitude (°)",sky.Latitude);
        var lon=IField("Longitude (°)",sky.Longitude);
        var utc=IField("UTC offset (h)",sky.Offset);
        var date=IField("Date (YYYY-MM-DD)",sky.Time.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
        var time=IField("Time (HH:mm)",sky.Time.ToString("HH:mm",CultureInfo.InvariantCulture));
        var chosen=new Place(sky.Place,sky.Latitude,sky.Longitude,sky.Zone);
        float chosenOffset=sky.Offset;
        list.SelectionChanged+=(_,_)=>{
            if(list.SelectedIndex<0 || list.SelectedIndex>=places.Count)return;
            chosen=places[list.SelectedIndex];placeName.Text=chosen.Name;
            lat.Text=INum(chosen.Lat);lon.Text=INum(chosen.Lon);
            chosenOffset=chosen.Offset(sky.Time);utc.Text=INum(chosenOffset);
        };
        find.Click+=async (_,_)=>{
            var term=query.Text?.Trim();
            if(string.IsNullOrEmpty(term)){Notice("Enter a city or town.");return;}
            find.IsEnabled=false;find.Content="Searching…";
            try
            {
                var found=await Solar.Find(term);
                if(revision!=inspectorRevision)return;
                list.SelectedIndex=-1;places=found;
                list.ItemsSource=places.Select(p=>p.Name).ToArray();
                list.IsVisible=places.Count>0;
                if(places.Count>0)list.SelectedIndex=0;
                else Notice("No match found. Try another name or use coordinates.");
            }
            catch(Exception e){if(revision==inspectorRevision)Notice("Place lookup failed. "+e.Message);}
            finally{find.IsEnabled=true;find.Content="Search places";}
        };
        Sky Location()
        {
            float latitude=IRead(lat,-90,90),longitude=IRead(lon,-180,180),offset=IRead(utc,-14,14);
            bool match=latitude==chosen.Lat && longitude==chosen.Lon;
            return sky with {Latitude=latitude,Longitude=longitude,Offset=offset,
                Place=match?chosen.Name:$"{latitude:0.####}°, {longitude:0.####}°",
                Zone=match && offset==chosenOffset?chosen.Zone:"",Ambient=IRead(ambient,-100,85),
                WeatherTime=null,WeatherOffset=null};
        }
        IRow(IButton("Use clear sky",()=>{
            if(!DateOnly.TryParseExact(date.Text?.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)
                || !Sky.TryClock(time.Text??"",out var clock))
                throw new InvalidOperationException("Use YYYY-MM-DD and a 24-hour time such as 14:30.");
            var value=Location().AtLocal(day.ToDateTime(clock));
            Edit(()=>project.Sun=value);
        }),IButton("Use time now",()=>{
            var value=Location().AtUtc(DateTime.UtcNow);
            Edit(()=>project.Sun=value);
        }));
        var weather=IButton("Get current weather");
        weather.Click+=async (_,_)=>{
            weather.IsEnabled=false;weather.Content="Fetching weather…";
            try
            {
                var fresh=await Solar.Weather(Location().AtUtc(DateTime.UtcNow));
                if(revision==inspectorRevision)Edit(()=>project.Sun=fresh);
            }
            catch(Exception e){if(revision==inspectorRevision)Notice("Weather unavailable. "+e.Message);}
            finally{weather.Content="Get current weather";weather.IsEnabled=true;}
        };
        IAdd(weather);
        INote("Open-Meteo · CC BY 4.0. Search sends the place name. Current weather sends coordinates for a model snapshot. Clear sky works offline.");
        ITitle("Custom sun");
        var aim=IField("Azimuth (°)",sky.Azimuth);
        var elevation=IField("Altitude (°)",sky.Elevation);
        var direct=IField("Direct (W/m²)",sky.Direct);
        var diffuse=IField("Diffuse (W/m²)",sky.Diffuse);
        IAdd(IButton("Apply custom sun",()=>{
            var value=sky with {Mode=Mode.Custom,Azimuth=IRead(aim,0,360),Elevation=IRead(elevation,0,90),
                Direct=IRead(direct,0,3000),Diffuse=IRead(diffuse,0,2000),Ambient=IRead(ambient,-100,85)};
            Edit(()=>project.Sun=value);
        }));
        IAdd(IButton("View panel output",()=>Switch(Tool.Stats)));
    }

    void InspectorStats()
    {
        var estimates=Solar.Estimate(project);
        var stats=StringStats.Calculate(project,estimates);
        ITitle($"{stats.PanelCount} panels   ·   {stats.StringCount} strings");
        INote($"{stats.ConnectedCount} connected   ·   {stats.Unconnected.Count} unconnected");
        ITitle($"{stats.AvailableDcWatts:0.#} W available DC");
        INote($"{stats.RatedWatts:0.#} W total nameplate\nPanel estimates before string and inverter losses. Delivered power is not simulated.");
        IAdd(IButton("Shade map",()=>ShadeMapWindow.Open(this,()=>project)));
        IRow(IButton("Edit wiring",()=>Switch(Tool.Wiring)),IButton("Sun settings",()=>Switch(Tool.Sun)));
        void Breakdown(IReadOnlyList<Unit> panels)
        {
            var details=new StackPanel{Spacing=4};
            var toggle=IButton("Show panels");
            toggle.Click+=(_,_)=>{
                if(details.Children.Count==0)
                    foreach(var panel in panels)
                    {
                        var m=panel.Module;
                        details.Children.Add(IText($"#{panel.Id}   {m.Name}\n{m.Volts:0.##} Vmp   ·   {m.Watts:0.#} W   ·   {estimates[panel.Id].Watts:0.#} W DC"));
                    }
                details.IsVisible=!details.IsVisible;toggle.Content=details.IsVisible?"Hide panels":"Show panels";
            };
            details.IsVisible=false;IAdd(toggle);IAdd(details);
        }
        int index=0;
        foreach(var chain in stats.Strings)
        {
            ITitle($"String {++index}   ·   {chain.PanelCount} panels");
            INote($"− #{chain.OpenNegative}    →    + #{chain.OpenPositive}\n{chain.Vmp:0.##} Vmp sum   ·   {chain.RatedWatts:0.#} W rated\n{chain.AvailableDcWatts:0.#} W available DC\n{chain.RouteMetres:0.##} m route   ·   {chain.CableMetres:0.##} m cable\n{chain.ExtensionMetres:0.##} m extensions included");
            Breakdown(chain.Panels);
        }
        if(stats.Unconnected.Count>0){ITitle("Unconnected panels");Breakdown(stats.Unconnected);}
    }
}
