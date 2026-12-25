namespace SolarEditor;

enum AirMode { Cool, Fan, Heat }
enum AirFan { Auto, Low, Medium, High, Quiet, Turbo }
enum AirAction { Colder, Warmer, Mode, Fan, RoomDown, RoomUp, Reset, Cool, Heat, FanOnly }

record AirControl(int TargetF=72, AirMode Mode=AirMode.Cool, AirFan Fan=AirFan.Auto, int? RoomF=null)
{
    static readonly AirControl Default=new();
    public static bool Supports(BoardPart part)=>part.Model is WindowAir.Id or SplitAir.Id;
    public static AirControl For(BoardPart part)=>part.Climate??Default;
    public static int Minimum(BoardPart part)=>part.Model==WindowAir.Id?60:61;
    public const int Maximum=86;
    // RoomF is the initial reading in older projects. Once the clock runs,
    // the fractional reading and thermostat live in the energy snapshot.
    public int Room()=>RoomF??(Mode==AirMode.Heat?64:80);
    public bool Valid(BoardPart part)=>Supports(part) && TargetF>=Minimum(part) && TargetF<=Maximum &&
        RoomF is not (<45 or >105) && Enum.IsDefined(Fan) && Enum.IsDefined(Mode) &&
        (part.Model==SplitAir.Id || (Mode!=AirMode.Heat && Fan is not (AirFan.Quiet or AirFan.Turbo)));

    public string FanName(BoardPart part)=>part.Model==WindowAir.Id && Fan==AirFan.Auto?"High":Fan.ToString();
    public AirControl Next(BoardPart part, AirAction action)
    {
        bool split=part.Model==SplitAir.Id;
        return action switch
        {
            AirAction.Cool=>this with {Mode=AirMode.Cool},
            AirAction.Heat when split=>this with {Mode=AirMode.Heat},
            AirAction.FanOnly=>this with {Mode=AirMode.Fan},
            AirAction.Colder when Mode!=AirMode.Fan=>this with {TargetF=Math.Max(Minimum(part),TargetF-1)},
            AirAction.Warmer when Mode!=AirMode.Fan=>this with {TargetF=Math.Min(Maximum,TargetF+1)},
            AirAction.Mode=>this with {Mode=Mode switch {
                AirMode.Cool=>AirMode.Fan,AirMode.Fan when split=>AirMode.Heat,_=>AirMode.Cool}},
            AirAction.Fan=>this with {Fan=Fan switch {
                AirFan.Auto when split=>AirFan.Quiet,AirFan.Low=>AirFan.Medium,
                AirFan.Medium=>AirFan.High,AirFan.High when split=>AirFan.Turbo,
                AirFan.Turbo=>AirFan.Auto,_=>AirFan.Low}},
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
        var energy=Board.Energy;
        var room=energy?.Room(part)??RoomState.Initial(part);
        if(key is AirAction.RoomDown or AirAction.RoomUp)
        {
            double f=Math.Clamp(room.TemperatureF+(key==AirAction.RoomUp?1:-1),45,105);
            if(f==room.TemperatureF)return false;
            room=room with {TemperatureF=f};
            next=prior with {RoomF=(int)Math.Round(f)};
        }
        else if(key==AirAction.Reset)
        {
            if(energy?.Rooms?.ContainsKey(id)==true)
            {
                var remaining=energy.Rooms.Where(entry=>entry.Key!=id).ToDictionary();
                energy=energy with {Rooms=remaining.Count==0?null:remaining};
            }
            else if(part.Climate==null)return false;
        }
        else if(next==prior)return false;

        // A mode change switches the test environment without teleporting the
        // air to the new ambient. Reset alone requests a fresh room.
        if(key!=AirAction.Reset && (next.Mode!=prior.Mode || key is AirAction.RoomDown or AirAction.RoomUp))
        {
            energy??=new EnergyState(0,[]);
            var rooms=energy.Rooms==null?new Dictionary<int,RoomState>():new(energy.Rooms);
            rooms[id]=room with {Running=room.Running && next.Mode==prior.Mode};
            energy=energy with {Rooms=rooms};
        }
        return Commit(Board.Replace(part with {Climate=next==new AirControl()?null:next}) with {Energy=energy});
    }
}
