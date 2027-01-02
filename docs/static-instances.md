# Repeated static geometry on GameCube

Register a mesh once. Before the first frame, prepare its GX commands under an
explicit byte limit. Supply one pose for each visible object as usual.

```csharp
var batch = new MeshBatch(30, 1, 1);
int prop = batch.RegisterMesh(rock);
int surface = batch.RegisterMaterial(rockMaterial);
int copies = batch.PrepareInstances(prop, surface, 24 * 1024);
```

Reserve the same capacity on the renderer. Submit with `TryAdd` and call
`Flush` inside the 3D pass. For existing arrays, use the static overload
`MeshBatch.PrepareInstances(rock, rockMaterial, budget)` and pass consecutive
copies to `Renderer.DrawMeshes`.

| Returned copies | Execution |
|---|---|
| 0 | Existing renderer. Preparation is optional. |
| 1 | Replay the single-copy display list once for each world matrix. |
| 10 | Each group of ten uses a matrix palette. The tail uses single copies. |

Preparing a palette enables stable grouping by mesh within each opaque
material and tint group in that batch. The caller must allow opaque
reordering, including for coplanar objects. The array overload preserves
input order. Mixed cull directions break up groups. Lit materials, generated
UVs and varying colors multiplied by a non-white tint retain ordinary drawing.
Use a separate mesh for ordered material passes.

Each mesh owns its commands. Include the difference in `Mesh.NativeBytes`
in residency accounting and allow for allocator overhead. The command
budget covers both aligned lists. Dynamic updates with the same topology
can reuse the lists. Changing the number of texture sets or moving between
uniform and varying colors can disable replay until the layout matches again.
No instance geometry is duplicated. GX still transforms and rasterizes every
visible copy, so cull objects before submitting them.

## Reproduce the 30-rock comparison

Build [StaticInstances](../samples/StaticInstances/Program.cs) with the pinned SDK.
Use `-p:InstanceControl=true` to build the ordinary-draw control. Run each
DOL in Dolphin or on a GameCube. Press B to exit. The sample checks the
change in the SDK submission and triangle counters around the rock batch
on its first frame, excluding the ground and shadows.

| Build | GX rock primitives | Rock triangles | Extra command storage |
|---|---:|---:|---:|
| Control | 30 | 3,000 | 0 |
| Prepared | 3 | 3,000 | 22,848 bytes |

Each rock has 100 triangles and three 16-bit indices per corner. The
single-copy list uses 1,824 bytes. The palette list adds a one-byte matrix
selector per corner and uses 21,024 bytes. These counts describe the
command stream. Frame-time effects depend on the scene and hardware.
