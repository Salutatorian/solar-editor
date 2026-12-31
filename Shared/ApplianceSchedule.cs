using System.Text.Json.Serialization;

namespace SolarEditor;

// Daily wall-clock intervals. The end is exclusive, including for overnight runs.
readonly record struct RunPeriod(int Start,int End)
{
    public bool Includes(int minute)=>Start<End ? minute>=Start && minute<End : minute>=Start || minute<End;
    public static string Clock(int minute)=>$"{minute/60:00}:{minute%60:00}";
    public override string ToString()=>Clock(Start)+"–"+Clock(End);
}

sealed record ApplianceSchedule(RunPeriod[] Periods)
{
    [JsonIgnore] public string Label=>string.Join(" · ",Periods.Select(p=>p.ToString()));
    public bool Valid()
    {
        if(Periods==null || Periods.Length is 0 or >1440)return false;
        Span<bool> used=stackalloc bool[1440];
        used.Clear();
        foreach(var p in Periods)
        {
            if(p.Start is <0 or >=1440 || p.End is <0 or >=1440 || p.Start==p.End)return false;
            for(int m=p.Start;m!=p.End;m=(m+1)%1440)
            {
                if(used[m])return false;
                used[m]=true;
            }
        }
        return true;
    }
    public static bool Supports(BoardPart p)=>p.Spec.Style=="appliance" || p.Model is "appliance" or "load" or "ac-load";
    public bool Includes(DateTime local)
    {
        int minute=local.Hour*60+local.Minute;
        foreach(var period in Periods)if(period.Includes(minute))return true;
        return false;
    }
    // Shift all periods together on the daily clock. Keep pauses and run
    // lengths intact even when a period crosses midnight after the move.
    public ApplianceSchedule ShiftTo(int start)
    {
        if(start is <0 or >=1440)throw new ArgumentOutOfRangeException(nameof(start));
        int offset=start-Periods.Min(p=>p.Start)+1440;
        return new(Periods.Select(p=>new RunPeriod((p.Start+offset)%1440,(p.End+offset)%1440)).ToArray());
    }
    public static bool EnabledAt(BoardPart part,Sky sky,double seconds)=>
        part.On && (part.Schedule==null || part.Schedule.Includes(ClockAt(sky,seconds)));

    // A fixed light still has a clock. Weather starts at the snapshot time.
    // A location follows the same UTC timeline (and repeated/skipped hours) as the sun.
    public static DateTime ClockAt(Sky sky,double seconds)=>sky.Mode==Mode.Location
        ? EnergySimulation.SkyAt(sky,seconds).Time
        : (sky.Mode==Mode.Weather ? sky.WeatherTime??sky.Time : sky.Time).AddSeconds(seconds);

    // Split exactly when a device changes. A short run between two large time
    // steps still counts. Comparing successive local minutes handles DST jumps.
    internal static IEnumerable<double> Boundaries(Sky sky,BoardPart[] timed,double start,double seconds)
    {
        if(seconds<=0)yield break;
        var local=ClockAt(sky,start);
        double next=60-local.TimeOfDay.Ticks%TimeSpan.TicksPerMinute/(double)TimeSpan.TicksPerSecond;
        for(;next<=seconds;next+=60)
        {
            var after=ClockAt(sky,start+next).AddMilliseconds(1);
            foreach(var d in timed)
                if(d.Schedule!.Includes(local)!=d.Schedule.Includes(after))
                {
                    yield return next;
                    break;
                }
            local=after;
        }
    }
}

partial record BoardPart
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ApplianceSchedule? Schedule {get;init;}
}
