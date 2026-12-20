namespace SolarEditor;

static class Cad
{
    public static View Orbit(View view,Vector2 delta,float sensitivity) => view with {
        Azimuth=(view.Azimuth-delta.X*.25f*sensitivity)%360f,
        Elevation=Math.Clamp(view.Elevation+delta.Y*.25f*sensitivity,-89.95f,89.95f)
    };

    public static View Pan(View view,Vector2 delta,float viewportHeight,float sensitivity)
    {
        var back=(view.Eye-view.Target).Normalized();
        var right=Vector3.Cross(Up,back).Normalized();
        var vertical=Vector3.Cross(back,right);
        float units=2*view.Distance*MathF.Tan(17*Rad)/Math.Max(1,viewportHeight);
        var p=view.Target+(vertical*delta.Y-right*delta.X)*(units*sensitivity);
        return view with {X=p.X,Y=p.Y,Z=p.Z};
    }

    public static View Zoom(View view,float wheelSteps,float sensitivity) => view with {
        Distance=Math.Clamp(view.Distance*MathF.Pow(1.16f,-wheelSteps*sensitivity),.25f,5000f)
    };
}
