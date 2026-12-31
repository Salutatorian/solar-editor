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

// A draft lives only in this window. A single commit saves all the timers
// together so undo restores both manual switches and schedules.
sealed class ScheduleWindow:Window
{
    readonly PowerBoard original;
    readonly List<Entry> drafts=[];
    readonly TextBlock message=Label("",12,false,UiTheme.Muted);
    internal PowerBoard? Edited {get;private set;}
    readonly double minute;
    public ScheduleWindow(PowerBoard board,Sky sky,int focus=0)
    {
        original=board;
        var local=ApplianceSchedule.ClockAt(sky,board.Energy?.Seconds??0);
        minute=local.TimeOfDay.TotalMinutes;
        Title="Appliance schedules";Background=UiTheme.Surface;Foreground=UiTheme.Ink;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=742;Height=670;MinWidth=560;MinHeight=405;
#if WINDOWS
        FontFamily=new FontFamily("Segoe UI");Height=Math.Min(Height,SystemParameters.WorkArea.Height*.90);
#endif
        var body=new DockPanel{Margin=new Thickness(19,15,19,15)};
        var top=Columns(1,0);
        Cell(top,Label("Daily schedules",20,true),0);
        Cell(top,Label($"{local:HH:mm}   ·   Site time",13,true,Sea),1);
        DockAt(body,top,Dock.Top);
        var hint=Label("Set the hours when each appliance can run. The power switch must also be on. Use 24-hour time. A run from 22:00 to 06:00 continues past midnight.",13,false,UiTheme.Muted);
        hint.Margin=new Thickness(0,6,0,14);DockAt(body,hint,Dock.Top);
        var footer=Columns(1,0,0);footer.Margin=new Thickness(0,13,0,0);
        message.Margin=new Thickness(0,0,12,0);
        Cell(footer,message,0);
        Cell(footer,ActionButton("Cancel",Close),1).Margin=new Thickness(4,0,8,0);
        var apply=Cell(footer,ActionButton("Save schedules",Save,true),2);
        DockAt(body,footer,Dock.Bottom);
        var devices=new StackPanel();
        foreach(var part in board.Parts.Where(ApplianceSchedule.Supports).OrderByDescending(p=>p.Id==focus).ThenBy(p=>p.Id))
        {
            var entry=new Entry(part,minute);
            drafts.Add(entry);
            devices.Children.Add(entry.View);
        }
        if(drafts.Count==0)
        {
            devices.Children.Add(Block(Label("Add an appliance to the board to give it a daily schedule."),15,20));
            apply.IsEnabled=false;
        }
        message.Text="Remove all hours to return to manual control.";
        body.Children.Add(new ScrollViewer {Content=devices,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        Content=body;
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Close();}};
    }

    void Save()
    {
        var changed=new Dictionary<int,BoardPart>();
        foreach(var entry in drafts)
        {
            if(!entry.TryRead(out var part,out var issue))
            {
                message.Foreground=Alert;
                message.Text=$"#{part.Id}   {issue}";
                return;
            }
            if(part!=original.Part(part.Id))changed[part.Id]=part;
        }
        Edited=changed.Count==0?original:original with {
            Parts=original.Parts.Select(p=>changed.GetValueOrDefault(p.Id,p)).ToArray()};
        Close();
    }

    sealed class Entry
    {
        readonly BoardPart part;
        readonly List<(TextBox Start,TextBox End)> boxes=[];
        readonly StackPanel ranges=new();
        readonly Grid bar=new(){Height=9,Background=UiTheme.Rule};
        readonly TextBlock note=Label("",12);
        readonly double now;
        bool enabled;
        internal Border View {get;}
        internal Entry(BoardPart item,double minute)
        {
            part=item;now=minute;enabled=item.On;
            var stack=new StackPanel();
            View=Block(stack,13,11);View.Margin=new Thickness(0,0,5,8);
            var header=Columns(1,0,0);
            Cell(header,Label($"#{part.Id}   {part.HoverName()}",14,true),0).Margin=new Thickness(0,0,5,0);
            Button? power=null;
            power=ActionButton(enabled?"Power · On":"Power · Off",()=>{
                enabled=!enabled;power!.Content=enabled?"Power · On":"Power · Off";Redraw();
            });
            power.MinWidth=94;
            Cell(header,power,1).Margin=new Thickness(4,0,7,0);
            Cell(header,ActionButton("+ Add hours",()=>{
                int start=720;
                if(boxes.Count!=0 && Parse(boxes[^1].End,out int final))start=(final+60)%1440;
                AddHours(new(start,(start+180)%1440));
                Redraw();
            }),2);
            stack.Children.Add(header);
            var ticks=Columns(1,1,1,1,0);ticks.Margin=new Thickness(0,7,0,2);
            for(int i=0;i<=4;i++)Cell(ticks,Label($"{6*i:00}",11,false,UiTheme.Muted),i);
            stack.Children.Add(ticks);stack.Children.Add(bar);
            stack.Children.Add(ranges);
            note.Margin=new Thickness(0,6,0,0);stack.Children.Add(note);
            if(item.Schedule!=null)foreach(var period in item.Schedule.Periods)AddHours(period);
            Redraw();
        }

