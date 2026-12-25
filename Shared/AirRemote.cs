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
    Action<EnergyReading>? refreshAir;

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
        TextBlock Screen(string value,double size,bool strong=false)
        {
            var line=new TextBlock{Text=value,FontSize=size,Foreground=ink,TextAlignment=TextAlignment.Center,
                FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,1,0,1)};
            lcd.Children.Add(line);return line;
        }
        Screen(fan?$"SPEED   /   {c.FanName(part).ToUpperInvariant()}":$"{c.Mode.ToString().ToUpperInvariant()}    /    FAN  {c.FanName(part).ToUpperInvariant()}",12,true);
        Screen(fan?"FAN ONLY":$"{c.TargetF}°F",fan?23:33,true);
        if(!fan)Screen($"{(c.TargetF-32)*5/9d:0.#}°C   set temperature",12);
        var room=Screen("",15,true);
        room.Margin=new Thickness(0,6,0,1);
        var supply=Screen("",12,true);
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
        var cool=Press("Cool",()=>Key(AirAction.Cool),c.Mode==AirMode.Cool);
        var blow=Press("Fan only",()=>Key(AirAction.FanOnly),fan);
        handset.Children.Add(split?Row(cool,Press("Heat",()=>Key(AirAction.Heat),c.Mode==AirMode.Heat),blow):Row(cool,blow));
        handset.Children.Add(Row(Press(part.On?"Turn off":"Turn on",()=>Changed(session.Toggle(part.Id,-1))),
            Press("Fan  ·  "+c.FanName(part),()=>Key(AirAction.Fan))));
        var brand=Caption($"{(split?"ZONE AIR":"LG")}    /    REMOTE   {part.Id}");
        brand.TextAlignment=TextAlignment.Center;brand.FontSize=11;brand.Margin=new Thickness(0,8,0,0);
        handset.Children.Add(brand);
        pane.Children.Add(new Border{Background=UiTheme.Paper,BorderBrush=UiTheme.Rule,
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(10),
            Margin=new Thickness(3,9,3,5),Child=handset});
        Heading("Simulation speed");
        PlaybackSpeed(true);
        var ambient=Caption("");pane.Children.Add(ambient);
        var down=ButtonFor("−1°F room",()=>Key(AirAction.RoomDown));
        var up=ButtonFor("+1°F room",()=>Key(AirAction.RoomUp));
        pane.Children.Add(Row(down,up));
        refreshAir=m=>
        {
            var air=new AirReadout(part,m);
            room.Text=$"Room   {air.Temperature}";
            supply.Text=$"{air.Status.ToUpperInvariant()}   ·   {air.Watts:N0} W   ·   {air.Watts/120:0.00} A";
            ambient.Text=air.Ambient;
            down.IsEnabled=air.TemperatureF>45;
            up.IsEnabled=air.TemperatureF<105;
        };
        UpdateMeters();
        Pair("Reset remote",()=>Key(AirAction.Reset),"Power",ShowPower);
        Note("Speed affects the whole board. At 60×, one minute passes each second.");
    }
}
