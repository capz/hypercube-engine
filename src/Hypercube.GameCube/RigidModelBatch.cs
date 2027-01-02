using System;
using Dolphin.Graphics;

namespace Hypercube.GameCube;

/// <summary>Visible rigid actors for one 3D pass. The SDK groups opaque
/// submeshes by shared model and compatible state and depth-sorts alpha
/// across the block. The arrays borrow instances and world transforms.</summary>
public sealed class RigidModelBatch
{
    private readonly ModelInstance[] instances;
    private readonly Transform[] worlds;
    private int meshCount;
    public int Count {get;private set;}
    public int Capacity=>instances.Length;

    /// <summary>Reserve at least the same mesh batch capacity on Renderer.</summary>
    public RigidModelBatch(int capacity)
    {
        if(capacity<1||capacity>128)throw new ArgumentOutOfRangeException(nameof(capacity));
        instances=new ModelInstance[capacity];
        worlds=new Transform[capacity];
    }

    /// <summary>Call after culling and updating visible actors. Returns false
    /// without mutation on capacity or native submesh overflow.</summary>
    public bool TryAdd(RigidActor actor,Transform transform)
    {
        if(actor==null||transform==null)throw new ArgumentNullException();
        if(Count==Capacity)return false;
        var instance=actor.Instance;
        int meshes=actor.Rig.MeshCount;
        if(meshes>4096-meshCount)return false;
        meshCount+=meshes;
        instances[Count]=instance;
        worlds[Count]=transform;
        Count++;
        return true;
    }

    /// <summary>Submit unchanged poses to each AA frame part, then Clear.</summary>
    public void Submit(Renderer renderer)
    {
        if(renderer==null)throw new ArgumentNullException(nameof(renderer));
        if(Count>0)renderer.DrawRigidModels(instances,worlds,0,Count);
    }

    public void Clear()
    {
        for(int i=0;i<Count;i++)
        {
            instances[i]=null!;
            worlds[i]=null!;
        }
        Count=0;
        meshCount=0;
    }

    public void Flush(Renderer renderer)
    {
        try{Submit(renderer);}
        finally{Clear();}
    }
}
