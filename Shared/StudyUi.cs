#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Element=System.Windows.FrameworkElement;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Element=Avalonia.Controls.Control;
using FontWeights=Avalonia.Media.FontWeight;
#endif

namespace SolarEditor;

// Common native controls for the two equipment dialogs. Widths below zero
// are fixed in device independent pixels. Zero sizes to content.
static class StudyUi
{
    public static Grid Columns(params double[] widths)
    {
        var g=new Grid();
        foreach(var w in widths)
            g.ColumnDefinitions.Add(new ColumnDefinition {Width=w==0?GridLength.Auto:w<0?
                new GridLength(-w):new GridLength(w,GridUnitType.Star)});
        return g;
    }
    public static T Cell<T>(Grid row,T item,int index) where T:Element
    {
        Grid.SetColumn(item,index);
        row.Children.Add(item);
        return item;
    }
    public static void DockAt(DockPanel parent,Element child,Dock side)
    {
        DockPanel.SetDock(child,side);parent.Children.Add(child);
    }
#if WINDOWS
    public static SolidColorBrush Tone(string night,string day)=>new((Color)ColorConverter.ConvertFromString(UiTheme.Dark?night:day));
#else
    public static SolidColorBrush Tone(string night,string day)=>new(Color.Parse(UiTheme.Dark?night:day));
#endif
    public static SolidColorBrush Sea=>Tone("#69DFC5","#006751");
    public static SolidColorBrush Gold=>Tone("#FFC375","#924300");
    public static SolidColorBrush Alert=>Tone("#FFA59D","#972F2B");
    public static TextBlock Label(string text,double size=13,bool bold=false,SolidColorBrush? brush=null)=>new(){
        Text=text,FontSize=size,Foreground=brush??UiTheme.Ink,TextWrapping=TextWrapping.Wrap,
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
    public static Button ActionButton(string name,Action click,bool primary=false)
    {
        var b=new Button{Content=name,FontSize=13,Padding=new Thickness(11,6,11,6),
            HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,
            MinHeight=31,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Center};
        if(primary)
        {
            b.Foreground=UiTheme.Surface;b.Background=UiTheme.Ink;
            b.FontWeight=FontWeights.SemiBold;
        }
        b.Click+=(_,_)=>click();
        return b;
    }
    public static Border Line()=>new(){Height=1,Background=UiTheme.Rule};
    public static Border Block(Element element,double x=12,double y=8)=>new(){
        Background=UiTheme.Paper,Padding=new Thickness(x,y,x,y),Child=element};
}

sealed partial class BoardWindow
{
    void TimerButton(BoardPart p)
    {
        ButtonRow(p.Schedule==null?"Schedule…":"Edit schedule…",()=>EditTimers(p.Id));
        if(p.Schedule!=null)Note("Daily   "+p.Schedule.Label);
    }
    void EditTimers(int focus=0)
    {
        var window=new ScheduleWindow(Board,session.Site.Sun,focus);
        Preview(window,()=>window.Edited);
    }
    void OpenDayTest()=>Preview(new DayWindow(session.Site,Board));

    // A modal test starts from an exact snapshot. Do not let the parent timer
    // count the time spent reading results or add a preview to Undo.
#if WINDOWS
    void Preview(Window window,Func<PowerBoard?>? changes=null)
#else
    async void Preview(Window window,Func<PowerBoard?>? changes=null)
#endif
    {
        bool wasRunning=powerTimer.IsEnabled,wasManual=manualPause,wasRecording=recordPlay;
        PauseTime();
        try
        {
#if WINDOWS
            window.Owner=this;
            window.ShowDialog();
#else
            await window.ShowDialog(this);
#endif
            if(!closed && changes?.Invoke() is PowerBoard updated && updated!=Board)
            {
                if(session.Commit(updated))
                {
                    wasRecording=true;
                    Refresh();
                }
                else Say();
            }
        }
        catch(Exception error){status.Text=error.Message;}
        finally
        {
            if(!closed)
            {
                manualPause=wasManual;recordPlay=wasRecording;
                if(wasRunning){playClock.Restart();powerTimer.Start();FanMotion();}
                ClockDisplay();
            }
        }
    }
}
