# What would have to survive Hypercube's removal?

**AnimalTown needs six capabilities from Hypercube.** They cover frame replay, culling, dynamic geometry, opaque batching, texture ownership and water motion. The larger world streaming experiment has its own consumers and tests. It can live independently of the game.

I would keep Hypercube available during a migration. If the goal is to remove a dependency, move the six capabilities first and preserve the streaming work as an optional library with its tools. If the goal is more GameCube memory, measure the linked game first. DolphinDotNet compiles reachable methods, so dropping a package that contains unused classes can save little or nothing.

This is a source inventory of [Hypercube 571d512](https://github.com/capz/hypercube-engine/tree/571d512833688e23fe39d80272804aae90fb9b36) and [AnimalTown f11a034](https://github.com/capz/AnimalTown/tree/f11a034c33b72291cb07ffbf5d3819ec29cdd69e). It describes a possible migration. For the other direction, see [what AnimalTown could contribute](game-reuse.md).

## What ships

[eng/pack.py](../eng/pack.py) builds two NuGet libraries. The console package depends on the portable package and [DolphinDotNet.GameCube 0.6.0](https://github.com/capz/DolphinDotNet/tree/b4fc187b431cbe56cfc662d2fe9c93e6ab59fb27). The application selects the matching DolphinDotNet build SDK separately. The AnimalTown revision above records the callers before the package update.

| Package | Public surface | Direct names in AnimalTown |
| --- | --- | --- |
| [Capz.Hypercube.Core](../src/Hypercube.Core) | 33 portable .NET 8 types, including policies, data structures and math | `CameraFrustum`, `BufferGrowth`, `ResourceLease` |
| [Capz.Hypercube.GameCube](../src/Hypercube.GameCube) | 16 types adapting those policies to DolphinDotNet | `IFrameScene`, `FrameRenderer`, `DynamicMeshBuffer`, `MeshBatch`, `SharedGraphicsResources`, `ScrollingTextureLayer` |

These counts compare top-level public declarations against C# references in AnimalTown's `game/` and `shared/` trees. They exclude unused imports, comments and unrelated names such as `NativeShadows.CloudMask`. Internal dependencies still matter. For example, `MeshBatch` needs the portable draw queue even though AnimalTown never names it.

## Six replacements for AnimalTown

The destinations below are recommendations. Linked files are the current implementations. Game file names refer to [AnimalTown.GameCube](https://github.com/capz/AnimalTown/tree/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube) unless marked [Domain](https://github.com/capz/AnimalTown/tree/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/shared/AnimalTown.Domain).

| Capability and caller | Destination if Hypercube goes away | Behavior to preserve |
| --- | --- | --- |
| [FrameRenderer.Draw and IFrameScene](../src/Hypercube.GameCube/FrameRenderer.cs) in `Program.cs`, title, loading, profile, splash and travel screens | DolphinDotNet graphics, beside `GraphicsDevice.NextFramePart` | Begin once, replay prepared drawing for every antialiasing band, end once. Input, simulation and resource changes stay outside replay. Test both normal and full-resolution AA. |
| [CameraFrustum](../src/Hypercube.Core/CameraFrustum.cs) in Domain's `RenderView.cs` and `InteriorCamera.cs` | Portable math library or Domain, keeping the server free of graphics dependencies | Retain sphere and axis-aligned box tests. The game supplies its curved-world projection, aspect ratio and 0.025 m sphere margin. Test indoor and outdoor visibility at screen edges. |
| [DynamicMeshBuffer](../src/Hypercube.GameCube/DynamicMeshBuffer.cs) and [BufferGrowth.Next](../src/Hypercube.Core/RenderCounters.cs) in `TerrainWalls.cs`, water renderers and `DroppedItemRenderer.cs` | DolphinDotNet graphics, alongside `DynamicMesh` | Preserve capacity limits, revision checks and the written vertex prefix. Current `Reserve` copies the last committed count. Keep `GeometryStaging.Reserve` until a test covers growth halfway through a longer rebuild. Measure peak memory while replacing a buffer. |
| [MeshBatch](../src/Hypercube.GameCube/MeshBatch.cs) in `BoxBatch.cs` | Optional rendering helpers above the SDK's `Renderer.DrawMeshes` | Carry [OpaqueDrawQueue](../src/Hypercube.Core/OpaqueDrawQueue.cs), pose and instance snapshots. Group by material and tint, preserve order within each group and flush at 128 or at pass boundaries. Leave transparent draws in authored order. |
| [SharedGraphicsResources](../src/Hypercube.GameCube/SharedGraphicsResources.cs) and [ResourceLeases](../src/Hypercube.Core/ResourceLeases.cs) in `TextureCache.cs` | Optional resource library with a GameCube adapter | Preserve one owner per texture page, byte charges, stale lease rejection, frame pins and cleanup after partial registration. AnimalTown keeps cache keys, reference policy and eviction order. Test retirement after GPU completion. |
| [ScrollingTextureLayer](../src/Hypercube.GameCube/ScrollingTextureLayer.cs) in `WaterMaterial.cs` | Keep the two layers in AnimalTown. Share [MaterialMotion.Offset](../src/Hypercube.Core/MaterialMotion.cs) if another game needs it. | Update primary and secondary UV transforms independently without rebuilding geometry. Test negative speed and wraparound. |

**The [earlier adoption table](https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/docs/nuget-rendering-services.md) overstates three dependencies.** In this game revision, `CloudShadows.cs` uses `NativeShadows`, terrain uses `TerrainMeshCache.Commit` and `NativeFrame.Recycle`, and the rendering calls omit counters. Moving Hypercube's cloud layer, indexed cache or telemetry would leave those paths unchanged. The [game's release check](https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/tools/check-runtime.py) actively checks for unwanted instrumentation.

### Repeated static geometry

The [static instance sample](static-instances.md) shows a useful split in responsibilities. DolphinDotNet owns the GX matrix palette and display lists. Hypercube's `MeshBatch.PrepareInstances` selects which meshes to prepare and can group opaque instances by mesh. Keep that policy alongside batching. Leave the memory limit and permission to reorder objects with the game. The sample reduces 30 rock submissions to three using 22,848 extra command bytes. Measure the effect on frame time before spending that memory in a game. AnimalTown's existing `BoxBatch` needs the ordinary path.

## Other published functionality

| Area | What exists and where it belongs |
| --- | --- |
| Static world packs | Keep [AssetCatalog](../src/Hypercube.Core/AssetCatalog.cs), binary decoding, CRC checks, record lookup and [PackedWorld](../src/Hypercube.GameCube/PackedWorld.cs) with an optional HCPK library. The catalog accepts v1 and v2. The world reader expects a 32-byte v1 header and bootstraps coarse textures and geometry. |
| Visibility and readiness | Keep [SceneTree](../src/Hypercube.Core/SceneTree.cs), [Visibility](../src/Hypercube.Core/Visibility.cs), `ScenePolicy` and `CellReadiness` with that library or its validation scene. The tree has 85 nodes covering 24 active cells. Occlusion assumes a particular camera and an opaque rectangular face. Movement requires both collision and coarse visuals. Higher detail can arrive later. |
| Streaming and residency | Keep [WorldStreamer.Pump](../src/Hypercube.GameCube/WorldStreamer.cs), [ResourceScheduler](../src/Hypercube.Core/ResourceScheduler.cs), `DemandPlan` and `StreamingBufferPolicy` together. They prioritize requests, batch reads and bound validation and creation work. `TexturePool` tracks reusable double buffers and GPU use. `AramCache` handles optional cold storage. DolphinDotNet already supplies `AssetStream`, native buffers, `StreamingTexture` and ARAM transfers. |
| Progressive textures | Preserve [texture families](../src/Hypercube.Core/TextureFamilies.cs) and [LOD policy](../src/Hypercube.Core/TextureLodPolicy.cs) with the v2 tools. They model authored levels, UVs, projected size and demand shared by consumers. Treat integration into the v1 world streaming loop as separate work. |
| Other drawing helpers | Keep [IndexedMeshCache](../src/Hypercube.GameCube/IndexedMeshCache.cs) as an optional revision cache. Use SDK `MeshPasses` for the default [ordered passes](../src/Hypercube.GameCube/OrderedMeshPasses.cs) path and preserve the portable path as a comparison test. [CloudShadowLayer](../src/Hypercube.GameCube/CloudShadowLayer.cs) and `CloudMask` belong in an effect example or optional library. |
| Profiling | Keep `FrameMetrics`, `FrameProfile`, `RenderCounters`, `TelemetryRuns` and [RenderTelemetry](../src/Hypercube.GameCube/RenderTelemetry.cs) with opt-in diagnostics. The SDK supplies GPU snapshots and wait times. The harness owns phase definitions, quality comparisons and telemetry display. |

## Tools and samples worth preserving

- **Asset tools.** [mesh.py](../tools/hypercube/mesh.py) imports OBJ, glTF and GLB, repairs, clips, simplifies and clusters static meshes. [build_assets.py](../tools/build_assets.py) produces the v1 world, data disc and report. [build_texture_pack.py](../tools/build_texture_pack.py) imports SDK texture levels into v2. Keep the packers and readers versioned together with their corruption fixtures.
- **Console validation.** [Validation](../samples/Validation) exercises streaming under different budgets and faults. Its `WorldContent` helper implements a disc-first search for `world.hcp` over SDK `LaunchContent`. Keep that search policy with the sample. [Rendering](../samples/Rendering) exercises drawing and counters. Preserve both alongside [Dolphin validation](../tools/dolphin_validation.py), the host tests and [measurement history](measurements). The [rendering design](README.md) also contains proposals beyond these implementations.

## Retirement order

1. **Prove replacements before repointing the game.** Start with frame replay, then the geometry and texture owners that can affect correctness and peak memory. Move their [host tests](../tests) alongside them. Run the same rendering cases with counters disabled. Keep the portable and GameCube dependencies separate.
2. **Remove both references in a trial branch.** Update the Domain and game project files, lockfiles, [package resolution](https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/tools/resolve-packages.ps1) and build revision records. Audit the Hypercube splash, Depot payload allowlist and license notices together. Retain required attribution for moved code.
3. **Compare like-for-like builds.** Check disc and standalone boots, title returns, water and terrain, save and updater staging against the [800 KiB native reserve](https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/docs/game-memory.md). Compare linked sections, peak allocations and frame times on the same scenes. Keep the old packages available until other consumers have a documented migration path.
