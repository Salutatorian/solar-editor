namespace SolarEditor;

// One independent thermal zone per AC. Only these values persist between
// steps. The requested setpoint and the measured air temperature are distinct.
readonly record struct RoomState(double TemperatureF,double AmbientF,bool Running)
{
    public static RoomState Initial(BoardPart part)
    {
        var c=AirControl.For(part);
        return new(c.Room(),c.Mode==AirMode.Heat?64:80,false);
    }

    public bool Valid()=>TemperatureF is >=45 and <=105 && AmbientF is >=45 and <=105;
}

// A lumped room with heat exchange to its surroundings. The capacitance,
// conductance and fan curves are illustrative, documented in APPLIANCES.md.
sealed class AirRoom
{
    const double Capacity=220;     // BTU per degree F, including contents
    const double Conductance=110;  // BTU per hour per degree F
    const double RestartGap=1;     // anti-chatter band in degrees F
    const double TimeConstant=3600*Capacity/Conductance;
    readonly AirControl control;
    readonly bool window;
    readonly int direction;
    public RoomState State {get;private set;}
    public double Supply {get;set;}
    public double MeanWatts {get;private set;}
    double output;
    double predicted;
    bool call;

    public AirRoom(BoardPart part,RoomState initial)
    {
        control=AirControl.For(part);
        direction=control.Mode switch {AirMode.Cool=>-1,AirMode.Heat=>1,_=>0};
        window=part.Model==WindowAir.Id;
        // Keep the current air temperature when switching seasons. Fan and
        // power-off periods exchange heat with the last ambient environment.
        State=initial with {AmbientF=direction switch {-1=>80,1=>64,_=>initial.AmbientF}};
    }

    double Gap(double value)=>direction*(control.TargetF-value);
    static double Drift(double start,double equilibrium,double seconds)=>
        start+(equilibrium-start)*(1-Math.Exp(-seconds/TimeConstant));

    // Calculate demand before the circuit is solved. Nothing here advances
    // the saved room. The supply fraction may still be zero if a breaker opens.
    public double Request(double seconds,double ripple)
    {
        double gap=Gap(State.TemperatureF);
        call=gap>0 && (State.Running || gap>=RestartGap);
        double fan=window?control.Fan switch {AirFan.Low=>31,AirFan.Medium=>42,_=>52.8}:
            control.Fan switch {AirFan.Quiet=>13,AirFan.Low=>20,AirFan.Medium=>28,AirFan.High=>38,
                AirFan.Turbo=>48,_=>Math.Clamp(16+2.5*gap,16,42)};
        if(!call)return MeanWatts=fan;

        // LG cycles a fixed compressor. The heat pump tapers toward its
        // minimum stable speed as it approaches the selected temperature.
        double strength=control.Fan switch {AirFan.Quiet=>.55,AirFan.Low=>.75,AirFan.Medium=>.9,
            AirFan.High=>1.06,AirFan.Turbo=>1.22,_=>1};
        double rate=window?1:Math.Clamp((.35+.65*gap/8)*strength,.35,1.3);
        rate*=1+ripple*(window?.005:.035);
        double compressorW=(window?WindowAir.Watts-52.8:control.Mode==AirMode.Heat?723-36:SplitAir.Watts-36)*rate;
        output=direction*(window?8000:direction==1?9400:9000)*rate;
        double equilibrium=State.AmbientF+output/Conductance;
        MeanWatts=fan+compressorW;
        predicted=Drift(State.TemperatureF,equilibrium,seconds);
        if(seconds>0 && Gap(predicted)<=0)
        {
            // Meter only the fraction of the last substep needed to hit the
            // target. For the rest of it, the indoor fan runs on its own.
            double run=TimeConstant*Math.Log((State.TemperatureF-equilibrium)/(control.TargetF-equilibrium));
            run=Math.Clamp(run,0,seconds);
            predicted=Drift(control.TargetF,State.AmbientF,seconds-run);
            call=false;
            MeanWatts=fan+compressorW*run/seconds;
        }
        // Check the circuit against the power while the compressor runs.
        // Averaging first can hide an overload just before thermostat cutout.
        return fan+compressorW;
    }

    public void Advance(double seconds)
    {
        // A transfer between battery and grid can split a continuously
        // powered tick into fractions whose sum rounds just below one.
        if(Supply>=1-1e-12)Supply=1;
        double temp=State.TemperatureF;
        bool running=false;
        if(Supply>=1 && output!=0)
        {
            temp=predicted;
            running=call;
        }
        else
        {
            // Unplugged devices, tripped circuits and exhausted batteries all
            // relax toward ambient. A battery can run dry partway through a tick.
            double activeSeconds=output==0?0:seconds*Supply;
            if(activeSeconds>0)
            {
                temp=Drift(temp,State.AmbientF+output/Conductance,activeSeconds);
                if(Gap(temp)<0)temp=control.TargetF;
            }
            temp=Drift(temp,State.AmbientF,seconds-activeSeconds);
            running=Supply>=1 && Gap(temp)>=RestartGap;
        }
        State=new(temp,State.AmbientF,running);
        Supply=0;
        output=0;
    }
}