        static bool Parse(TextBox b,out int value)
        {
            bool ok=Sky.TryClock(b.Text??"",out var time);
            value=time.Hour*60+time.Minute;return ok;
        }
        void AddHours(RunPeriod initial)
        {
            var row=Columns(0,1,0,1,0);
            row.Margin=new Thickness(0,9,0,0);
            TextBox ClockBox(int value,int i)
            {
                var t=new TextBox{Text=RunPeriod.Clock(value),Padding=new Thickness(7,4,7,4),
                    Margin=new Thickness(8,0,10,0),MaxLength=5,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center};
                Cell(row,t,i);return t;
            }
            Cell(row,Label("Start"),0);Cell(row,Label("End"),2);
            var start=ClockBox(initial.Start,1);var end=ClockBox(initial.End,3);
            boxes.Add((start,end));
            start.TextChanged+=(_,_)=>Redraw();end.TextChanged+=(_,_)=>Redraw();
            Cell(row,ActionButton("Remove",()=>{
                boxes.Remove((start,end));ranges.Children.Remove(row);Redraw();
            }),4);
            ranges.Children.Add(row);
        }
        public bool TryRead(out BoardPart changed,out string error)
        {
            changed=part;error="";
            var periods=new List<RunPeriod>();
            foreach(var fields in boxes)
            {
                if(!Parse(fields.Start,out int start) || !Parse(fields.End,out int end))
                {error="Use a time from 00:00 to 23:59.";return false;}
                if(start==end){error="Start and end must differ.";return false;}
                periods.Add(new(start,end));
            }
            ApplianceSchedule? schedule=periods.Count==0?null:new(periods.OrderBy(p=>p.Start).ToArray());
            if(schedule!=null && !schedule.Valid()){error="Some hours overlap. Shorten or remove a run.";return false;}
            if(schedule!=null && part.Schedule!=null && schedule.Periods.SequenceEqual(part.Schedule.Periods))
                schedule=part.Schedule;
            changed=part with {Schedule=schedule,On=enabled};return true;
        }
        void Redraw()
        {
            bar.Children.Clear();
            // Split overnight spans at midnight for a continuous 0..24 axis.
            bool good=TryRead(out var changed,out var issue);
            var spans=new List<(int Start,int End)>();
            if(good && changed.Schedule is { } timer)
            {
                foreach(var p in timer.Periods)
                {
                    if(p.Start<p.End)spans.Add((p.Start,p.End));
                    else {spans.Add((p.Start,1440));spans.Add((0,p.End));}
                }
            }
            else if(good)spans.Add((0,1440));
            var fill=enabled?Sea:UiTheme.Muted;
            void Band(double a,double end,SolidColorBrush brush)
            {
                if(end<=a)return;
                var row=Columns(Math.Max(.001,a),end-a,Math.Max(.001,1440-end));
                Cell(row,new Border{Background=brush},1);
                bar.Children.Add(row);
            }
            foreach(var span in spans)Band(span.Start,span.End,fill);
            Band(Math.Max(0,now-4),Math.Min(1440,now+4),UiTheme.Ink);
            note.Foreground=good?UiTheme.Muted:Alert;
            note.Text=!good?issue:!enabled?"Switch is off. No power will be requested.":
                changed.Schedule==null?"Manual   ·   On all day":
                (spans.Any(s=>now>=s.Start && now<s.End)?"Scheduled on":"Scheduled off")+"   ·   "+
                (spans.Sum(s=>s.End-s.Start)/60d).ToString("0.##")+" h daily";
        }
    }
}
