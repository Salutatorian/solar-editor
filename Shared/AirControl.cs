namespace SolarEditor;

enum AirMode { Cool, Fan, Heat }
enum AirFan { Auto, Low, Medium, High, Quiet, Turbo }
enum AirAction { Colder, Warmer, Mode, Fan, RoomDown, RoomUp, Reset }

record AirControl(int TargetF=72, AirMode Mode=AirMode.Cool, AirFan Fan=AirFan.Auto, int? RoomF=null)
{
    static readonly AirControl Default=new();
    public static bool Supports(BoardPart part)=>part.Model is WindowAir.Id or SplitAir.Id;
    public static AirControl For(BoardPart part)=>part.Climate??Default;
    public static int Minimum(BoardPart part)=>part.Model==WindowAir.Id?60:61;
    public const int Maximum=86;
    // Each mode starts with a representative room condition. A user override
    // is retained across modes, including when the target is already satisfied.
    public int Room()=>RoomF??(Mode==AirMode.Heat?64:80);
    public int Delta()=>Mode switch{AirMode.Cool=>Room()-TargetF,AirMode.Heat=>TargetF-Room(),_=>0};
    public bool Valid(BoardPart part)=>Supports(part) && TargetF>=Minimum(part) && TargetF<=Maximum &&
        RoomF is not (<45 or >105) && Enum.IsDefined(Fan) && Enum.IsDefined(Mode) &&
        (part.Model==SplitAir.Id || (Mode!=AirMode.Heat && Fan is not (AirFan.Quiet or AirFan.Turbo)));

    public string FanName(BoardPart part)=>part.Model==WindowAir.Id && Fan==AirFan.Auto?"High":Fan.ToString();
    public AirControl Next(BoardPart part, AirAction action)
    {
        bool split=part.Model==SplitAir.Id;
        return action switch
        {
            AirAction.Colder when Mode!=AirMode.Fan=>this with {TargetF=Math.Max(Minimum(part),TargetF-1)},
            AirAction.Warmer when Mode!=AirMode.Fan=>this with {TargetF=Math.Min(Maximum,TargetF+1)},
            AirAction.Mode=>this with {Mode=Mode switch {
                AirMode.Cool=>AirMode.Fan,AirMode.Fan when split=>AirMode.Heat,_=>AirMode.Cool}},
            AirAction.Fan=>this with {Fan=Fan switch {
                AirFan.Auto when split=>AirFan.Quiet,AirFan.Low=>AirFan.Medium,
                AirFan.Medium=>AirFan.High,AirFan.High when split=>AirFan.Turbo,
                AirFan.Turbo=>AirFan.Auto,_=>AirFan.Low}},
            AirAction.RoomDown=>this with {RoomF=Math.Max(45,Room()-1)},
            AirAction.RoomUp=>this with {RoomF=Math.Min(105,Room()+1)},
            AirAction.Reset=>Default,
            _=>this
        };
    }
}

sealed partial class BoardSession
{
    public bool ChangeAir(int id,AirAction key)
    {
        var part=Board.Part(id);
        if(!AirControl.Supports(part))return false;
        var prior=AirControl.For(part);
        var next=prior.Next(part,key);
        if(prior==next)return false;
        return Commit(Board.Replace(part with {Climate=next==new AirControl()?null:next}));
    }
}

// Equivalent steady room tests. Setpoint error controls the duty of a fixed-speed
// compressor or the input of a variable-speed heat pump. See APPLIANCES.md.
readonly record struct AirDemand(bool Window,double FanW,double RatedW,double Effort)
{
    public static AirDemand For(BoardPart part)
    {
        var c=AirControl.For(part);
        bool window=part.Model==WindowAir.Id;
        double watts=window?WindowAir.Watts:c.Mode==AirMode.Heat?723:SplitAir.Watts;
        double effort=Math.Max(0,c.Delta()/8d);
        double fan=window?c.Fan switch {AirFan.Low=>31,AirFan.Medium=>42,_=>52.8}:
            c.Fan switch {AirFan.Quiet=>13,AirFan.Low=>20,AirFan.Medium=>28,AirFan.High=>38,
                AirFan.Turbo=>48,_=>Math.Clamp(16+20*effort,16,42)};
        // Fan speeds are estimates. Keep the original rated input at the
        // default setpoint. Fan-only never energizes an outdoor unit.
        if(window)return new(true,fan,watts+fan-52.8,Math.Min(1/.7,effort));
        double strength=c.Fan switch {AirFan.Quiet=>.55,AirFan.Low=>.75,AirFan.Medium=>.9,
            AirFan.High=>1.06,AirFan.Turbo=>1.22,_=>1};
        return new(false,fan,watts,Math.Min(1.3,effort*strength));
    }
    public double Duty=>Math.Min(1,.7*Effort);
    public double Fixed=>FanW+(RatedW-FanW)*(Window?Math.Min(1,Effort):Effort);
    public double Average=>Window?FanW+(RatedW*.995-FanW)*Duty:Math.Max(FanW,RatedW*.72*Effort);
}
