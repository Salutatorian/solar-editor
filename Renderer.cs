using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.Common;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;

namespace SolarEditor;

// One hidden desktop OpenGL context. Only redraw when the scene or camera changes.
sealed class Renderer : IDisposable
{
    readonly NativeWindow window;
    readonly int vao, vbo, ebo, shader, resolve, sky;
    int count,boardMaterial,boardResolve;
    // Keep interactive and supersampled render targets independent. Crossing
    // between a drag and its final view should never reallocate the large buffers.
    sealed class Target
    {
        public readonly int Scene=GL.GenFramebuffer(), Color=GL.GenTexture(), Depth=GL.GenTexture();
        public int Image, FinalColor;
        public WriteableBitmap? Bitmap;
        public WriteableBitmap Prepare(int w,int h,int scale)
        {
            if(Bitmap?.PixelWidth==w && Bitmap.PixelHeight==h)return Bitmap;
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,Scene);
            Attach(Color,w*scale,h*scale);Attach(Depth,w*scale,h*scale,true);Check();
            if(scale==2)
            {
                if(Image==0){Image=GL.GenFramebuffer();FinalColor=GL.GenTexture();}
                GL.BindFramebuffer(FramebufferTarget.Framebuffer,Image);
                Attach(FinalColor,w,h);Check();
            }
            return Bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
        }
    }
    Target? interactive, refined;
    const int ShadowSize = 2048;
    int shadowBuffer, shadowTexture, shadowProgram, groundIndices;
    Vector3 casterCenter, cachedSun;
    float casterRadius;
    Matrix4x4 sunMatrix;

    Renderer? inset, resting, held;
    // The site stays on the GPU while the small lead being dragged changes.
    public void WiringLayer(Scene? mesh,bool live)
    {
        if(!live)cachedSun=Vector3.Zero;
        ref var pass=ref (live ? ref held : ref resting);
        if(mesh==null || mesh.Indices.Count==0){if(pass!=null)pass.count=0;return;}
        pass??=new Renderer(this);
        pass.Upload(mesh);
    }
    void DrawWiring()
    {
        if(count==0)return;
        GL.BindVertexArray(vao);
        GL.DrawElements(PrimitiveType.Triangles,count,DrawElementsType.UnsignedInt,IntPtr.Zero);
    }
    Scene? insetMesh;
    readonly Project partScene=new();
    public Renderer():this(null) { }
    Renderer(Renderer? owner)
    {
        window=owner?.window??new NativeWindow(new NativeWindowSettings { StartVisible=false, StartFocused=false, ClientSize=new(8,8),
            APIVersion=new(3,3), Profile=ContextProfile.Core, Title="SolarEditor render context" });
        window.MakeCurrent();
        vao=GL.GenVertexArray(); GL.BindVertexArray(vao);
        vbo=GL.GenBuffer(); ebo=GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);
        int offset=0;
        int[] sizes=[3,3,3,2,1];
        for(int i=0;i<sizes.Length;i++)
        {
            GL.EnableVertexAttribArray(i);
            GL.VertexAttribPointer(i,sizes[i],VertexAttribPointerType.Float,false,48,offset);
            offset+=sizes[i]*4;
        }
        shader=owner?.shader??ProgramFor(VertexSource,Fragment);
        resolve=owner?.resolve??ProgramFor(FlatVertex,Composite);
        sky=owner?.sky??ProgramFor(FlatVertex,SkyFragment);
    }
    static void Check()
    {
        var status=GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if(status!=FramebufferErrorCode.FramebufferComplete) throw new InvalidOperationException(status.ToString());
    }
    static int ProgramFor(string vertex,string fragment)
    {
        int program=GL.CreateProgram();
        void Compile(ShaderType type,string source)
        {
            int id=GL.CreateShader(type);
            GL.ShaderSource(id,source);
            GL.CompileShader(id);
            GL.GetShader(id,ShaderParameter.CompileStatus,out var ok);
            if(ok==0)throw new InvalidOperationException(GL.GetShaderInfoLog(id));
            GL.AttachShader(program,id);
            GL.DeleteShader(id);
        }
        Compile(ShaderType.VertexShader,vertex);
        Compile(ShaderType.FragmentShader,fragment);
        GL.LinkProgram(program);
        GL.GetProgram(program,GetProgramParameterName.LinkStatus,out int linked);
        if(linked==0)throw new InvalidOperationException(GL.GetProgramInfoLog(program));
        return program;
    }
    static void Attach(int texture,int w,int h,bool depth=false)
    {
        GL.BindTexture(TextureTarget.Texture2D,texture);
        GL.TexImage2D(TextureTarget.Texture2D,0,depth?PixelInternalFormat.DepthComponent24:PixelInternalFormat.Rgba8,
            w,h,0,depth?OpenTK.Graphics.OpenGL4.PixelFormat.DepthComponent:OpenTK.Graphics.OpenGL4.PixelFormat.Rgba,
            depth?PixelType.Float:PixelType.UnsignedByte,IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapS,(int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapT,(int)TextureWrapMode.ClampToEdge);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer,depth?FramebufferAttachment.DepthAttachment:FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D,texture,0);
    }
    public unsafe void Upload(Scene mesh)
    {
        window.MakeCurrent();
        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);
        count=mesh.Indices.Count;
        groundIndices=count>=6 && mesh.Vertices[mesh.Indices[0]].Kind is 4 or 7 ? 6 : 0;
        // The 6 km reference plane receives shadows, but must not set their resolution.
        Vector3 min=new(float.PositiveInfinity), max=new(float.NegativeInfinity);
        foreach(ref readonly var vertex in CollectionsMarshal.AsSpan(mesh.Vertices))
        {
            if(vertex.Kind is 4 or 7) continue;
            min=Vector3.Min(min,vertex.Point);
            max=Vector3.Max(max,vertex.Point);
        }
        casterCenter=count>groundIndices ? (min+max)*.5f : Vector3.Zero;
        casterRadius=count>groundIndices ? Math.Max(.05f,(max-min).Length()*.51f) : 0;
        cachedSun=Vector3.Zero;
        fixed(Vertex* v=CollectionsMarshal.AsSpan(mesh.Vertices))
            GL.BufferData(BufferTarget.ArrayBuffer,mesh.Vertices.Count*sizeof(Vertex),(IntPtr)v,BufferUsageHint.StaticDraw);
        fixed(int* e=CollectionsMarshal.AsSpan(mesh.Indices))
            GL.BufferData(BufferTarget.ElementArrayBuffer,count*4,(IntPtr)e,BufferUsageHint.StaticDraw);
    }
    static unsafe void Matrix(int program,string key,Matrix4x4 m) =>
        GL.UniformMatrix4(GL.GetUniformLocation(program,key),1,false,(float*)&m);
    static void Vec(int program,string key,Vector3 v) => GL.Uniform3(GL.GetUniformLocation(program,key),v.X,v.Y,v.Z);
    static void Texture(int program,int unit,string name,int handle)
    {
        GL.ActiveTexture(TextureUnit.Texture0+unit);
        GL.BindTexture(TextureTarget.Texture2D,handle);
        GL.Uniform1(GL.GetUniformLocation(program,name),unit);
    }
    void UpdateShadowMap(Vector3 sun,bool board)
    {
        if(cachedSun==sun) return;
        if(shadowBuffer==0)
        {
            // Selection corners belong to the overlay. Keep them out of the board's depth map.
            shadowProgram=ProgramFor(VertexSource,board?
                "#version 330 core\nflat in int K;void main(){if(K==12)discard;}":
                "#version 330 core\nvoid main(){}");
            shadowBuffer=GL.GenFramebuffer();
            shadowTexture=GL.GenTexture();
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,shadowBuffer);
            GL.DrawBuffer(DrawBufferMode.None);
            GL.ReadBuffer(ReadBufferMode.None);
            Attach(shadowTexture,ShadowSize,ShadowSize,true);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureCompareMode,(int)TextureCompareMode.CompareRefToTexture);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureCompareFunc,(int)DepthFunction.Lequal);
            Check();
        }
        var up=Math.Abs(sun.Y)>.98f ? Vector3.UnitZ : Vector3.UnitY;
        float span=casterRadius*2;
        var eye=casterCenter+sun*(casterRadius+.01f);
        sunMatrix=Matrix4x4.CreateLookAt(eye,casterCenter,up) *
                  Matrix4x4.CreateOrthographic(span,span,.01f,span+.01f);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,shadowBuffer);
        GL.Viewport(0,0,ShadowSize,ShadowSize);
        GL.Clear(ClearBufferMask.DepthBufferBit);
        GL.UseProgram(shadowProgram);
        Matrix(shadowProgram,"vp",sunMatrix);
        GL.DrawElements(PrimitiveType.Triangles,count-groundIndices,DrawElementsType.UnsignedInt,
            (IntPtr)(groundIndices*sizeof(int)));
        resting?.DrawWiring();
        if(board)held?.DrawWiring();
        GL.BindVertexArray(vao);
        cachedSun=sun;
    }

    public WriteableBitmap Draw(Project p,int w,int h,bool quality,bool shadows=true,bool studio=false) =>
        DrawFrame(p,w,h,quality,shadows,studio,false);

    WriteableBitmap DrawFrame(Project p,int w,int h,bool quality,bool shadows,bool studio,bool board)
    {
        window.MakeCurrent();
        GL.BindVertexArray(vao);
        int scale=quality && (long)w*h<3500000?2:1;
        int sw=w*scale,sh=h*scale;
        var target=scale==2 ? refined??=new Target() : interactive??=new Target();
        var bitmap=target.Prepare(w,h,scale);
        Render(p,w,h,scale,sw,sh,shadows,studio,board,target);
        bitmap.Lock();
        try
        {
            GL.ReadPixels(0,0,w,h,OpenTK.Graphics.OpenGL4.PixelFormat.Bgra,PixelType.UnsignedByte,bitmap.BackBuffer);
            bitmap.AddDirtyRect(new(0,0,w,h));
        }
        finally {bitmap.Unlock();}
        return bitmap;
    }
    void Render(Project p,int w,int h,int scale,int sw,int sh,bool shadows,bool studio,bool board,Target target)
    {
        var view=p.Camera;
        var light=p.Sun.At();
        var sun=board ? Vector3.Normalize(new Vector3(-.25f,.39f,1)) : studio ? Vector3.Normalize(new Vector3(-.41f,.74f,.53f)) : light.Sun;
        float strength=studio ? 1 : sun.Y>0 ? Math.Clamp(light.Dni/850,0,1.35f) : 0;
        bool cast=shadows && (!studio || board) && strength>0 && casterRadius>0;
        if(board && boardMaterial==0)
        {
            boardMaterial=ProgramFor(VertexSource,BoardFragment);
            boardResolve=ProgramFor(FlatVertex,BoardComposite);
        }
        int shader=board?boardMaterial:this.shader;
        var matrix=view.Matrix(w/(float)h);
        if(scale==1)matrix*=Matrix4x4.CreateScale(1,-1,1);
        GL.Enable(EnableCap.DepthTest);
        if(cast) UpdateShadowMap(sun,board);
        if(UiTheme.Dark)GL.ClearColor(.125f,.133f,.149f,1);
        else GL.ClearColor(.87f,.87f,.87f,1);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,target.Scene);
        GL.Viewport(0,0,sw,sh);
        GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);
        if(!studio)
        {
            // Reconstruct world rays with the same Y transform used by the geometry pass.
            var right=new Vector3(matrix.M11,matrix.M21,matrix.M31);
            var up=new Vector3(matrix.M12,matrix.M22,matrix.M32);
            GL.Disable(EnableCap.DepthTest);
            GL.UseProgram(sky);
            Vec(sky,"forward",new(matrix.M14,matrix.M24,matrix.M34));
            Vec(sky,"right",right/right.LengthSquared());
            Vec(sky,"up",up/up.LengthSquared());
            Vec(sky,"sun",sun);
            GL.Uniform1(GL.GetUniformLocation(sky,"intensity"),strength);
            GL.Uniform1(GL.GetUniformLocation(sky,"darkCanvas"),UiTheme.Dark?1:0);
            GL.DrawArrays(PrimitiveType.Triangles,0,3);
            GL.Enable(EnableCap.DepthTest);
        }
        GL.UseProgram(shader);
        GL.Uniform1(GL.GetUniformLocation(shader,"darkCanvas"),UiTheme.Dark?1:0);
        Matrix(shader,"vp",matrix);
        Vec(shader,"sun",sun); Vec(shader,"eye",view.Eye);
        if(!board)GL.Uniform1(GL.GetUniformLocation(shader,"intensity"),strength);
        GL.Uniform1(GL.GetUniformLocation(shader,"shadowTexel"),cast ? casterRadius*2/ShadowSize : 0);
        if(cast) Matrix(shader,"sunVP",sunMatrix);
        Texture(shader,1,"shadow",cast ? shadowTexture : 0);
        int skip=studio ? groundIndices : 0;
        GL.DrawElements(PrimitiveType.Triangles,count-skip,DrawElementsType.UnsignedInt,(IntPtr)(skip*sizeof(int)));
        if(!studio)resting?.DrawWiring();
        held?.DrawWiring();
        GL.BindVertexArray(vao);
        if(scale==2)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,target.Image);
            GL.Disable(EnableCap.DepthTest);
            GL.Viewport(0,0,w,h);
            int resolve=board?boardResolve:this.resolve;
            GL.UseProgram(resolve);
            Texture(resolve,0,"albedo",target.Color);
            if(board)
            {
                Texture(resolve,1,"depth",target.Depth);
                GL.Uniform1(GL.GetUniformLocation(resolve,"pixelScale"),2f/new Vector3(matrix.M12,matrix.M22,matrix.M32).Length());
            }
            GL.DrawArrays(PrimitiveType.Triangles,0,3);
        }
    }
    // One GL context and shader set, separate vertex and image buffers for the inspector.
    // Switching hardware must not disturb the layout mesh or its cached shadow map.
    public void AttachmentCables(Scene? mesh,bool refreshShadows=true)
    {
        inset??=new Renderer(this);
        inset.WiringLayer(mesh,true);
        if(refreshShadows)inset.cachedSun=Vector3.Zero;
    }
    public WriteableBitmap DrawAttachment(Scene mesh,View view,int w,int h,bool board=false,bool interactive=false)
    {
        inset??=new Renderer(this);
        if(!board)inset.WiringLayer(null,true);
        if(insetMesh!=mesh)
        {
            inset.Upload(mesh);
            insetMesh=mesh;
        }
        partScene.Camera=view;
        return inset.DrawFrame(partScene,w,h,!interactive,shadows:board,studio:true,board:board);
    }
    public void Dispose() => window.Dispose();

    const string VertexSource="""
        #version 330 core
        layout(location=0) in vec3 position;
        layout(location=1) in vec3 normal;
        layout(location=2) in vec3 base;
        layout(location=3) in vec2 uv;
        layout(location=4) in float kind;
        uniform mat4 vp;
        out vec3 P,N,C;
        out vec2 T;
        flat out int K;
        void main(){
            P=position; N=normal; C=base; T=uv; K=int(kind+.5);
            gl_Position=vp*vec4(position,1);
            gl_Position.z=2.*gl_Position.z-gl_Position.w;
        }
        """;
    const string SkyFragment="""
        #version 330 core
        in vec2 uv;
        out vec4 frag;
        uniform vec3 forward,right,up;
        uniform vec3 sun;
        uniform float intensity;
        uniform bool darkCanvas;
        void main(){
            vec2 device=vec2(2.*uv.x-1.,1.-2.*uv.y);
            vec3 ray=normalize(forward+device.x*right+device.y*up);
            float daylight=smoothstep(-.16,.08,sun.y);
            float height=sqrt(clamp(ray.y,0.,1.));
            float sky=mix(.36-.22*height,.87-.42*height,daylight);
            if(darkCanvas)sky=.074+.19*sky;
            float distanceToSun=length(ray-sun);
            float edge=max(.0003,.7*fwidth(distanceToSun));
            if(sun.y>0. && ray.y>0.){
                // A half-degree solar disc with a wider atmospheric aureole.
                float disk=1.-smoothstep(.00465-edge,.00465+edge,distanceToSun);
                float halo=.21*exp(-distanceToSun*12.)+.13*exp(-distanceToSun*65.);
                sky=mix(min(.945,sky+halo*min(intensity,1.)),1.,disk);
            }
            frag=vec4(vec3(sky),1.);
        }
        """;
    const string Fragment="""
        #version 330 core
        in vec3 P,N,C;
        in vec2 T;
        flat in int K;
        out vec4 frag;
        uniform vec3 eye,sun;
        uniform float intensity,shadowTexel;
        uniform bool darkCanvas;
        uniform sampler2DShadow shadow;
        uniform mat4 sunVP;

        float visibility(float cosine){
            if(shadowTexel<=0. || cosine<=0.)return 1.;
            // Offset the receiver towards the light by the footprint of a tilted texel.
            float slope=sqrt(max(0.,1.-cosine*cosine));
            vec3 receiver=P+N*shadowTexel*(.045+1.55*slope);
            vec3 sc=(sunVP*vec4(receiver,1.)).xyz;
            sc.xy=.5*sc.xy+.5;
            if(any(lessThan(sc,vec3(0))) || any(greaterThan(sc.xy,vec2(1))))return 1.;
            // Ground can lie beyond the caster volume. Keep empty depth texels lit.
            sc.z=min(.99999,sc.z);
            vec2 tap=.5/vec2(textureSize(shadow,0));
            return .25*(texture(shadow,sc+vec3(tap,0)) + texture(shadow,sc-vec3(tap,0))
                      + texture(shadow,sc+vec3(tap.x,-tap.y,0)) + texture(shadow,sc+vec3(-tap.x,tap.y,0)));
        }

        float hash(vec2 p){return fract(sin(dot(p,vec2(17.13,31.77)))*4128.789);}
        float lines(float coord,float width){
            float d=abs(fract(coord+.5)-.5);
            float a=max(.0001,fwidth(coord));
            return (1.-smoothstep(width-a*.55,width+a*.55,d))*min(1.,width*2./a);
        }
        void main(){
            vec3 n=normalize(N);
            vec3 v=normalize(eye-P), r=reflect(-v,n);
            float cosine=clamp(dot(sun,N),0.,1.);
            float direct=intensity*visibility(cosine);
            float beam=cosine*direct;
            float daylight=smoothstep(-.16,.08,sun.y);
            float ambient=(.68+.105*N.y+.038*N.x-.045*N.z)*mix(.58,1.,daylight);
            vec3 c=C;
            if(K==4 || K==7){
                float dist=length(P.xz-eye.xz);
                if(eye.y<0.)discard;
                c=vec3(darkCanvas?.09+.056*daylight+.10*beam:.34+.29*daylight+.29*beam);
                if(K==4){
                    float g=max(lines(P.x,.008),lines(P.z,.008));
                    c+=vec3(darkCanvas?.105:-.125)*g*(1.-smoothstep(15.,60.,dist));
                }
                float horizon=mix(.36,.87,daylight);
                c=mix(c,vec3(darkCanvas?.074+.19*horizon:horizon),smoothstep(45.,230.,dist));
            } else if(K>=8 && K<=11){
                // Broad reflected light bands reveal round black insulation and fluted collars.
                bool metal=K==9, rubber=K==10 || K==11;
                float gloss=metal?60.:(rubber?14.:30.);
                float nv=clamp(dot(n,v),0.,1.);
                vec3 key=normalize(vec3(-.44,.77,.48));
                vec3 fill=normalize(vec3(.75,.19,-.58));
                float diffuse=.54+.28*max(dot(n,key),0.)+.19*max(dot(n,fill),0.)+.24*max(dot(sun,n),0.)*direct;
                float white=pow(max(dot(r,key),0.),gloss)*.72+pow(max(dot(r,fill),0.),gloss*.4)*.39;
                float ribbon=pow(max(0.,1.-abs(r.y-.58)),rubber?5.:12.);
                float edge=pow(1.-nv,3.);
                float spec=metal?.91:(rubber?.25:.49);
                float level=clamp(C.r*7.,.08,1.);
                float softbox=pow(max(0.,1.-abs(dot(r,normalize(vec3(.25,.73,.63)))-.68)),rubber?8.:19.);
                c=C*diffuse+level*spec*(white+.45*ribbon+.33*softbox+.41*edge);
                c+=C*(.26*nv+.09);
                c+=level*(hash(floor((P.xz+P.y)*12000.))-.5)*.012;
            } else if(K==1 || K==2){
                vec2 uv=K==1?T:T.yx;
                vec2 tile=uv*vec2(6.,20.);
                vec2 cut=abs(fract(tile)-.5);
                float seam=max(lines(tile.x,.007),lines(tile.y,.014));
                seam=max(seam,lines(uv.y*2.,.003));
                float bus=lines(tile.x*5.,.024);
                float corner=smoothstep(.91,.965,cut.x+cut.y);
                float cloud=.52+.25*sin(r.x*8.+r.y*5.)+.22*sin(r.z*6.-r.x*4.);
                float fres=pow(1.-clamp(dot(N,v),0.,1.),3.);
                float glare=pow(max(dot(r,sun),0.),240.)*direct;
                c=vec3(.067,.084,.105)+.024*hash(floor(tile))+.035*bus+.55*seam+.20*corner;
                c+=vec3(.78,.86,1.)*(.06*cloud+.19*fres+.4*glare);
                c*=mix(.39,.74,daylight)+.34*beam;
            } else {
                if(K==5 || K==6){
                    vec2 q=P.xz*vec2(2.6,4.8);
                    q.x+=mod(floor(q.y),2.)*.5;
                    c*=.88+.15*hash(floor(q))-.24*lines(q.y,.032)-.10*lines(q.x,.015);
                    if(K==6)c*=.92+.11*sin(q.x*6.283);
                }
                c*=ambient+.42*beam;
                c+=pow(max(dot(r,sun),0.),80.)*.09*beam;
                c+=(hash(floor((P.xz+P.y)*220.))-.5)*.019;
            }
            float gray=dot(c,vec3(.299,.587,.114));
            // Only the positive lead's heat-shrink identification sleeve carries colour.
            frag=vec4(K==11?c:vec3(gray),1.);
        }
        """;
    // The equipment workbench is lit independently of the site, in board-local
    // coordinates. The shadow kernel follows the receiver plane across each
    // sample so the wide light does not stripe sloped casing or cylinder walls.
    const string BoardFragment="""
        #version 330 core
        in vec3 P,N,C;
        flat in int K;
        out vec4 frag;
        uniform vec3 eye,sun;
        uniform float shadowTexel;
        uniform bool darkCanvas;
        uniform sampler2DShadow shadow;
        uniform mat4 sunVP;

        float exposure(vec3 n,float facing){
            if(shadowTexel<=0. || facing<.05)return 1.;
            vec3 q=(sunVP*vec4(P+n*shadowTexel*(.2+1.1*sqrt(1.-facing*facing)),1.)).xyz;
            q.xy=.5*q.xy+.5;
            vec3 slope=mat3(sunVP)*n;
            vec2 tilt=-.5*slope.xy/slope.z;
            vec2 pixel=1./vec2(textureSize(shadow,0));
            float light=texture(shadow,q);
            vec2 axis=vec2(.924,.383);
            for(int i=1;i<=12;i++){
                vec2 d=axis*pixel*(.5+.26*float(i));
                light+=texture(shadow,q+vec3(d,dot(d,tilt)));
                axis=mat2(-.737,.675,-.675,-.737)*axis;
            }
            return light/13.;
        }
        void main(){
            if(K==12){frag=vec4(vec3(darkCanvas?.98:.04),1.);return;}
            vec3 n=normalize(N),v=normalize(eye-P),r=reflect(-v,n);
            float facing=clamp(dot(n,sun),0.,1.);
            float light=exposure(n,facing);
            float rim=pow(1.-clamp(dot(n,v),0.,1.),3.);
            float key=pow(max(0.,dot(r,sun)),12.);
            float bounce=pow(max(0.,dot(r,normalize(vec3(.89,.24,.39)))),8.);
            float paint=dot(C,vec3(.299,.587,.114));
            float fill=.51+.155*n.y+.115*n.z+.03*n.x;
            float diffuse=fill+.305*light*facing;
            float level=paint*diffuse+.053*key*light+.09*bounce+.065*rim;
            if(K==10 || K==11){
                // Tinted labels share the jacket material. Only curved surfaces
                // pick up the two strips of reflected light along the insulation.
                float roundness=smoothstep(0.,.005,length(fwidth(n)));
                float strip=pow(max(0.,1.-abs(r.y-.55)),5.);
                float gloss=(.31*key+.07*strip)*light+.15*bounce+.08*rim;
                frag=vec4(C*diffuse+roundness*gloss,1.);
            }else frag=vec4(vec3(level),1.);
        }
        """;

    // Opposing differences of inverse depth cancel on a tilted plane. Darken
    // only the recessed side of a joint, attenuating distant obstructions.
    const string BoardComposite="""
        #version 330 core
        in vec2 uv;
        out vec4 frag;
        uniform sampler2D albedo,depth;
        uniform float pixelScale;
        float obscurance(vec2 offset,float z,float range){
            float dz=(z-texture(depth,uv+offset).r)/range;
            return clamp(dz,-1.,1.)/(1.+.1*abs(dz));
        }
        void main(){
            vec3 color=texture(albedo,uv).rgb;
            vec2 texel=1./vec2(textureSize(depth,0));
            float z=texture(depth,uv).r;
            float ao=0.;
            if(z<1.){
                // Rotate the spiral per pixel to avoid repeated outlines on straight edges.
                float jitter=fract(52.982*fract(dot(gl_FragCoord.xy,vec2(.06711,.00584))));
                vec2 axis=vec2(cos(jitter*3.14159),sin(jitter*3.14159));
                for(int i=0;i<12;i++){
                    float t=float(i)+jitter;
                    float radius=2.+.18*t*t;
                    vec2 d=texel*axis*radius;
                    float range=max(.000001,(1.-z)*texel.y*radius*pixelScale);
                    ao+=max(0.,obscurance(d,z,range)+obscurance(-d,z,range));
                    axis=mat2(.362,.932,-.932,.362)*axis;
                }
            }
            frag=vec4(color*(1.-.026*ao),1.);
        }
        """;

    const string FlatVertex="""
        #version 330 core
        out vec2 uv;
        void main(){
            vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
            uv=vec2(p.x,1.-p.y);
            gl_Position=vec4(p*2.-1.,0.,1.);
        }
        """;
    const string Composite="""
        #version 330 core
        in vec2 uv;
        out vec4 frag;
        uniform sampler2D albedo;
        void main(){
            frag=vec4(texture(albedo,uv).rgb,1.);
        }
        """;
}
