using System.Runtime.InteropServices;

namespace SolarEditor;

// One renderer per viewport. Store the nearest triangle and reciprocal depth,
// then shade only the visible fragments. The only native surface is the caller's.
sealed class SoftwareRenderer
{
    const int MapSize=1024;
    float[] depth=[], map=[];
    int[] hits=[];
    Vector3[] projected=[];
    Scene? shadowScene;
    int shadowVertices,shadowIndices;
    Vector3 lightX,lightY,lightOrigin,cachedSun;
    float texel;
    Vector3 eye,sun;
    float daylight,intensity,pixel;
    bool cast,darkCanvas;

    public byte[] Draw(Scene scene,Project project,int width,int height,bool shadows=true,byte[]? reuse=null,bool board=false)
    {
        if(width<=0 || height<=0)return [];
        darkCanvas=UiTheme.Dark;
        int size=checked(width*height);
        // The viewport copies pixels before it queues another frame, so it can
        // lend the same backing array for both moving and full-size frames.
        int bytes=checked(size*4);
        var image=reuse!=null && reuse.Length>=bytes?reuse:GC.AllocateUninitializedArray<byte>(bytes);
        if(depth.Length<size){depth=new float[size];hits=new int[size];}
        if(projected.Length<scene.Vertices.Count)projected=new Vector3[scene.Vertices.Count];
        var camera=project.Camera;
        var vp=camera.Matrix(width/(float)height);
        var light=project.Sun.At();
        eye=camera.Eye;
        sun=light.Sun;
        intensity=sun.Y>0?Math.Clamp(light.Dni/850,0,1.35f):0;
        daylight=Smooth(-.16f,.08f,sun.Y);
        Vector3 forward=new(vp.M14,vp.M24,vp.M34);
        Vector3 right=new(vp.M11,vp.M21,vp.M31);
        Vector3 up=new(vp.M12,vp.M22,vp.M32);
        float near=Math.Clamp(camera.Distance*.012f,.006f,5),far=Math.Max(1500,camera.Distance*5);
        Vector3 dx=right*(2f/width/right.LengthSquared()), dy=up*(-2f/height/up.LengthSquared());
        pixel=dy.Length();
        float cx=(width-1)*.5f,cy=(height-1)*.5f;
        Vector3 toX=right*(width*.5f),toY=up*(-height*.5f);
        int ground=scene.Indices.Count>=6 && scene.Vertices[scene.Indices[0]].Kind is 4 or 7 ? scene.Indices[0] : -1;
        int start=ground<0?0:6;
        bool grid=ground>=0 && scene.Vertices[ground].Kind==4;
        float floor=ground<0?0:scene.Vertices[ground].Point.Y;
        cast=shadows && intensity>0 && scene.Indices.Count>start && Shadow(scene,start);
        float background=1/far;
        Array.Fill(depth,background,0,size);

        Vector3 Local(Vector3 point)
        {
            var d=point-eye;
            return new(Vector3.Dot(d,toX),Vector3.Dot(d,toY),Vector3.Dot(d,forward));
        }
        Vector3 ProjectPoint(Vector3 q)=>new(cx+q.X/q.Z,cy+q.Y/q.Z,1/q.Z);
        var vertices=CollectionsMarshal.AsSpan(scene.Vertices);
        var indices=CollectionsMarshal.AsSpan(scene.Indices);
        for(int i=0;i<vertices.Length;i++)
        {
            var q=Local(vertices[i].Point);
            projected[i]=q.Z>=near?ProjectPoint(q):new Vector3(0,0,-1);
        }
        Span<Vector3> cut=stackalloc Vector3[4];
        for(int i=start;i+2<indices.Length;i+=3)
        {
            var a=projected[indices[i]];var b=projected[indices[i+1]];var c=projected[indices[i+2]];
            if(a.Z>0 && b.Z>0 && c.Z>0)
                Raster(a,b,c,width,height,depth,hits,i);
            else if(a.Z>0 || b.Z>0 || c.Z>0)
            {
                // Clip before perspective division. Traversing edges from the
                // outside to the inside gives adjacent faces identical cuts.
                int count=0;
                var p=Local(vertices[indices[i+2]].Point);
                for(int j=0;j<3;j++)
                {
                    var q=Local(vertices[indices[i+j]].Point);
                    if((p.Z>=near)!=(q.Z>=near))
                    {
                        var lo=p.Z<near?p:q;var hi=p.Z<near?q:p;
                        var intersection=Vector3.Lerp(lo,hi,(near-lo.Z)/(hi.Z-lo.Z));
                        intersection.Z=near;
                        cut[count++]=ProjectPoint(intersection);
                    }
                    if(q.Z>=near)cut[count++]=ProjectPoint(q);
                    p=q;
                }
                for(int j=2;j<count;j++)Raster(cut[0],cut[j-1],cut[j],width,height,depth,hits,i);
            }
        }

        Parallel.For(0,height,y=>{
            var verts=CollectionsMarshal.AsSpan(scene.Vertices);
            var faces=CollectionsMarshal.AsSpan(scene.Indices);
            var row=forward+dy*(y-cy);
            for(int x=0,k=y*width;x<width;x++,k++)
            {
                var ray=row+dx*(x-cx);
                float z=depth[k];
                float groundZ=ground>=0 && eye.Y>=0 && ray.Y<0?ray.Y/(floor-eye.Y):0;
                Vector3 rgb;
                if(groundZ>z && groundZ<=1/near)
                {
                    var p=eye+ray/groundZ;
                    rgb=new(Ground(p,pixel/groundZ,grid));
                }
                else if(z>background)
                {
                    int j=hits[k];
                    rgb=Shade(eye+ray/z,-Vector3.Normalize(ray),pixel/z,
                        in verts[faces[j]],in verts[faces[j+1]],in verts[faces[j+2]]);
                }
                else rgb=board && darkCanvas?new(.125f,.133f,.149f):new(SkyColor(Vector3.Normalize(ray)));
                int index=k*4;
                image[index]=Channel(rgb.Z);image[index+1]=Channel(rgb.Y);
                image[index+2]=Channel(rgb.X);image[index+3]=255;
            }
        });
        return image;
    }

