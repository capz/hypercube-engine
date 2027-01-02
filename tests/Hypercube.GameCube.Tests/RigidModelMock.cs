// Exercise engine ownership, pose scheduling and batch boundaries on the host.
// The DolphinDotNet tests validate the actual GX commands.
namespace Dolphin.Graphics;

public sealed class GraphicsDevice
{
    public static GraphicsDevice Default {get;}=new();
    public bool IsFrameActive;
}

public sealed class AnimationClipInfo
{
    public string Name {get;}
    public float DurationSeconds {get;}
    public AnimationClipInfo(string name,float duration){Name=name;DurationSeconds=duration;}
}

public sealed class Model
{
    private readonly AnimationClipInfo clip;
    private readonly int joints;
    public bool BlockTint,FailCreation;
    public int MeshCount=1;
    public int RigidSkinCopies {get;private set;}
    public Model(int joints,float duration,string name="Walk")
    {
        this.joints=joints;
        clip=new AnimationClipInfo(name,duration);
    }
    public int PrepareRigidSkin(int bytes)
    {
        if(bytes<1024)return 0;
        RigidSkinCopies=bytes>=4096?10/joints:1;
        return joints;
    }
    public bool TryGetAnimation(string name,out AnimationClipInfo selected)
    {
        selected=clip;
        return name==clip.Name;
    }
    public ModelInstance CreateInstance(int bytes)
    {
        if(FailCreation)throw new InvalidOperationException();
        return new ModelInstance(this,bytes);
    }
}

public sealed class ModelInstance : IDisposable
{
    public readonly Model Model;
    public readonly int Budget;
    public readonly Animator Animator=new();
    public static int Live;
    public int Tint;
    public bool Disposed;
    public ModelInstance(Model model,int budget){Model=model;Budget=budget;Live++;}
    public void SetTint(int slot)
    {
        if(Model.BlockTint)throw new ArgumentException();
        Tint=slot;
    }
    public void Dispose()
    {
        if(Disposed)throw new Exception("Double release");
        Disposed=true;
        Live--;
    }
}

public sealed class Animator
{
    public float Time;
    public bool Loop;
    public string? Clip;
    public static int Seeks;
    public void Play(string name,bool loop){Clip=name;Loop=loop;Time=0;}
    public void Stop(){Clip=null;Time=0;}
    public void Seek(float time){Time=time;Seeks++;}
}

public sealed class Transform {}

public sealed class Renderer
{
    public bool Fail;
    public int Calls;
    public ModelInstance[]? Instances;
    public Transform[]? Worlds;
    public ModelInstance? First,Second;
    public Transform? Start,End;
    public void DrawRigidModels(ModelInstance[] instances,Transform[] transforms,int first,int count)
    {
        if(Fail)throw new InvalidOperationException();
        Calls++;
        Instances=instances;
        Worlds=transforms;
        First=instances[first];
        Second=instances[first+count-1];
        Start=transforms[first];
        End=transforms[first+count-1];
    }
}
