#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FontWeights=Avalonia.Media.FontWeight;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
    TextBlock? airMeter;

    static string AirMeterText(BoardPart p,EnergyReading m)
    {
        if(!p.On)return "OFF   ·   0 W";
        if(!m.Powered.Contains(p.Id))return "NO SUPPLY   ·   0 W";
        var c=AirControl.For(p);
        float w=m.DeviceW.GetValueOrDefault(p.Id);
        string state=c.Mode==AirMode.Fan?"FAN ONLY":c.Delta()<=0?"AT TARGET":
            p.Model==WindowAir.Id && w<=AirDemand.For(p).FanW+4?"FAN CYCLE":
            c.Mode==AirMode.Heat?"HEATING":"COOLING";
        return $"{state}   ·   {w:N0} W   ·   {w/120:0.00} A";
    }

    // Each handset acts only on the selected device. The live readout is
    // updated by the same meter as the Power pane, including breaker trips.
    void AirRemote(BoardPart part)
    {
        var c=AirControl.For(part);
        bool split=part.Model==SplitAir.Id,fan=c.Mode==AirMode.Fan;
        void Changed(bool ok)
        {
            if(!ok){Say();return;}
            keepScroll=true;Refresh();
        }
        void Key(AirAction key)=>Changed(session.ChangeAir(part.Id,key));
        void Mode(AirMode mode)
        {
            if(c.Mode!=mode)Changed(session.Commit(Board.Replace(part with {Climate=c with {Mode=mode}})));
        }
        static string Degrees(int f)=>$"{f}°F   /   {(f-32)*5/9d:0.#}°C";
        static Grid Row(params Button[] items)
        {
            var line=new Grid();
            for(int i=0;i<items.Length;i++)
            {
                line.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(items[i],i);line.Children.Add(items[i]);
            }
            return line;
        }
        static SolidColorBrush Rgb(byte r,byte g,byte b)=>new(Color.FromRgb(r,g,b));
        var handset=new StackPanel();
        var lcd=new StackPanel();
        var ink=Rgb(21,40,36);
        void Screen(string value,double size,bool strong=false)
        {
            lcd.Children.Add(new TextBlock{Text=value,FontSize=size,Foreground=ink,TextAlignment=TextAlignment.Center,
                FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,1,0,1)});
        }
        Screen(fan?$"SPEED   /   {c.FanName(part).ToUpperInvariant()}":$"{c.Mode.ToString().ToUpperInvariant()}    /    FAN  {c.FanName(part).ToUpperInvariant()}",12,true);
        Screen(fan?"FAN ONLY":$"{c.TargetF}°F",fan?23:33,true);
        if(!fan)Screen($"{(c.TargetF-32)*5/9d:0.#}°C   set temperature",12);
        airMeter=new TextBlock{FontSize=12,Foreground=ink,TextAlignment=TextAlignment.Center,
            FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,6,0,1)};
        lcd.Children.Add(airMeter);
        handset.Children.Add(new Border{Background=Rgb(177,200,189),BorderBrush=Rgb(75,95,87),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(3,7,3,7),
            Margin=new Thickness(2,2,2,7),Child=lcd});
        Button Press(string label,Action run,bool active=false)
        {
            var b=ButtonFor(label,run);
            b.MinHeight=31;b.Margin=new Thickness(2);b.Padding=new Thickness(3,4,3,4);
            if(active){b.Background=UiTheme.Ink;b.Foreground=UiTheme.Surface;b.FontWeight=FontWeights.SemiBold;}
            return b;
        }
        var colder=Press("−  Cooler",()=>Key(AirAction.Colder));
        var warmer=Press("+  Warmer",()=>Key(AirAction.Warmer));
        colder.IsEnabled=!fan && c.TargetF>AirControl.Minimum(part);
        warmer.IsEnabled=!fan && c.TargetF<AirControl.Maximum;
        handset.Children.Add(Row(colder,warmer));
        var cool=Press("Cool",()=>Mode(AirMode.Cool),c.Mode==AirMode.Cool);
        var blow=Press("Fan only",()=>Mode(AirMode.Fan),fan);
        handset.Children.Add(split?Row(cool,Press("Heat",()=>Mode(AirMode.Heat),c.Mode==AirMode.Heat),blow):Row(cool,blow));
        handset.Children.Add(Row(Press(part.On?"Turn off":"Turn on",()=>Changed(session.Toggle(part.Id,-1))),
            Press("Fan  ·  "+c.FanName(part),()=>Key(AirAction.Fan))));
        var brand=Caption($"{(split?"ZONE AIR":"LG")}    /    REMOTE   {part.Id}");
        brand.TextAlignment=TextAlignment.Center;brand.FontSize=11;brand.Margin=new Thickness(0,8,0,0);
        handset.Children.Add(brand);
        pane.Children.Add(new Border{Background=UiTheme.Paper,BorderBrush=UiTheme.Rule,
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(10),
            Margin=new Thickness(3,9,3,5),Child=handset});
        UpdateMeters();

        var demand=AirDemand.For(part);
        Heading($"Test room   ·   {Degrees(c.Room())}");
        var down=ButtonFor("−1°F room",()=>Key(AirAction.RoomDown));
        var up=ButtonFor("+1°F room",()=>Key(AirAction.RoomUp));
        down.IsEnabled=c.Room()>45;up.IsEnabled=c.Room()<105;pane.Children.Add(Row(down,up));
        if(!part.On)Note("Turn the unit on to draw power at these settings.");
        else if(fan)Note("Fan only. Temperature controls are inactive.");
        else if(c.Delta()<=0)Note("Target reached. Only the indoor fan draws power when supplied.");
        else if(!Board.Variations)Note($"Steady request   ·   {demand.Fixed:N0} W. Turn on variation in Power to simulate cycling or modulation.");
        else if(split)Note($"Variable compressor   ·   {demand.Average:N0} W average request");
        else Note($"Compressor   ·   {demand.Duty:P0} of each 10 min cycle\nAverage request   ·   {demand.Average:N0} W");
        Pair("Reset remote",()=>Key(AirAction.Reset),"Power",ShowPower);
        Note("Room temperature stays fixed during each test. Tap Fan to change speed.");
    }
}