    // Sample at integer pixel centres. A horizontal span limits the inner loop
    // even on thin rails that run diagonally across the entire viewport.
    static void Raster(Vector3 a,Vector3 b,Vector3 c,int w,int h,float[] z,int[]? owner,int id)
    {
        if(a.Y>b.Y)(a,b)=(b,a);
        if(b.Y>c.Y)(b,c)=(c,b);
        if(a.Y>b.Y)(a,b)=(b,a);
        if(c.Y<0 || a.Y>=h || Math.Max(a.X,Math.Max(b.X,c.X))<0 || Math.Min(a.X,Math.Min(b.X,c.X))>=w)return;
        var ab=b-a;var ac=c-a;var bc=c-b;
        float det=ab.X*ac.Y-ac.X*ab.Y;
        if(Math.Abs(det)<1e-8f || !float.IsFinite(det))return;
        float slope=(ab.Z*ac.Y-ac.Z*ab.Y)/det;
        float edge=ac.X/ac.Y,rise=ac.Z/ac.Y;
        float top=ab.Y>0?ab.X/ab.Y:0,bottom=bc.Y>0?bc.X/bc.Y:0;
        int end=(int)Math.Min(h-1,c.Y);
        for(int y=(int)MathF.Ceiling(Math.Max(0,a.Y));y<=end;y++)
        {
            float l=a.X+(y-a.Y)*edge;
            float r=y<b.Y || bc.Y==0?a.X+(y-a.Y)*top:b.X+(y-b.Y)*bottom;
            float left=Math.Min(l,r),right=Math.Max(l,r);
            if(right<0 || left>=w)continue;
            int first=(int)MathF.Ceiling(Math.Max(0,left)),last=(int)Math.Min(w-1,right);
            float center=a.Z+(y-a.Y)*rise;
            for(int x=first,k=y*w+first;x<=last;x++,k++)
            {
                float d=center+(x-l)*slope;
                if(d<=z[k])continue;
                z[k]=d;
                if(owner!=null)owner[k]=id;
            }
        }
    }

    bool Shadow(Scene scene,int start)
    {
        if(scene==shadowScene && cachedSun==sun && scene.Vertices.Count==shadowVertices && scene.Indices.Count==shadowIndices)
            return true;
        var vertices=CollectionsMarshal.AsSpan(scene.Vertices);
        var faces=CollectionsMarshal.AsSpan(scene.Indices);
        var x=Vector3.Normalize(Vector3.Cross(Math.Abs(sun.Y)>.98f?Vector3.UnitZ:Vector3.UnitY,sun));
        var y=Vector3.Cross(sun,x);
        Vector3 lo=new(float.PositiveInfinity),hi=new(float.NegativeInfinity);
        foreach(ref readonly var v in vertices)
        {
            if(v.Kind is 4 or 7)continue;
            lo=Vector3.Min(lo,v.Point);hi=Vector3.Max(hi,v.Point);
        }
        float span=(hi-lo).Length();
        if(!float.IsFinite(span) || span<=0)return false;
        if(map.Length==0)map=new float[MapSize*MapSize];
        Array.Fill(map,float.NegativeInfinity);
        texel=span/(MapSize-4);
        lightOrigin=(lo+hi)*.5f;
        lightX=x/texel;lightY=y/texel;
        for(int i=0;i<vertices.Length;i++)
        {
            var d=vertices[i].Point-lightOrigin;
            projected[i]=new(Vector3.Dot(d,lightX)+MapSize/2,Vector3.Dot(d,lightY)+MapSize/2,Vector3.Dot(d,sun));
        }
        for(int i=start;i+2<faces.Length;i+=3)
            Raster(projected[faces[i]],projected[faces[i+1]],projected[faces[i+2]],MapSize,MapSize,map,null,i);
        shadowScene=scene;cachedSun=sun;shadowVertices=vertices.Length;shadowIndices=faces.Length;
        return true;
    }

