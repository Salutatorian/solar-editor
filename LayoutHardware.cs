namespace SolarEditor;

partial class Scene
{
    // Rail and frame contacts in the real layout use the module-local coordinate system.
    void LayoutRail(Face f,float left,float right,float row,Vector3 finish)
    {
        float x=(right+left)/2,w=right-left;
        Block(f,x,row,-.072f,w,.045f,.024f,finish);
        for(int i=0;i<2;i++)
        {
            Block(f,x,row+Sign(i)*.0205f,-.052f,w,.004f,.016f,finish);
            Block(f,x,row+Sign(i)*.01425f,-.046f,w,.0165f,.004f,finish);
        }
    }
    internal void LayoutClamp(ClampSite s,bool seated,ClampSystem? system,FrameContact grip)
    {
        var f=s.Plane;
        // Both loose and tightened jaws bear on the rim. Tightening lowers
        // the bolt head. It does not drive the plate through the panel.
        float x=s.X,y=s.Y,z=grip.Surface;
        if(system is ClampSystem.FrameBolt or ClampSystem.Tray)
        {
            float end=seated?-.082f:-.098f;
            Beam(f.Point(x,y,end),f.Point(x,y,-.037f),.004f,Trim,10);
            Beam(f.Point(x,y,end),f.Point(x,y,end-.002f),.012f,Trim,16);
            Beam(f.Point(x,y,end-.002f),f.Point(x,y,end-.008f),.0085f,Metal,6);
            if(system==ClampSystem.Tray)Block(f,x,y,-.087f,.06f,.035f,.008f,Metal);
            return;
        }
        float lap=system==ClampSystem.Pedestal?.016f:.014f;
        float mid=s.Gap*.5f;
        float left=(grip.Left?grip.LeftGap:s.Key.Mid?mid:ClampLayout.EndOffset)+lap;
        float right=(grip.Right?grip.RightGap:s.Key.Mid?mid:ClampLayout.EndOffset)+lap;
        if(!s.Key.Mid)
        {
            if(s.Key.Edge>0)right=.009f;
            else left=.009f;
        }
        float width=left+right,center=x+(right-left)*.5f;
        // Nut underneath the lips, bolt through the open channel.
        if(system is ClampSystem.XR or ClampSystem.SeamRail)
            Block(f,x,y,-.052f,.012f,.031f,.008f,Trim);
        else Block(f,x,y,-.052f,.022f,.024f,.008f,Trim);
        float head=grip.BoltBase(seated);
        Beam(f.Point(x,y,-.057f),f.Point(x,y,head),.0035f,Trim,10);
        float radius=Math.Min(.0065f,Math.Min(grip.LeftGap,grip.RightGap)-.001f);
        Vector3 Coil(float t)=>f.Point(x+radius*MathF.Cos(t*8*MathF.PI),y+radius*MathF.Sin(t*8*MathF.PI),-.044f+t*(z+.044f));
        var a=Coil(0);
        for(int j=1;j<=40;j++)
        {
            var b=Coil(j/40f);
            Beam(a,b,.00085f,Metal,5);a=b;
        }
        var length=system switch {ClampSystem.Mini=>.036f,ClampSystem.RoofTrac=>.052f,ClampSystem.SunGold=>.05f,_=>.045f};
        Block(f,center,y,z+.004f,width,length,.008f,Metal);
        if(system is ClampSystem.Mini or ClampSystem.RoofTrac or ClampSystem.SunGold)
            for(int i=0;i<2;i++)Block(f,center+Sign(i)*(width/2-.003f),y,z+.009f,.005f,length,.003f,Trim);
        if(!s.Key.Mid)
            Block(f,x+s.Key.Edge*.007f,y,(z+ClampRun.Top)/2,.004f,length,z-ClampRun.Top,Metal);
        Beam(f.Point(x,y,z+.008f),f.Point(x,y,z+.010f),.011f,Trim,16);
        Beam(f.Point(x,y,head),f.Point(x,y,head+.007f),.007f,Metal,12);
        Beam(f.Point(x,y,head+.007f),f.Point(x,y,head+.0073f),.004f,Black,6);
    }
}
