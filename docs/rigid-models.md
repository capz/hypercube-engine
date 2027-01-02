# Rigid animation on GameCube

One resident model supplies the vertices, textures, clips and display lists for
all its actors. Each actor has its own pose, clock, tint and world transform.
DolphinDotNet samples the joints on the CPU. GX transforms each vertex using
the joint index in the shared command stream. Actors need no per-instance
buffer of transformed positions and normals.

## Authoring

Export the rigid levels as separate DNDM v3 packages from Texel GX.
Each vertex must have exactly one joint with full weight. Check elbow, hip
and knee bends in motion. A triangle spanning multiple joints can stretch.
Use matching clip names across levels and compatible tint slots. Keep joint
and object scales uniform for consistent lighting.

| Level | Texel GX joints | Maximum compatible actors per opaque GX primitive |
| --- | --- | ---: |
| Near | Torso, Head, LeftArm, LeftForeArm, RightArm, RightForeArm, LeftUpLeg, LeftLeg, RightUpLeg, RightLeg | 1 |
| Medium | Torso, LeftArm, RightArm, LeftUpLeg, RightUpLeg | 2 |
| Far | Torso | 10 |

Each level has its own geometry budget. Cutting bones alone preserves the
triangle count. Simplify the distant mesh too, especially when using the
ten-copy list. The runtime works with other joint names. Socket indices
are local to each package.

The table shows the default mapping. For custom exports, pass the ordered
joint counts from Texel GX and one distance between each pair of levels.
For example, use `new RigidLodPolicy(new[]{10,8,5,3,1}, new[]{5f,10f,15f,20f}, 0.5f)`
with `new RigidLodSet(models, policy)`. Counts must decrease strictly and fit
the ten GX matrix slots. One to five levels are supported. A single level
uses an empty distance array. Texture resolution is baked into each file.
The maximum number of compatible actors per primitive is ten divided by
the joint count, rounded down. Use `CopiesPerPalette` for the prepared limit.

## Prepare and submit

Use `Hypercube`, `Hypercube.GameCube` and `Dolphin.Graphics`. Load each
`Model` once with `Model.LoadAsync` or `Model.FromPackage`. Before creating
instances, grant each model a bounded amount of its native budget for GX
commands. The caller owns the models and disposes them after all actors.

```csharp
var near = new RigidModel(closeModel, closeCommandBudget);
var medium = new RigidModel(midModel, midCommandBudget);
var far = new RigidModel(farModel, farCommandBudget);
var levels = new RigidLodSet(near, medium, far, new RigidLodPolicy(10, 25, 1));
using var first = new RigidActor(near);
using var second = new RigidActor(near);
first.Play("Walking");
second.Play("Walking");
second.SeekNormalized(.5f);
var renderer = new Renderer(device, 32);
var batch = new RigidModelBatch(32);
```

The example thresholds are in scene units. The last argument adds a one-unit
hysteresis band on each side of both boundaries. Pass zero previous joints for
the initial selection. To stream levels independently, call
`RigidLodPolicy.Select(distance, previousJoints)` and switch only when
the desired model is resident. A single level also works without a policy.

Prepare each visible actor **between frames**. Use application visibility
tests or `CameraFrustum.Sphere` with conservative animated bounds. A culled
actor still advances its clock. Its next visible update evaluates one pose
at the current time. Use `Update(0)` to catch up without advancing further.

```csharp
// Repeat for each actor. Keep transforms and instances alive through submission.
if (visible)
    actor.SwitchTo(levels.Select(distance, actor.Rig.Joints));
actor.Update(deltaSeconds, visible);
if (visible && !batch.TryAdd(actor, world))
    throw new InvalidOperationException("Reserve another visible actor batch.");
```

Call `batch.Flush(renderer)` inside an active 3D pass. For full-resolution
AA use `batch.Submit(renderer)` in each frame part and `batch.Clear()` after
the last one. Update simulation and poses only once. The batch borrows both
instances and transforms until cleared. Finish the frame before switching,
changing pose, or disposing actors.

Use `Play(name, loop)`, `SeekNormalized(phase)`, `Speed` (zero pauses),
`Stop()` and `SetTint(slot)` on the actor. Access `actor.Instance` for
node transforms and procedural offsets. Driving its SDK animator directly
would bypass the actor's clock. A successful switch retains clip, phase,
speed and tint. Reapply any level-specific socket offsets to the new pose.
If the new package lacks the current clip or tint, or its instance cannot
be allocated, the original instance remains usable.

## Limits and costs

- Reserve the same capacity on `Renderer` as on `RigidModelBatch`. Each
  submission accepts at most 128 objects and 4,096 total mesh entries.
  `TryAdd` returns false without modifying the queue if either limit is
  reached. The SDK orders blended meshes globally within each submission.
  Splitting a submission can change alpha order.
