using Dolphin.Diagnostics;
using Dolphin.Graphics;
using Dolphin.Input;
using Hypercube.GameCube;

// Same scene in both builds. A single textured mesh, 30 transforms, 3,000
// triangles. The ground and contact shadows are one separate draw.
internal static class Program
{
    private const int Copies=30;
    private static Vector3 Position(int i)
        =>new Vector3((i%6-2.5f)*2.1f+.24f*(float)Math.Sin(i*13),0,
                      (i/6-2)*2.25f+.21f*(float)Math.Cos(i*7));

    private static Vector3 Scale(int i)
        =>new Vector3(.82f+.15f*(float)Math.Cos(i*5),.82f+.28f*(float)Math.Sin(i*3.7),.84f);

    private static Vector3 Ring(int layer,int side)
    {
        if(layer<0)return Vector3.Zero;
        if(layer==5)return new Vector3(.13f,1.26f,-.09f);
        double angle=side*Math.PI/5;
        float radius=(layer==0?.79f:layer==1?.96f:layer==2?.91f:layer==3?.76f:.51f)
            *(1+.09f*(float)Math.Sin(angle*3+layer));
        return new Vector3(radius*(float)Math.Cos(angle)+layer*.025f,
            layer*(.28f+.026f*(float)Math.Cos(angle*2)),radius*.88f*(float)Math.Sin(angle));
    }

    private static Mesh Rock()
    {
        var v=new VertexPositionColorTexture[300];
        int at=0;
        for(int layer=-1;layer<5;layer++)for(int side=0;side<10;side++){
            var a=Ring(layer,side);var b=Ring(layer,(side+1)%10);
            var c=Ring(layer+1,side);var d=Ring(layer+1,(side+1)%10);
            if(layer>=0)Facet(v,ref at,a,c,b,layer,side);
            if(layer<4)Facet(v,ref at,c,d,b,layer,side+1);
        }
        return Mesh.Create(v);
    }

    private static void Facet(VertexPositionColorTexture[] v,ref int at,Vector3 a,Vector3 b,Vector3 c,int layer,int side)
    {
        int l=(int)(87+layer*21+21*Math.Cos(side*.63)+10*Math.Sin(at*5));
        var color=new Color32((byte)(l+9),(byte)(l+16),(byte)(l+21));
        v[at++]=new VertexPositionColorTexture(a,color,new Vector2(0,0));
        v[at++]=new VertexPositionColorTexture(b,color,new Vector2(1,0));
        v[at++]=new VertexPositionColorTexture(c,color,new Vector2(.5f,1));
    }

    private static Mesh Ground()
    {
        var grass=new Color32(143,182,104);var shade=new Color32(87,128,81);
        var v=new VertexPositionColor[6+Copies*36];int at=0;
        foreach(int i in new[]{0,1,2,2,3,0})
            v[at++]=new VertexPositionColor(new Vector3(i==1||i==2?32:-32,-.02f,i>1?32:-32),grass);
        for(int i=0;i<Copies;i++){
            var p=Position(i);var s=Scale(i);
            var center=new Vector3(p.X+.14f,0,p.Z+.14f);
            for(int j=0;j<12;j++){
                v[at++]=new VertexPositionColor(center,shade);
                for(int k=j;k<=j+1;k++){
                    double a=k*Math.PI/6;
                    v[at++]=new VertexPositionColor(new Vector3(center.X+1.23f*s.X*(float)Math.Cos(a),
                        0,center.Z+1.02f*s.Z*(float)Math.Sin(a)),shade);
                }
            }
        }
        return Mesh.Create(v);
    }

    private static int Main()
    {
        DebugOverlay.TextVisible=false;
        var device=GraphicsDevice.Default;
        var renderer=new Renderer(device,Copies);
        var camera=new Camera(28,4f/3,.1f,60);
        camera.LookAt(new Vector3(0,19,14),new Vector3(0,.3f,.4f),new Vector3(0,1,0));
        var identity=new Transform();var groundMaterial=new Material{Cull=CullMode.None};
        using var ground=Ground();using var rock=Rock();
        var pixels=new byte[8*8*4];
        for(int i=0;i<64;i++){
            byte value=(byte)(232+(i*29%24));
            pixels[4*i]=pixels[4*i+1]=pixels[4*i+2]=value;pixels[4*i+3]=255;
        }
        using var grain=Texture2D.Create(8,8,pixels);
        var batch=new MeshBatch(Copies,1,1);
        int mesh=batch.RegisterMesh(rock);
        int material=batch.RegisterMaterial(new Material{Texture=grain,Cull=CullMode.None});
#if INSTANCE_CONTROL
        const int expected=30;
#else
        if(batch.PrepareInstances(mesh,material,22848)!=10)return 1;
        const int expected=3;
#endif
        var positions=new Vector3[Copies];var scales=new Vector3[Copies];var rotations=new Quaternion[Copies];
        for(int i=0;i<Copies;i++){
            positions[i]=Position(i);scales[i]=Scale(i);
            rotations[i]=new Quaternion(0,(float)Math.Sin(i*.53),0,(float)Math.Cos(i*.53));
        }
        bool checkedDraw=false;
        while(true){
            Controller.Update();if(Controller.GetState(0).B.WasPressed)break;
            for(int i=0;i<Copies;i++){
                if(!batch.TryAdd(mesh,material,positions[i],rotations[i],scales[i],Color32.White))return 2;
            }
            device.BeginFrame(Color32.Black);renderer.Begin3D(camera);
            renderer.DrawMesh(ground,groundMaterial,identity);
            if(checkedDraw)batch.Flush(renderer);
            else{
                var before=GpuProfiler.Snapshot();
                batch.Flush(renderer);
                var after=GpuProfiler.Snapshot();
                if(after.DrawSubmissions-before.DrawSubmissions!=expected||after.Triangles-before.Triangles!=3000)
                    throw new InvalidOperationException("Unexpected rock draw count");
                checkedDraw=true;
            }
            renderer.End3D();device.EndFrame();
        }
        return 0;
    }
}
