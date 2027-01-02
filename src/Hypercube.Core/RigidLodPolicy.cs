using System;

namespace Hypercube;

/// <summary>Distance bands for the ten-, five- and one-joint GX rigs.
/// Keep the previous selection per actor. Distances and hysteresis use the
/// same world units as the scene.</summary>
public sealed class RigidLodPolicy
{
    private readonly float nearDistance,farDistance,hysteresis;

    public RigidLodPolicy(float nearDistance,float farDistance,float hysteresis=0)
    {
        if(!(nearDistance>0&&nearDistance<farDistance&&farDistance<=float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(nearDistance));
        if(!(hysteresis>=0&&hysteresis<nearDistance&&nearDistance+hysteresis<farDistance-hysteresis&&
             farDistance+hysteresis<=float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(hysteresis));
        this.nearDistance=nearDistance;
        this.farDistance=farDistance;
        this.hysteresis=hysteresis;
    }

    /// <summary>Pass zero for a fresh selection. A teleport can cross both
    /// thresholds in one call.</summary>
    public int Select(float distance,int previousJoints=0)
    {
        if(!(distance>=0&&distance<=float.MaxValue))throw new ArgumentOutOfRangeException(nameof(distance));
        if(previousJoints!=0&&previousJoints!=1&&previousJoints!=5&&previousJoints!=10)
            throw new ArgumentOutOfRangeException(nameof(previousJoints));
        float band=previousJoints==0?0:hysteresis;
        if(distance<nearDistance+(previousJoints==10?band:-band))return 10;
        if(distance<farDistance+(previousJoints==1?-band:band))return 5;
        return 1;
    }
}
