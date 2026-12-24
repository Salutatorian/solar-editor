using System.Collections.Concurrent;

namespace SolarEditor;

// The model key is the persisted size in mm, independent of display units and culture.
static class Wireways
{
    const string Reference="https://www.nvent.com/sites/default/files/acquiadam/assets/Spec-00136.pdf#page=3";
    static readonly ConcurrentDictionary<string,DeviceSpec> cache=new(StringComparer.Ordinal);
    public static string Key(bool vertical,float widthMm,float depthMm,float lengthMm)
    {
        if(!(widthMm is >=20 and <=600 && depthMm is >=20 and <=600 && lengthMm is >=50 and <=5000))
            throw new ArgumentException("Wireway width and depth must be 20–600 mm and length 50–5000 mm.");
        return FormattableString.Invariant($"way:{(vertical?'V':'H')}:{widthMm:R}:{depthMm:R}:{lengthMm:R}");
    }

    public static DeviceSpec Spec(string key)=>cache.GetOrAdd(key,Parse);

    static DeviceSpec Parse(string key)
    {
        static bool Size(string s,float low,float high,out float mm)=>
            float.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out mm) && mm>=low && mm<=high;
        var fields=key.Split(':');
        if(fields.Length!=5 || fields[0]!="way" || fields[1] is not ("V" or "H") ||
           !Size(fields[2],20,600,out float width) || !Size(fields[3],20,600,out float depth) ||
           !Size(fields[4],50,5000,out float length))
            throw new InvalidDataException("Invalid wireway orientation or dimensions.");
        bool vertical=fields[1]=="V";
        return new(key,DeviceKind.Feed,"Generic",vertical?"Vertical wireway":"Horizontal wireway",
            vertical?width:length,vertical?length:width,depth,"wireway",[],
            FormattableString.Invariant($"{width} × {depth} mm section · {length} mm long · removable cover"),
            Reference,"Open ends for cable routing. Custom dimensions. Fold and fastener details follow the nVent HOFFMAN flat-cover style. No fill or enclosure rating.",true);
    }

    public static (Vector3 A,Vector3 B) Ends(BoardPart part)
    {
        var spec=Spec(part.Model);
        var center=new Vector3(part.X,part.Y,spec.DepthMm*.0005f);
        var half=part.Model[4]=='V'?Vector3.UnitY*(spec.HeightMm*.0005f):Vector3.UnitX*(spec.WidthMm*.0005f);
        return (center-half,center+half);
    }
}

partial class Scene
{
    public void DrawWireway(BoardPart p)
    {
        var spec=Wireways.Spec(p.Model);
        bool vertical=p.Model[4]=='V';
        Vector3 along=vertical?Vector3.UnitY:Vector3.UnitX;
        Vector3 across=vertical?-Vector3.UnitX:Vector3.UnitY;
        var z=Vector3.UnitZ;
        var basePoint=new Vector3(p.X,p.Y,0);
        float length=(vertical?spec.HeightMm:spec.WidthMm)*.001f;
        float width=(vertical?spec.WidthMm:spec.HeightMm)*.001f;
        float depth=spec.DepthMm*.001f;
        float half=width*.5f;
        float gauge=Math.Clamp(Math.Min(width,depth)*.032f,.0008f,.0018f);
        float bend=gauge*1.7f;
        float flange=Math.Min(width*.18f,.014f);
        float fastener=Math.Min(.0038f,flange*.32f);
        float coverTop=depth-fastener*.56f;
        float rim=coverTop-gauge;
        Vector3 At(float x,float y,float h)=>basePoint+along*x+across*y+z*h;

        // Sweep both skins of a bent sheet together. Each end shows the cut edge
        // of the metal only, leaving an unobstructed passage through the middle.
        Vector3 run=along*(length*.5f);
        Vector3 outer=default,inner=default;
        bool started=false;
        void Fold(float lateral,float h,Vector3 outward)
        {
            var a=At(0,lateral,h);
            var b=a-gauge*outward;
            if(started)
            {
                var n=Vector3.Normalize(Vector3.Cross(a-outer,along));
                Quad(outer-run,a-run,a+run,outer+run,n,new(.68f));
                Quad(inner+run,b+run,b-run,inner-run,-n,new(.49f));
                Quad(outer+run,a+run,b+run,inner+run,along,new(.84f));
                Quad(outer-run,inner-run,b-run,a-run,-along,new(.84f));
            }
            else Quad(a-run,a+run,b+run,b-run,across,new(.38f));
            outer=a;inner=b;started=true;
        }
        Fold(-half+flange,rim,z);
        for(int corner=0;corner<4;corner++)
        {
            float y=corner<2?-half+bend:half-bend;
            float h=corner is 0 or 3?rim-bend:bend+.00005f;
            for(int i=0;i<=4;i++)
            {
                var (s,c)=MathF.SinCos((1+corner+i*.25f)*MathF.PI*.5f);
                Fold(y+c*bend,h+s*bend,c*across+s*z);
            }
        }
        Fold(half-flange,rim,z);
        Quad(outer-run,inner-run,inner+run,outer+run,-across,new(.38f));

        // The flat cover stops just short of the returns. The dark line between
        // the two panels stays visible when adjacent sections are butted up.
        if(!p.Open)
        {
            Box(At(0,0,rim+gauge*.5f),along,across,z,length-.001f,width-bend*1.35f,gauge,new(.81f));
            foreach(int sign in new[]{-1,1})
                Box(At(0,sign*(half-bend*.76f),coverTop+.00007f),along,across,z,
                    length-.001f,gauge*.35f,.00014f,new(.40f));
        }
        // Short sections get a fastener at each end. On long runs distribute
        // intermediate pairs uniformly. Open flanges show recessed screw seats.
        float inset=Math.Min(.034f,length*.25f);
        int intervals=Math.Max(1,(int)MathF.Ceiling((length-2*inset)/.45f));
        for(int i=0;i<=intervals;i++)
        {
            float x=(length-2*inset)*((float)i/intervals-.5f);
            foreach(int sign in new[]{-1,1})
            {
                float y=sign*(half-flange*.49f);
                var seat=At(x,y,p.Open?rim:coverTop);
                float r=fastener;
                if(p.Open)
                {
                    Beam(seat,seat+z*.00014f,r*.78f,new(.85f),12);
                    Beam(seat+z*.00014f,seat+z*.00026f,r*.56f,new(.12f),12);
                    continue;
                }
                // Keyhole slot, retaining washer and slotted hex head.
                var slot=seat+along*(2.05f*r);
                Beam(slot,slot+z*.00012f,r*1.03f,new(.33f),12);
                Box(seat+along*r+z*.00008f,along,across,z,r*2,r,.00016f,new(.33f));
                Beam(seat,seat+z*(r*.13f),r*1.13f,new(.47f),12);
                Beam(seat+z*(r*.13f),seat+z*(r*.51f),r*.88f,new(.91f),6);
                Box(seat+z*(r*.535f),along,across,z,r*1.24f,r*.22f,r*.05f,new(.18f));
            }
        }
    }
}
