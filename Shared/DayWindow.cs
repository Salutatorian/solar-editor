#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
#endif
using static SolarEditor.StudyUi;
namespace SolarEditor;

sealed class DayWindow:Window
{
    readonly Project site;
    readonly PowerBoard board;
    readonly Scenario left,right;
    readonly TextBlock location=Label("",13,false,UiTheme.Muted);
    readonly TextBlock state=Label("",12,false,UiTheme.Muted);
    readonly TextBlock when=Label("",14,true);
    readonly TextBlock summary=Label("",14,true);
    readonly TextBlock legend=Label("Dark bands show night. Red marks a supply gap. Click or drag the chart to inspect a time.",12,false,UiTheme.Muted);
    readonly StackPanel results=new();
    readonly DayPlot plot=new();
    readonly ComboBox metric=ListField(165);
    readonly List<(DayMetric Kind,string Name)> metrics=[
        (DayMetric.Charge,"Battery charge"),(DayMetric.Delivered,"AC delivered"),
        (DayMetric.Requested,"AC requested"),(DayMetric.Solar,"Solar used"),(DayMetric.Stored,"Stored energy")];
    readonly Slider time=new(){Minimum=0,Maximum=86400,SmallChange=300,LargeChange=3600,VerticalAlignment=VerticalAlignment.Center};
    readonly Button dawn,lossA,lossB,shade;
    readonly Readings readingsA,readingsB;
    readonly Grid dataRows=Columns(-146,1,1);
    CancellationTokenSource? running;
    DayComparison? day;
    bool ready,closed,movingSun;
    static ComboBox ListField(double width=double.NaN)=>new(){
        Width=width,HorizontalAlignment=HorizontalAlignment.Stretch,FontSize=13,
        VerticalAlignment=VerticalAlignment.Center,MinHeight=30,MaxDropDownHeight=305};

    internal DayWindow(Project project,PowerBoard snapshot)
    {
        site=project;board=snapshot;movingSun=site.Sun.Moving;
        Title="24-hour test  ·  "+site.Name;
        Width=1000;Height=802;MinWidth=720;MinHeight=485;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=UiTheme.Surface;Foreground=UiTheme.Ink;FontSize=13;
#if WINDOWS
        FontFamily=new FontFamily("Segoe UI");
        Width=Math.Min(Width,SystemParameters.WorkArea.Width*.95);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height*.94);
#endif
        var body=new DockPanel{Margin=new Thickness(18,14,18,12)};
        var header=Columns(1,0,0);header.Margin=new Thickness(0,0,0,11);
        var title=new StackPanel();
        title.Children.Add(Label("24-hour test",20,true));
        location.Margin=new Thickness(0,3,10,0);title.Children.Add(location);
        Cell(header,title,0);
        if(!site.Sun.Moving)
        {
            Button? light=null;
            light=ActionButton("Use location day",()=>{
                movingSun=!movingSun;
                light!.Content=movingSun?"Use fixed sun":"Use location day";Calculate();
            });
            Cell(header,light,1).Margin=new Thickness(0,0,7,0);
        }
        shade=Cell(header,ActionButton("Shade map",()=>{
            if(day!=null)ShadeMapWindow.Open(this,()=>site,day.Start);
        }),2);
        DockAt(body,header,Dock.Top);
        var options=EnergySimulation.Options(site,board);
        var choices=Columns(1,-15,1);
        left=new Scenario("A",Sea,board,options,false,Calculate);
        right=new Scenario("B",Gold,board,options,true,Calculate);
        Cell(choices,left.View,0);Cell(choices,right.View,2);
        DockAt(body,choices,Dock.Top);

