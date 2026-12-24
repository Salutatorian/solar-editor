using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SolarEditor;

// Controls hold these brush instances for their lifetime. Switching the palette
// keeps edit buffers, focus, selection, camera and the live power session intact.
static class UiTheme
{
    public static bool Dark {get;private set;}=true;
    public static string ToggleText=>Dark?"Light mode":"Dark mode";
    public static event Action? Changed;
    static Color Rgb(int rgb)=>Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    public static readonly SolidColorBrush Ink=new(Rgb(0xf2f3f5)), Muted=new(Rgb(0xbdc1c7)),
        Surface=new(Rgb(0x151618)),Paper=new(Rgb(0x1c1d20)),Canvas=new(Rgb(0x202226)),
        Rule=new(Rgb(0x474b51)),Accent=new(Rgb(0xd8dade)),Tab=new(Rgb(0x3a3d42));
    public static void Toggle()=>Apply(!Dark);

    public static void Apply(bool dark)
    {
        Dark=dark;
        Ink.Color=Rgb(dark?0xf2f3f5:0x161616);
        Muted.Color=Rgb(dark?0xbdc1c7:0x555555);
        Surface.Color=Rgb(dark?0x151618:0xffffff);
        Paper.Color=Rgb(dark?0x1c1d20:0xf2f2f2);
        Canvas.Color=Rgb(dark?0x202226:0xdedede);
        Rule.Color=Rgb(dark?0x474b51:0xcccccc);
        Accent.Color=Rgb(dark?0xd8dade:0x424242);
        Tab.Color=Rgb(dark?0x3a3d42:0xffffff);
        if(Application.Current is Application app)
        {
#pragma warning disable WPF0001
            app.ThemeMode=dark?ThemeMode.Dark:ThemeMode.None;
#pragma warning restore WPF0001
        }
        Changed?.Invoke();
    }

    // Use a themed modal for editor decisions. Native file pickers stay under
    // the operating system's control.
    public static MessageBoxResult Ask(Window owner,string text,string title,
        MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage icon=MessageBoxImage.None,
        MessageBoxResult initial=MessageBoxResult.None)
    {
        if(!Dark)return MessageBox.Show(owner,text,title,buttons,icon,initial);
        var box=new Window{Title=title,Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,
            Width=432,Background=Surface,Foreground=Ink,FontFamily=owner.FontFamily,FontSize=13};
        var panel=new StackPanel{Margin=new Thickness(18)};
        var message=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Ink};
        panel.Children.Add(new ScrollViewer{Content=message,MaxHeight=SystemParameters.WorkArea.Height*.55,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
            Margin=new Thickness(0,18,0,0)};
        var answer=buttons==MessageBoxButton.YesNo?MessageBoxResult.No:buttons==MessageBoxButton.OK?MessageBoxResult.OK:MessageBoxResult.Cancel;
        void Choice(MessageBoxResult result)
        {
            var b=new Button{Content="_"+result,MinWidth=76,Margin=new Thickness(6,0,0,0),
                IsDefault=initial==result || buttons==MessageBoxButton.OK,IsCancel=result==MessageBoxResult.Cancel};
            b.Click+=(_,_)=>{answer=result;box.Close();};
            row.Children.Add(b);
        }
        if(buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel){Choice(MessageBoxResult.Yes);Choice(MessageBoxResult.No);}
        else Choice(MessageBoxResult.OK);
        if(buttons is MessageBoxButton.YesNoCancel or MessageBoxButton.OKCancel)Choice(MessageBoxResult.Cancel);
        panel.Children.Add(row);box.Content=panel;box.ShowDialog();return answer;
    }
}
