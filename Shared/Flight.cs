namespace SolarEditor;

static class Flight
{
    // Rotate about the eye. Local Z is forward and Y is world vertical.
    public static View Step(View view, Vector3 input, Vector2 mouse, float distance, float sensitivity)
    {
        float yaw=(view.Azimuth-mouse.X*sensitivity)%360;
        float pitch=Math.Clamp(view.Elevation+mouse.Y*sensitivity,-89.9f,89.9f);
        var back=Bearing(180-yaw)*MathF.Cos(pitch*Rad)+Up*MathF.Sin(pitch*Rad);
        var right=Vector3.Cross(Up,back).Normalized();
        var velocity=right*input.X+Up*input.Y-back*input.Z;
        if(velocity.LengthSquared()>1)velocity=velocity.Normalized();
        var eye=view.Eye+velocity*distance;
        const float focus=2;
        var target=eye-back*focus;
        return new(yaw,pitch,focus,target.X,target.Y,target.Z);
    }
}