        var footer=Columns(1,0);
        footer.Margin=new Thickness(0,8,0,0);
        state.Margin=new Thickness(0,0,14,0);
        Cell(footer,state,0);
        Cell(footer,ActionButton("Close",Close),1).MinWidth=82;DockAt(body,footer,Dock.Bottom);
        var summaryLine=Columns(1,0);
        summaryLine.Margin=new Thickness(0,12,0,8);summary.Margin=new Thickness(0,0,7,0);
        Cell(summaryLine,summary,0);Cell(summaryLine,metric,1);
        bool grid=board.Parts.Any(p=>p.Policy is {Grid:not GridMode.Off});
        if(grid)metrics.Add((DayMetric.Grid,"Grid import"));
        if(board.Parts.Any(AirControl.Supports))metrics.Add((DayMetric.Room,"Room temperature"));
        metric.ItemsSource=metrics.Select(m=>m.Name).ToArray();metric.SelectedIndex=0;
        metric.SelectionChanged+=(_,_)=>{if(day!=null && metric.SelectedIndex>=0)plot.Chart(day,metrics[metric.SelectedIndex].Kind);};
        results.Children.Add(summaryLine);
        results.Children.Add(plot);
        plot.Seek=sec=>{if(day!=null)time.Value=sec;};
        time.ValueChanged+=(_,_)=>ReadCursor();
        time.Margin=new Thickness(58,0,19,2);
        results.Children.Add(time);
        var nav=Columns(1,0,0,0);
        when.Margin=new Thickness(0,0,7,0);
        Cell(nav,when,0);
        dawn=Cell(nav,ActionButton("Sunrise",()=>{if(day?.A.Sunrise is DayPoint p)time.Value=p.Second;}),1);
        lossA=Cell(nav,ActionButton("A   First gap",()=>Gap(day?.A)),2);
        lossB=Cell(nav,ActionButton("B   First gap",()=>Gap(day?.B)),3);
        foreach(var b in new[]{lossA,lossB})b.Margin=new Thickness(6,0,0,0);
        nav.Margin=new Thickness(0,0,0,10);results.Children.Add(nav);
        List<string> labels=["At this time","Battery",grid?"Solar / grid import":"Solar used","Demand / served",
            "Room","Full day","At sunrise","Solar / AC out"];
        if(grid)labels.Add("Grid import");
        labels.AddRange(["Unserved energy","Time without power","Gap at cursor"]);
        for(int i=0;i<labels.Count;i++)
        {
            dataRows.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            Grid.SetRow(Cell(dataRows,RowText(labels[i],i is 0 or 5,UiTheme.Muted),0),i);
        }
        readingsA=new(dataRows,1,grid);readingsB=new(dataRows,2,grid);
        results.Children.Add(Block(dataRows,12,8));
        legend.Margin=new Thickness(0,7,4,2);results.Children.Add(legend);
        body.Children.Add(new ScrollViewer{Content=results,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Content=body;
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Close();}};
        Closed+=(_,_)=>{closed=true;running?.Cancel();};
#if WINDOWS
        Loaded+=(_,_)=>{ready=true;Calculate();};
#else
        Opened+=(_,_)=>{ready=true;Calculate();};
#endif
    }

    static TextBlock RowText(string text,bool strong=false,SolidColorBrush? brush=null)
    {
        var t=Label(text,13,strong,brush);
        t.Margin=new Thickness(0,1,7,1);t.MinHeight=18;
        return t;
    }
    static string Duration(double seconds)
    {
        int minutes=(int)Math.Round(seconds/60);
        return seconds switch{
            <=0=>"None",<60=>$"{(int)Math.Ceiling(seconds)} s",
            <3597=>$"{seconds/60:0.#} min",_=>$"{minutes/60} h {minutes%60:00} min"};
    }
    sealed class Readings
    {
        readonly TextBlock[] rows;
        readonly bool grid;
        public Readings(Grid table,int column,bool showGrid)
        {
            grid=showGrid;
            rows=Enumerable.Range(0,table.RowDefinitions.Count).Select(i=>RowText("",i is 0 or 5)).ToArray();
            for(int i=0;i<rows.Length;i++)Grid.SetRow(Cell(table,rows[i],column),i);
        }
        static string Charge(DayPoint p)=>p.CapacityWh>0?$"{100*p.Charge:0.#}%   ·   {p.StoredWh/1000:0.00} / {p.CapacityWh/1000:0.##} kWh":"No active bank";
        public void Fill(DayResult result,string key,SolidColorBrush ink)
        {
            rows[0].Text=key;rows[0].Foreground=ink;
            rows[5].Text=result.Verdict;
            rows[5].Foreground=result.Gaps.Length>0?Alert:UiTheme.Ink;
            rows[6].Text=result.Sunrise is { } p?Charge(p):"No sunrise in this test";
            rows[7].Text=$"{result.SolarWh/1000:0.00} / {result.UsedWh/1000:0.00} kWh";
            if(grid)rows[8].Text=result.ImportedWh is >0 and <10?"<0.01 kWh":$"{result.ImportedWh/1000:0.00} kWh";
            var missed=Math.Max(0,result.RequestedWh-result.UsedWh);
            rows[^3].Text=missed<.001?"None":missed<10?$"{missed:0.##} Wh":$"{missed/1000:0.00} kWh";
            rows[^2].Text=Duration(result.InterruptedSeconds);
        }
        public void At(DayResult result,int i)
        {
            var p=result.Points[i];
            rows[1].Text=Charge(p);
            rows[2].Text=grid?$"{p.SolarW:N0} / {p.GridW:N0} W":$"{p.SolarW:N0} W";
            rows[3].Text=$"{p.RequestedW:N0} / {p.DeliveredW:N0} W";
            rows[4].Text=p.TemperatureF.HasValue?$"#{result.RoomId}   ·   {AirReadout.Degrees(p.TemperatureF.Value)}":"No AC";
            var previous=i>0?result.Points[i-1].Second:-.01;
            var gap=result.Gaps.FirstOrDefault(g=>g.To>previous && (i==0?g.From==0:g.From<p.Second));
            rows[^1].Foreground=gap.Why!=null?Alert:UiTheme.Muted;
            rows[^1].Text=gap.Why==null?"":$"{result.At(gap.From):HH:mm:ss}–{result.At(gap.To):HH:mm:ss}   {gap.Why}";
        }
    }
    void Gap(DayResult? result)
    {
        if(result is not {Gaps.Length:>0})return;
        int i=result.Index(result.Gaps[0].From);
        if(i>0 && result.Points[i].Second<=result.Gaps[0].From)i++;
        time.Value=result.Points[Math.Min(i,result.Points.Length-1)].Second;
    }
    void ReadCursor()
    {
        if(day==null)return;
        int i=day.A.Index(time.Value);
        if(i>0 && time.Value-day.A.Points[i-1].Second<day.A.Points[i].Second-time.Value)i--;
        plot.Move(i);
        var p=day.A.Points[i];
        when.Text=$"{p.Clock:ddd HH:mm}   ·   "+(p.Dark?"Night":"Daylight")+
            (i==0?"   ·   Start":i==day.A.Points.Length-1?"   ·   End":"");
        readingsA.At(day.A,i);readingsB.At(day.B,i);
    }
    async void Calculate()
    {
        if(!ready || closed)return;
        running?.Cancel();
        var job=new CancellationTokenSource();
        running=job;
        var token=job.Token;
        try
        {
            double cursor=day==null?double.NaN:time.Value;
            day=null;results.IsEnabled=false;shade.IsEnabled=false;
            state.Foreground=UiTheme.Muted;state.Text="Calculating both designs…";
            var sky=site.Sun;
            if(movingSun && sky.Mode!=Mode.Location)
                sky=sky.LocationDay();
            var local=ApplianceSchedule.ClockAt(sky,board.Energy?.Seconds??0);
            location.Text=$"{local:ddd d MMM yyyy, HH:mm}   ·   "+(movingSun?sky.Place+"   ·   Location sun":$"{sky.Mode} light held fixed");
            var sample=new Project{Sun=sky,Roofs=site.Roofs,Units=site.Units,Cables=site.Cables};
            var a=left.Change;var b=right.Change;
            var progress=new Progress<int>(value=>{
                if(job==running && !closed && day==null)state.Text=$"Calculating both designs…   {value}%";});
            var result=await Task.Run(()=>DayTest.Compare(sample,board,a,b,token,progress),token);
            if(token.IsCancellationRequested || closed || job!=running)return;
            day=result;
            results.IsEnabled=true;shade.IsEnabled=true;
            var first=result.A;var second=result.B;
            readingsA.Fill(first,"A   ·   Solid",Sea);readingsB.Fill(second,"B   ·   Dashed",Gold);
            dawn.IsEnabled=first.Dawn>=0;
            dawn.Content=first.Sunrise is DayPoint rise?$"Sunrise   {rise.Clock:HH:mm}":"No sunrise";
            lossA.IsEnabled=first.Gaps.Length>0;lossB.IsEnabled=second.Gaps.Length>0;
            plot.Chart(result,metrics[metric.SelectedIndex].Kind);
            time.Value=double.IsFinite(cursor)?cursor:first.Sunrise?.Second??time.Maximum;
            ReadCursor();
            summary.Text=Summary(first,second);
            state.Text="Preview only. Watts average the preceding interval (up to 5 min). "+
                (movingSun?"Sunrise follows the site clock.":"Fixed light has no sunrise. Try a location day.");
            var info=first.Notes.Concat(second.Notes).Distinct().ToArray();
            legend.Text="Dark bands show night. Red marks a supply gap. Click or drag the chart to inspect a time."+
                (info.Length>0?"\n"+string.Join("   ",info):"");
        }
        catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex)
        {
            if(job==running && !closed){state.Foreground=Alert;state.Text=ex.Message;}
        }
        finally
        {
            if(running==job)running=null;
            job.Dispose();
        }
    }

    static string Summary(DayResult a,DayResult b)
    {
        if(!a.Requested && !b.Requested)return "No loads switched on";
        double saved=a.InterruptedSeconds-b.InterruptedSeconds;
        if(Math.Abs(saved)>=1)return $"{(saved>0?"B":"A")} reduces time without power by {Duration(Math.Abs(saved))}";
        if(a.Gaps.Length>0 || b.Gaps.Length>0 || !a.Requested || !b.Requested)return "Compare supply gaps over 24 hours";
        if(a.ImportedWh==0 && b.ImportedWh==0)
            return a.Dawn>=0?"Both supply every load through sunrise":"Both supply every load for 24 hours";
        if(a.ImportedWh==0 || b.ImportedWh==0)return $"Both meet demand   ·   Only {(a.ImportedWh>0?"A":"B")} uses grid power";
        double difference=a.ImportedWh-b.ImportedWh;
        return Math.Abs(difference)<10?"Both meet demand with grid power":
            $"Both meet demand   ·   {(difference>0?"B":"A")} imports {Math.Abs(difference)/1000:0.00} kWh less from the grid";
    }

    // Both columns support the same choices. For example set A and B to
    // different thermostat targets, or pit a larger bank against a longer string.
    sealed class Scenario
    {
        record Choice(string Text,string[] Values,int Default,Func<int,TrialChange> Apply,Func<int,string> Explain);
        readonly List<Choice> choices=[];
        readonly ComboBox kind=ListField(),value=ListField(102);
        readonly TextBlock detail=Label("",12,false,UiTheme.Muted);
        public readonly Border View;
        bool populating;
        public TrialChange Change=>choices[kind.SelectedIndex].Apply(Math.Max(0,value.SelectedIndex));
        public Scenario(string name,SolidColorBrush color,PowerBoard board,TrialOptions options,bool alternative,Action run)
        {
            choices.Add(new("As built",[],0,_=>new(),_=>"Current switches, charge and room temperatures."));
            foreach(var bank in options.Banks)
            {
                choices.Add(new($"Add batteries like #{bank.Pack}",
                    Enumerable.Range(1,12).Select(n=>$"+{n}").ToArray(),0,
                    i=>new(BatteryId:bank.Pack,Batteries:i+1),
                    i=>$"+{bank.Kwh*(i+1):0.##} kWh on #{bank.Inverter} · same starting charge % as #{bank.Pack}."));
            }
            foreach(var s in options.Strings)
            {
                string Info(int n)
                {
                    double v=s.Extended(n+1);
                    if(v<s.Minimum)return $"{v:0.####} Vmp is below {s.Minimum:0.#} V. This string stays inactive.";
                    return v>s.Limit?$"{v:0.####} Vmp exceeds {s.Limit:0.#} V. This string will drop out.":
                        $"{s.Count+n+1} panels · {v:0.#} Vmp · repeats the last panel’s light and shade.";
                }
                choices.Add(new($"Extend string at #{s.Feed}",
                    Enumerable.Range(1,24).Select(n=>$"+{n}").ToArray(),1,
                    i=>new(FeedId:s.Feed,Panels:i+1),Info));
            }
            foreach(var p in board.Parts.Where(p=>p.On && AirControl.Supports(p) && AirControl.For(p).Mode!=AirMode.Fan))
            {
                int min=AirControl.Minimum(p);
                var c=AirControl.For(p);
                choices.Add(new($"{(p.Model==SplitAir.Id?"Mini-split":"Window AC")} #{p.Id} · {c.Mode}",
                    Enumerable.Range(min,AirControl.Maximum-min+1).Select(v=>$"{v}°F").ToArray(),
                    ((alternative?74:68)-min),i=>new(AirId:p.Id,TargetF:min+i),
                    i=>$"Target {AirReadout.Degrees(min+i)} · existing fan setting and schedule."));
            }
            foreach(var p in board.Parts.Where(p=>p.On && p.Schedule!=null))
            {
                var timer=p.Schedule!;
                int original=timer.Periods.Min(h=>h.Start);
                var times=Enumerable.Range(0,48).Select(i=>30*i).Append(original).Distinct().Order().ToArray();
                string label=p.Model switch {
                    "lectron-l1-j1772" or "ev-240"=>"EV charger",
                    WindowAir.Id=>"Window AC",SplitAir.Id=>"Mini-split",
                    _=>p.Spec.Brand=="Generic"?p.Spec.Model:p.Spec.Brand
                };
                choices.Add(new($"Start {label} #{p.Id} at",times.Select(RunPeriod.Clock).ToArray(),
                    Array.IndexOf(times,alternative && original!=600?600:original),
                    i=>new(TimerId:p.Id,StartMinute:times[i]),
                    i=>timer.Periods.Length<=3?$"Daily   {timer.ShiftTo(times[i]).Label}   ·   same duration.":
                        $"Move all {timer.Periods.Length} runs together from {RunPeriod.Clock(original)}. Same total hours."));
            }
            if(board.Parts.Any(p=>p.Schedule!=null))
                choices.Add(new("Ignore schedules",[],0,_=>new(IgnoreTimers:true),
                    _=>"Switched-on appliances can run all day."));
            var stack=new StackPanel();View=Block(stack,11,10);
            var row=Columns(-24,1,0);
            Cell(row,Label(name,16,true,color),0);Cell(row,kind,1);Cell(row,value,2);
            value.Margin=new Thickness(7,0,0,0);
            stack.Children.Add(row);stack.Children.Add(detail);
            detail.Margin=new Thickness(0,6,0,0);
            kind.ItemsSource=choices.Select(c=>c.Text).ToArray();
            kind.SelectionChanged+=(_,_)=>{
                if(kind.SelectedIndex<0)return;
                populating=true;
                var item=choices[kind.SelectedIndex];
                value.ItemsSource=item.Values;
                value.SelectedIndex=item.Values.Length==0?-1:item.Default;
#if WINDOWS
                value.Visibility=item.Values.Length==0?Visibility.Collapsed:Visibility.Visible;
#else
                value.IsVisible=item.Values.Length!=0;
#endif
                populating=false;Updated();
            };
            void Updated()
            {
                if(populating || kind.SelectedIndex<0)return;
                detail.Text=choices[kind.SelectedIndex].Explain(Math.Max(0,value.SelectedIndex));
                run();
            }
            value.SelectionChanged+=(_,_)=>Updated();
            kind.SelectedIndex=alternative && choices.Count>1?1:0;
        }
    }
}
