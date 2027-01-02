using System;

namespace Hypercube;

/// <summary>One through five ordered rigid LODs. Keep the previous joint count
/// per actor. Distances and hysteresis use the same world units as the scene.</summary>
public sealed class RigidLodPolicy
{
    private readonly int[] joints;
    private readonly float[] distances;
    private readonly float hysteresis;
    public int Count=>joints.Length;
    public int JointsAt(int index)=>joints[index];

    public RigidLodPolicy(float nearDistance,float farDistance,float hysteresis=0)
        :this(new int[]{10,5,1},new float[]{nearDistance,farDistance},hysteresis) {}

    /// <summary>Supply one boundary between each pair of levels. The policy
    /// snapshots the arrays so editing a source table cannot change live actors.</summary>
    public RigidLodPolicy(int[] jointCounts,float[] boundaries,float hysteresis=0)
    {
        if(jointCounts==null||boundaries==null)throw new ArgumentNullException();
        if(jointCounts.Length<1||jointCounts.Length>5||boundaries.Length!=jointCounts.Length-1)
            throw new ArgumentException("Expected 1 to 5 levels and one fewer distance boundaries.");
        if(!(hysteresis>=0&&hysteresis<=float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(hysteresis));
        joints=new int[jointCounts.Length];
        distances=new float[boundaries.Length];
        this.hysteresis=hysteresis;
        int previous=11;
        for(int i=0;i<joints.Length;i++)
        {
            int value=jointCounts[i];
            if(value<1||value>=previous)
                throw new ArgumentException("Joint counts must decrease strictly from at most ten.");
            joints[i]=previous=value;
        }
        float end=0;
        for(int i=0;i<distances.Length;i++)
        {
            float at=boundaries[i];
            if(!(at-hysteresis>end&&at+hysteresis<=float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(boundaries));
            distances[i]=at;
            end=at+hysteresis;
        }
    }

    /// <summary>Zero starts without hysteresis. An actor can cross any
    /// number of boundaries in one frame without a series of intermediate loads.</summary>
    public int SelectIndex(float distance,int previousJoints=0)
    {
        if(!(distance>=0&&distance<=float.MaxValue))throw new ArgumentOutOfRangeException(nameof(distance));
        int previous=0;
        if(previousJoints!=0)
        {
            while(previous<Count&&joints[previous]!=previousJoints)previous++;
            if(previous==Count)throw new ArgumentOutOfRangeException(nameof(previousJoints));
        }
        for(int i=0;i<distances.Length;i++)
        {
            float shift=previousJoints==0?0:previous<=i?hysteresis:-hysteresis;
            if(distance<distances[i]+shift)return i;
        }
        return Count-1;
    }

    public int Select(float distance,int previousJoints=0)=>joints[SelectIndex(distance,previousJoints)];
}
