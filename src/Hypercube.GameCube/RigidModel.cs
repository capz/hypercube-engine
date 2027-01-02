using System;
using Dolphin.Graphics;

namespace Hypercube.GameCube;

/// <summary>Shared, prepared DNDM geometry. The caller owns the resident
/// Model and its command lists. Prepare once before creating any instances.</summary>
public sealed class RigidModel
{
    public Model Model {get;}
    public int Joints {get;}
    public int CopiesPerPalette {get;}
    internal int MeshCount {get;}

    public RigidModel(Model model,int commandBudgetBytes)
    {
        if(model==null)throw new ArgumentNullException(nameof(model));
        if(commandBudgetBytes<=0)throw new ArgumentOutOfRangeException(nameof(commandBudgetBytes));
        int joints=model.PrepareRigidSkin(commandBudgetBytes);
        if(joints<1||joints>10)
            throw new InvalidOperationException("A fresh resident rigid model with 1 to 10 joints and sufficient command storage is required.");
        Model=model;
        Joints=joints;
        CopiesPerPalette=model.RigidSkinCopies;
        MeshCount=model.MeshCount;
    }
}

/// <summary>Resident levels in increasing distance order. A streaming
/// game can use RigidLodPolicy directly and load only the selected model.</summary>
public sealed class RigidLodSet
{
    private readonly RigidModel[] levels;
    private readonly RigidLodPolicy policy;

    public RigidLodSet(RigidModel near,RigidModel medium,RigidModel far,RigidLodPolicy policy)
        :this(new RigidModel[]{near,medium,far},policy) {}

    public RigidLodSet(RigidModel[] models,RigidLodPolicy policy)
    {
        if(models==null||policy==null)throw new ArgumentNullException();
        if(models.Length!=policy.Count)throw new ArgumentException("Each level needs one model.");
        this.policy=policy;
        levels=new RigidModel[policy.Count];
        for(int i=0;i<levels.Length;i++)
        {
            if(models[i]==null||models[i].Joints!=policy.JointsAt(i))
                throw new ArgumentException("Model joint count does not match the level.");
            levels[i]=models[i];
        }
    }

    public RigidModel Select(float distance,int previousJoints=0)
        =>levels[policy.SelectIndex(distance,previousJoints)];
}

/// <summary>One independent animation clock, tint and SDK pose. Mutate
/// between frames. Switching levels keeps only the selected pose resident
/// once the replacement succeeds.</summary>
public sealed class RigidActor : IDisposable
{
    private readonly int instanceBudget;
    private ModelInstance instance;
    private AnimationClipInfo? clip;
    private float seconds,speed=1;
    private bool loop,pending,disposed;
    public RigidModel Rig {get;private set;}
    public int Tint {get;private set;}
    public float NormalizedTime=>clip==null||clip.DurationSeconds<=0?0:seconds/clip.DurationSeconds;
    public float Speed
    {
        get=>speed;
        set
        {
            Check();
            if(!(value>=0&&value<=float.MaxValue))throw new ArgumentOutOfRangeException(nameof(value));
            speed=value;
        }
    }

    /// <summary>Borrow for node transforms and offsets only. A successful
    /// LOD change replaces the instance and resets level-specific offsets.</summary>
    public ModelInstance Instance
    {
        get
        {
            Check();
            if(pending)throw new InvalidOperationException("Update the visible pose before using this instance.");
            return instance;
        }
    }

    public RigidActor(RigidModel rig,int instanceBudgetBytes=4*1024*1024)
    {
        if(rig==null)throw new ArgumentNullException(nameof(rig));
        if(GraphicsDevice.Default.IsFrameActive)throw new InvalidOperationException("Create actors between frames.");
        Rig=rig;
        instanceBudget=instanceBudgetBytes;
        instance=rig.Model.CreateInstance(instanceBudgetBytes);
    }

    private void Check()
    {
        if(disposed)throw new ObjectDisposedException(nameof(RigidActor));
    }

    public void Play(string name,bool loop=true)
    {
        Check();
        if(!Rig.Model.TryGetAnimation(name,out var selected))throw new ArgumentException("Unknown animation.",nameof(name));
        instance.Animator.Play(name,loop);
        clip=selected;
        this.loop=loop;
        seconds=0;
        pending=false;
    }

    public void Stop()
    {
        Check();
        instance.Animator.Stop();
        clip=null;
        seconds=0;
        pending=false;
    }

    public void SetTint(int slot)
    {
        Check();
        instance.SetTint(slot);
        Tint=slot;
    }

    public void SeekNormalized(float phase)
    {
        Check();
        if(clip==null)throw new InvalidOperationException("Play a clip before seeking.");
        if(!(phase>=0&&phase<=1))throw new ArgumentOutOfRangeException(nameof(phase));
        float at=phase*clip.DurationSeconds;
        instance.Animator.Seek(at);
        seconds=at;
        pending=false;
    }

    /// <summary>Advance the clock even if culled. The first visible update
    /// samples the current pose once, without replaying missed frames.</summary>
    public void Update(float deltaSeconds,bool visible=true)
    {
        Check();
        if(!(deltaSeconds>=0&&deltaSeconds<=float.MaxValue))throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
        if(clip==null)return;
        float next=seconds+deltaSeconds*speed;
        if(next>float.MaxValue)throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
        float duration=clip.DurationSeconds;
        if(next>=duration&&next>seconds)next=loop&&duration>0?next%duration:duration;
        if(!pending&&next==seconds)return;
        if(visible)instance.Animator.Seek(next);
        seconds=next;
        pending=!visible;
    }

    /// <summary>Acquire the replacement first. A failed allocation, unsupported
    /// tint or missing clip leaves the old instance usable. Budget for overlap.</summary>
    public void SwitchTo(RigidModel rig)
    {
        Check();
        if(rig==null)throw new ArgumentNullException(nameof(rig));
        if(rig.Model==Rig.Model)return;
        if(GraphicsDevice.Default.IsFrameActive)throw new InvalidOperationException("Switch rigs between frames.");
        AnimationClipInfo? target=null;
        if(clip!=null&&!rig.Model.TryGetAnimation(clip.Name,out target))
            throw new ArgumentException("The selected level lacks the playing clip.",nameof(rig));
        float at=target==null?0:NormalizedTime*target.DurationSeconds;
        var replacement=rig.Model.CreateInstance(instanceBudget);
        try
        {
            if(Tint!=0)replacement.SetTint(Tint);
            if(target!=null)
            {
                replacement.Animator.Play(target.Name,loop);
                if(at>0)replacement.Animator.Seek(at);
            }
            instance.Dispose();
        }
        catch
        {
            replacement.Dispose();
            throw;
        }
        instance=replacement;
        Rig=rig;
        clip=target;
        seconds=at;
        pending=false;
    }

    public void Dispose()
    {
        if(disposed)return;
        instance.Dispose();
        disposed=true;
    }
}