    float Direct(Vector3 p,Vector3 n,float cosine)
    {
        if(!cast || cosine<=0)return intensity;
        var q=p-lightOrigin+n*(texel*(.05f+1.53f*MathF.Sqrt(Math.Max(0,1-cosine*cosine))));
        float u=Vector3.Dot(q,lightX)+MapSize/2,v=Vector3.Dot(q,lightY)+MapSize/2;
        if(u<0 || v<0 || u>=MapSize-1 || v>=MapSize-1)return intensity;
        int x=(int)u,y=(int)v,k=y*MapSize+x;
        float z=Vector3.Dot(q,sun);
        float a=(map[k]>z?0:1-(u-x))+(map[k+1]>z?0:u-x);
        float b=(map[k+MapSize]>z?0:1-(u-x))+(map[k+MapSize+1]>z?0:u-x);
        return (a+(b-a)*(v-y))*intensity;
    }

    static byte Channel(float value)=>(byte)Math.Clamp(value*255+.5f,0,255);
    static float Sat(float f)=>Math.Clamp(f,0,1);
    static float Smooth(float a,float b,float v)
    {
        float t=Sat((v-a)/(b-a));
        return t*t*(3-2*t);
    }
    static float Cube(float t)=>t*t*t;
    static float Noise(float x,float y)
    {
        uint a=unchecked((uint)(int)MathF.Floor(x)*1597334677u ^ (uint)(int)MathF.Floor(y)*3812015801u);
        a=unchecked((a^(a>>16))*2246822519u);
        return (a>>16)/65535f;
    }
    static float Line(float v,float width,float footprint)
    {
        float d=Math.Abs(v-MathF.Round(v));
        float a=Math.Max(footprint,.0001f);
        return Sat(.5f+(width-d)/a)*Math.Min(1,2*width/a);
    }

    float SkyColor(Vector3 ray)
    {
        float h=MathF.Sqrt(Math.Max(ray.Y,0));
        float sky=.36f-.22f*h+daylight*(.51f-.2f*h);
        if(darkCanvas)sky=.074f+.19f*sky;
        if(sun.Y<=0 || ray.Y<=0)return sky;
        float dist=Vector3.Distance(ray,sun);
        if(dist>.55f)return sky;
        float edge=Math.Max(.0003f,pixel*.7f);
        float halo=.21f*MathF.Exp(-dist*12)+.13f*MathF.Exp(-dist*65);
        sky=Math.Min(.945f,sky+halo*Math.Min(1,intensity));
        return 1+(sky-1)*Smooth(.00465f-edge,.00465f+edge,dist);
    }

    float Ground(Vector3 p,float footprint,bool grid)
    {
        float distance=Vector3.Distance(eye,p);
        float horizon=.36f+.51f*daylight;
        if(darkCanvas)horizon=.074f+.19f*horizon;
        if(distance>230)return horizon;
        float beam=Math.Max(sun.Y,0)*Direct(p,Vector3.UnitY,sun.Y);
        float value=darkCanvas?.09f+.056f*daylight+.1f*beam:.34f+.29f*daylight+.29f*beam;
        if(grid && distance<60)
        {
            float f=footprint*Math.Clamp(distance/Math.Max(.01f,eye.Y),1,5);
            value+=(darkCanvas?.105f:-.125f)*Math.Max(Line(p.X,.008f,f),Line(p.Z,.008f,f))*(1-Smooth(15,60,distance));
        }
        return value+(horizon-value)*Smooth(45,230,distance);
    }

