using Dolphin.Graphics;
using Hypercube;
using Hypercube.GameCube;

internal static class RigidModelChecks
{
    private static void Check(bool success,string label)
    {
        if(!success)throw new Exception(label);
    }

    private static void Reject(Action action)
    {
        try{action();}
        catch(ArgumentException){return;}
        catch(InvalidOperationException){return;}
        throw new Exception("Invalid rigid model operation accepted.");
    }

    internal static void Run()
    {
        var policy=new RigidLodPolicy(10,30,2);
        foreach(float invalid in new[]{-1f,float.NaN,float.PositiveInfinity})
        {
            Reject(()=>policy.Select(invalid));
            Reject(()=>new RigidLodPolicy(10,30,invalid));
        }
        Reject(()=>new RigidLodPolicy(10,13,2));
        Reject(()=>new RigidLodPolicy(10,10));
        Reject(()=>policy.Select(1,8));
        Check(policy.Select(9)==10&&policy.Select(10)==5&&policy.Select(30)==1,"initial selection");
        Check(policy.Select(11,10)==10&&policy.Select(12,10)==5&&policy.Select(9,5)==5&&policy.Select(7,5)==10,"near hysteresis");
        Check(policy.Select(31,5)==5&&policy.Select(32,5)==1&&policy.Select(29,1)==1&&policy.Select(27,1)==5,"far hysteresis");
        Check(policy.Select(1,1)==10&&policy.Select(90,10)==1,"teleports across two levels");

        var near=new RigidModel(new Model(10,2),4096);
        var mid=new RigidModel(new Model(5,4),4096);
        var far=new RigidModel(new Model(1,1),4096);
        var set=new RigidLodSet(near,mid,far,policy);
        Check(set.Select(9)==near&&set.Select(11,5)==mid&&set.Select(100)==far,"shared levels");
        Check(near.CopiesPerPalette==1&&mid.CopiesPerPalette==2&&far.CopiesPerPalette==10,"copy limits");
        Check(new RigidModel(new Model(5,1),1024).CopiesPerPalette==1,"report actual low-budget copy count");
        Reject(()=>new RigidLodSet(near,far,mid,policy));
        Reject(()=>new RigidModel(new Model(5,1),500));
        Reject(()=>new RigidModel(new Model(24,1),4096));
        Reject(()=>new RigidModel(new Model(1,1),0));

        var one=new RigidLodPolicy(new[]{7},new float[0]);
        Check(one.Select(1000)==7&&one.SelectIndex(0,7)==0,"single level");
        Reject(()=>new RigidLodPolicy(new int[0],new float[0]));
        Reject(()=>new RigidLodPolicy(new[]{11},new float[0]));
        Reject(()=>new RigidLodPolicy(new[]{10,9,8,7,6,5},new float[5]));
        Reject(()=>new RigidLodPolicy(new[]{10,5,5},new[]{2f,4f}));
        Reject(()=>new RigidLodPolicy(new[]{2,3},new[]{2f}));
        Reject(()=>new RigidLodPolicy(new[]{3,1},new float[0]));
        Reject(()=>new RigidLodPolicy(new[]{3,1},new[]{float.NaN}));
        var counts=new[]{10,8,5,3,1};
        var bounds=new[]{5f,10f,15f,20f};
        var custom=new RigidLodPolicy(counts,bounds,1);
        var models=new[]{near,new RigidModel(new Model(8,2),4096),mid,new RigidModel(new Model(3,2),4096),far};
        var chain=new RigidLodSet(models,custom);
        bounds[0]=50;counts[1]=7;models[1]=near;
        Check(chain.Select(5).Joints==8&&chain.Select(5,10)==near&&chain.Select(6,10).Joints==8,"copied thresholds");
        Check(chain.Select(4,8).Joints==8&&chain.Select(3,8)==near&&chain.Select(17).CopiesPerPalette==3,"custom hysteresis");
        Check(chain.Select(0,1)==near&&chain.Select(100,10)==far,"five level teleports");
        Reject(()=>new RigidLodSet(models,custom));
        Reject(()=>new RigidLodSet(models,one));

        using(var a=new RigidActor(near,8192))
        using(var b=new RigidActor(near))
        {
            Check(ModelInstance.Live==2&&a.Instance!=b.Instance&&a.Instance.Model==b.Instance.Model,"independent shared poses");
            Reject(()=>a.SeekNormalized(.5f));
            Reject(()=>a.Play("Unknown"));
            a.Play("Walk");
            b.Play("Walk",false);
            a.SeekNormalized(.75f);
            a.Update(1);
            b.Speed=2;
            b.Update(2);
            Check(a.NormalizedTime==.25f&&b.NormalizedTime==1&&a.Instance.Animator.Time==.5f&&b.Instance.Animator.Time==2,
                  "looping, speed and completed clips");
            Reject(()=>a.SeekNormalized(float.NaN));
            Reject(()=>a.Update(-1));
            Reject(()=>a.Speed=float.PositiveInfinity);
            int seeks=Animator.Seeks;
            a.Update(4.5f,false);
            Reject(()=>_=a.Instance);
            Check(Animator.Seeks==seeks&&a.NormalizedTime==.5f,"culled actors only advance the clock");
            a.Update(0);
            Check(Animator.Seeks==seeks+1&&a.Instance.Animator.Time==1,"visible actor catches up once");
            a.SetTint(1);
            var original=a.Instance;
            GraphicsDevice.Default.IsFrameActive=true;
            Reject(()=>new RigidActor(mid));
            Reject(()=>a.SwitchTo(mid));
            GraphicsDevice.Default.IsFrameActive=false;
            mid.Model.BlockTint=true;
            Reject(()=>a.SwitchTo(mid));
            mid.Model.BlockTint=false;
            mid.Model.FailCreation=true;
            Reject(()=>a.SwitchTo(mid));
            mid.Model.FailCreation=false;
            Reject(()=>a.SwitchTo(new RigidModel(new Model(5,1,"Run"),4096)));
            Check(ModelInstance.Live==2&&a.Instance==original&&!original.Disposed&&a.Tint==1,"failed LOD switches roll back");
            a.SwitchTo(mid);
            var replacement=a.Instance;
            a.SwitchTo(mid);
            Check(original.Disposed&&a.Instance==replacement&&replacement.Tint==1&&replacement.Budget==8192&&
                a.Rig==mid&&a.NormalizedTime==.5f&&replacement.Animator.Time==2&&replacement.Animator.Loop,
                "same phase at a different clip duration, tint, budget, no repeat swaps");
            a.Update(2,false);
            a.SwitchTo(far);
            Check(a.Instance.Animator.Time==0&&a.NormalizedTime==0&&a.Tint==1,"switch while culled");
            b.Stop();
            b.SwitchTo(mid);
            Check(b.Instance.Animator.Clip==null&&b.NormalizedTime==0,"rest pose survives LOD switch");

            var queue=new RigidModelBatch(2);
            var renderer=new Renderer();
            var x=new Transform();
            var y=new Transform();
            Check(queue.TryAdd(a,x)&&queue.TryAdd(b,y)&&!queue.TryAdd(a,y)&&queue.Count==2,"bounded queue");
            queue.Submit(renderer);
            Check(renderer.First==a.Instance&&renderer.Second==b.Instance&&renderer.Start==x&&renderer.End==y,
                "mixed levels and tints preserve order and world association");
            queue.Flush(renderer);
            Check(renderer.Calls==2&&queue.Count==0&&renderer.Instances![0]==null&&renderer.Worlds![1]==null,"AA replay and release");
            queue.Flush(renderer);
            Check(renderer.Calls==2,"empty batch");
            queue.TryAdd(a,x);
            renderer.Fail=true;
            Reject(()=>queue.Flush(renderer));
            Check(queue.Count==0&&renderer.Instances![0]==null,"failed draw releases references");
            renderer.Fail=false;
            Reject(()=>new RigidModelBatch(0));
            Reject(()=>new RigidModelBatch(129));
            using(var many=new RigidActor(new RigidModel(new Model(1,1){MeshCount=4096},4096)))
            {
                Check(queue.TryAdd(many,x)&&!queue.TryAdd(a,x)&&queue.Count==1,"submesh limit before native draw");
                queue.Clear();
            }
            a.Update(.1f);
            queue.TryAdd(a,x);
            queue.Flush(renderer);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<1000;i++)
            {
                a.SwitchTo(set.Select(60,a.Rig.Joints));
                a.Update(.02f);
                queue.TryAdd(a,x);
                queue.TryAdd(b,y);
                queue.Flush(renderer);
            }
            Check(before==GC.GetAllocatedBytesForCurrentThread(),"steady pose update and submission allocations");
            b.Dispose();
            Reject(()=>queue.TryAdd(b,y));
            Reject(()=>b.SwitchTo(near));
            Reject(()=>b.Speed=1);
        }
        Check(ModelInstance.Live==0,"all poses released");
        Console.WriteLine("Rigid actors passed shared geometry, independent pose, culling, hysteresis, rollback and allocation checks.");
    }
}