- Opaque instances need a common model, submesh, tint and compatible winding
  to share a palette. Different animations and orientations are fine.
  `CopiesPerPalette` reports the prepared maximum. Partial groups and
  incompatible runs draw singly. Multiple meshes require separate draws.
- The model owns all commands. Charge the change in `Model.NativeBytes`
  once and each `actor.Instance.NativeBytes` separately. Account for the
  old and replacement poses overlapping briefly during a level change.
  Repeated updates, visibility tests and batch reuse need no new managed
  objects. Preparing a level or changing levels can allocate.
- `RigidModel` requires enough command storage for at least one display
  list per mesh. If grouped commands exceed the budget, the SDK can
  keep only the single-copy lists. Unsupported skinning or insufficient
  space for even the single lists causes preparation to fail before any
  actor is created. Keep [static prop instancing](static-instances.md)
  for unskinned scenery.

## Choosing a command budget

The SDK stores a single-copy list for every mesh. For eligible opaque
meshes it can add a second list containing a full palette of copies. Estimate
each list in bytes with `roundUp32(3 + 3 * triangles * copies * (1 + 2 * attributes))`.
Count position, a normal for lighting, color when it varies by vertex and
UV for a texture or combiner. Leave room for model and mesh metadata and
allocation overhead. Each list must fit 65,535 indices. A ten-copy list
therefore fits at most 2,184 triangles per mesh.

For example, one opaque mesh with 1,000 triangles, lighting, a texture
and constant color needs 21,024 bytes for the single-copy list. A ten-copy
list adds 210,016 bytes. If only three copies ever appear together, that
extra list will never run. Use a smaller command budget for that model
and check `CopiesPerPalette` and `Model.NativeBytes` after preparation.
Single-copy lists still use GX skinning and share geometry across actors.

## Run the 16-actor sample

Use a roughly one-unit tall character, feet at the origin, with a looping
first clip at all three levels. The sample uses the first clip on each
model and offsets the actors' starting phase, speed and facing. Press B to
exit. No character data is included in this repository.

Follow the [source build instructions](../README.md#build). For an SD2SP2
build, name the three files exported by Texel GX (LOD 0, 1 and 2, respectively)
`actor_GX10.dndmodel`, `actor_GX5.dndmodel` and
`actor_GX1.dndmodel` and put them in the card root. Then run

```sh
dotnet build samples/RigidVillagers -c Release -p:DndBuildNative=true
```

For a standalone Dolphin demo, embed the three exports in the executable.
The script finds the sibling files by suffix. Rerun it after re-exporting.
The extra package bytes are part of this test DOL. The SD build avoids them.

```sh
python3 samples/RigidVillagers/embed.py /path/to/actor_LOD0.dndmodel
dotnet build samples/RigidVillagers -c Release -p:DndBuildNative=true \
  -p:RigidPackages=obj/RigPackages.g.cs
```

- Add `-p:RigidControl=true` to use ordinary SDK CPU skinning.
- Add `-p:FreezePose=true` to compare matching frames.
- Add `-p:VerifyRigid=true` for one opaque mesh per level, with room for
  full grouped lists and matching materials. The first frame checks five
  actor draws (two singles, two pairs and one group of ten) or sixteen in
  the CPU build. Ground and contact shadows are excluded.

## Measured example

The 64-bit native host counters for a 2,183-vertex, 2,064-triangle textured
test model gave these results. The test deliberately kept the same mesh at
all three levels to isolate the skinning and command costs.

| Joints | Actors | CPU bytes per instance | GX bytes per instance | Added shared bytes at full grouping |
| ---: | ---: | ---: | ---: | ---: |
| 10 | 2 | 55,880 | 2,056 | 43,424 |
| 5 | 4 | 54,536 | 1,352 | 130,144 |
| 1 | 10 | 53,448 | 776 | 476,896 |

Across the three resident levels and 16 actors, 768 KiB per model allowed
full grouping and reduced native bytes from 1,637,080 to 1,440,440. A
64 KiB limit per model kept single-copy lists and saved 716,832 bytes at
the cost of 16 actor draws. These counters exclude managed memory and can
differ on the 32-bit console. They do not measure frame time.

For a unique villager, start with a single-copy budget. Add grouped lists
only for frequently repeated models. Reduce distant triangle counts to
make the most of the ten-copy case.

### Static cost of the sample

For the same frozen poses and embedded assets, the GameCube link reports
3,441,284 static bytes for the grouped build and 3,381,348 for the CPU
build, including a 2 MiB managed heap in both. The 59,936-byte difference
includes the SDK's 32 KiB sorting table. It holds up to 4,096 mesh entries
and is shared with ordinary batched model draws. Games already using that
submission path already pay for the table. Include this static cost when
planning MEM1 in addition to the native model and actor allocations.