    static readonly Vector3 key=Vector3.Normalize(new(-.44f,.77f,.48f));
    static readonly Vector3 fill=Vector3.Normalize(new(.75f,.19f,-.58f));
    static readonly Vector3 luma=new(.299f,.587f,.114f);
    Vector3 Shade(Vector3 p,Vector3 v,float footprint,in Vertex a,in Vertex b,in Vertex c)
    {
        int kind=(int)a.Kind;
        if(kind==12 && darkCanvas)return new(.98f);
        bool cells=kind is 1 or 2;
        var normal=a.Normal;
        var color=a.Color;
        Vector2 uv=default;
        float du=0,dv=0;
        if(cells || a.Normal!=b.Normal || a.Normal!=c.Normal || a.Color!=b.Color || a.Color!=c.Color)
        {
            // Recover barycentrics at the 3D hit, also for triangles clipped
            // against the camera. This keeps cell patterns perspective correct.
            var u=b.Point-a.Point;var w=c.Point-a.Point;
            var perpendicular=Vector3.Cross(u,w);
            float sq=perpendicular.LengthSquared();
            if(sq>1e-25f)
            {
                var gu=Vector3.Cross(w,perpendicular)/sq;
                var gw=Vector3.Cross(perpendicular,u)/sq;
                float s=Vector3.Dot(gu,p-a.Point),t=Vector3.Dot(gw,p-a.Point);
                normal+=(b.Normal-a.Normal)*s+(c.Normal-a.Normal)*t;
                color+=(b.Color-a.Color)*s+(c.Color-a.Color)*t;
                if(cells)
                {
                    var f=b.UV-a.UV;var g=c.UV-a.UV;
                    uv=a.UV+f*s+g*t;
                    float size=footprint/Math.Max(.1f,Math.Abs(Vector3.Dot(a.Normal,v)));
                    du=size*(gu*f.X+gw*g.X).Length();dv=size*(gu*f.Y+gw*g.Y).Length();
                    if(kind==2){uv=new(uv.Y,uv.X);(du,dv)=(dv,du);}
                }
            }
        }
        var n=normal.LengthSquared()>1e-14f?Vector3.Normalize(normal):Vector3.UnitY;
        float cosine=Sat(Vector3.Dot(n,sun)),direct=Direct(p,n,cosine),beam=cosine*direct;
        float facing=Sat(Vector3.Dot(n,v));
        var r=Vector3.Reflect(-v,n);
        float highlight=Sat(Vector3.Dot(r,sun));
        if(cells)
        {
            float x=uv.X*6,y=uv.Y*20;
            float seam=Math.Max(Line(x,.007f,du*6),Line(y,.014f,dv*20));
            seam=Math.Max(seam,Line(uv.Y*2,.003f,dv*2));
            float cut=1-Math.Abs(x-MathF.Round(x))-Math.Abs(y-MathF.Round(y));
            float bus=Line(x*5,.024f,du*30);
            float cloud=.52f+.25f*MathF.Sin(r.X*8+r.Y*5)+.22f*MathF.Sin(r.Z*6-r.X*4);
            float glare=highlight>.94f?MathF.Pow(highlight,240)*direct:0;
            float value=.081f+.024f*Noise(x,y)+.035f*bus+.55f*seam+.2f*Smooth(.91f,.965f,cut);
            value+=.85f*(.06f*cloud+.19f*Cube(1-facing)+.4f*glare);
            return new(value*(.39f+.35f*daylight+.34f*beam));
        }
        if(kind is >=8 and <=11)
        {
            bool rubber=kind>=10;
            float gloss=kind==9?60:rubber?14:30;
            float lit=.63f+.28f*Sat(Vector3.Dot(n,key))+.19f*Sat(Vector3.Dot(n,fill))+.24f*beam+.26f*facing;
            float reflection=.72f*MathF.Pow(Sat(Vector3.Dot(r,key)),gloss)+.39f*MathF.Pow(Sat(Vector3.Dot(r,fill)),gloss*.4f);
            reflection+=.45f*MathF.Pow(Sat(1-Math.Abs(r.Y-.58f)),rubber?5:12)+.41f*Cube(1-facing);
            float spec=(kind==9?.91f:rubber?.25f:.49f)*Math.Clamp(color.X*7,.08f,1);
            var surface=color*lit+new Vector3(reflection*spec);
            return kind==11?surface:new Vector3(Vector3.Dot(surface,luma));
        }
        float gray=Vector3.Dot(color,luma);
        if(kind is 5 or 6)
        {
            float y=p.Z*4.8f,x=p.X*2.6f+((int)MathF.Floor(y)&1)*.5f;
            float size=footprint/Math.Max(.15f,facing);
            gray*=.88f+.15f*Noise(x,y)-.24f*Line(y,.032f,size*4.8f)-.1f*Line(x,.015f,size*2.6f);
            if(kind==6)gray*=.92f+.11f*MathF.Sin(MathF.Tau*x);
        }
        float ambient=(.68f+.105f*n.Y+.038f*n.X-.045f*n.Z)*(.58f+.42f*daylight);
        gray*=ambient+.42f*beam;
        if(highlight>.86f)gray+=.09f*beam*MathF.Pow(highlight,80);
        gray+=.019f*(Noise((p.X+p.Y)*220,(p.Z+p.Y)*220)-.5f);
        return new(gray);
    }
}

