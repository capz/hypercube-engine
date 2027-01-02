# What Hypercube can reuse from AnimalTown

Start with **dynamic mesh growth**. Three renderers already work around the
same gap in one Hypercube method. Next, let streaming jobs share time and
memory limits. Both limits matter when a scene loads several kinds of assets at
once, even if each loader stays within its own budget.

These are proposals based on [AnimalTown at f11a034][game] and Hypercube at
`571d512`. [Engine boundaries](engine-boundaries.md) explains the division
between the SDK, engine and game. The [game source][services] already uses
`FrameRenderer`, `MeshBatch`, `DynamicMeshBuffer`, `SharedGraphicsResources`
and `CameraFrustum`. Build on those services.

## 1. Preserve vertices written during a rebuild

[`DynamicMeshBuffer.Reserve`](../src/Hypercube.GameCube/DynamicMeshBuffer.cs)
copies the last committed `Count` when it grows. Suppose the last mesh had
three vertices. The next mesh has six written so far and needs room for nine.
Growth loses vertices four through six. [`GeometryStaging.Reserve`][staging]
copies the prefix again for `WaterRenderer.Quad`, `WaterBedRenderer` and
`TerrainWalls`. A trail or particle renderer would hit the same case.

Add `mesh.ReserveForWrite(written, required)` to `Hypercube.GameCube`.
Validate the written count against the old capacity and the requested size.
On growth, copy the written vertices once. Keep `Reserve` and `Commit` semantics
for existing callers. Leave the game's separate archive arrays in place.

**First test** — Verify that all six distinct vertices survive growth to nine.
Also grow twice before the first commit, verify array reuse when
capacity suffices and reject requests above the ceiling. Then replace only
the dynamic branch of the three callers and compare rendered geometry.

## 2. Share a time budget across streaming jobs

[`TownGame.AdvanceResidency`][loop] runs before and after drawing.
[`VisualResidencyBudget`][time] lets buildings, terrain and actors spend a
combined 1,000 microseconds, excluding time spent drawing. Hypercube's
[`WorldStreamer.Pump`](../src/Hypercube.GameCube/WorldStreamer.cs)
starts a new timer per call. Its `PumpBudgetUs` limits the verification and
creation loop in `PumpWork`. Zero disables the time limit.

Offer a small `Hypercube.Core` budget that takes timestamps from the caller.
Reset it once per logical frame, charge elapsed work after each call and
pass the remainder to the next job. Keep the amount and job order configurable.
An exhausted budget should still allow completed transfers to be drained.
Keep this outside `IFrameScene.SubmitFramePart`, which can run twice for AA.

**Test** — After 700 microseconds of work, a draw of any length leaves 300.
If one indivisible upload overruns, report the overrun and start no optional
work until the next frame.

## 3. Reserve peak memory across independent loaders

[`ResourceScheduler`](../src/Hypercube.Core/ResourceScheduler.cs) tracks
published bytes. A replacement model can need staging data, new instances
and the old visible model simultaneously. [`VisualMemoryPressure`][pressure]
lets `ModelResidency`, `TerrainRenderer.Textures.cs` and `DroppedItemRenderer`
reserve their peaks against the same sample of free memory.

Extract the reservation rules into Core. A caller requests a ticket before
starting work. Cancellation releases the charge once work has drained.
Successful publication keeps it charged until a fresh allocator reading
accounts for the allocation. Reuse the [reservation checks][checks] for
overlapping requests, unavailable readings, stale tickets and failure backoff.
Test a model swap competing with a terrain upload.

Let DolphinDotNet expose allocator measurements and allocation failures.
Free bytes alone cannot guarantee a contiguous allocation. AnimalTown should
set the [800 KiB reserve][memory], choose essential assets and decide what
to release first. Avoid summing owner totals that include the same shared
texture.

## 4. Load selected atlas pages when a second consumer needs them

[`TextureCache.LoadAndDecode`][textures] uploads selected font pages and
[`UiAtlasBacking`][atlas] can restore a different selection from ARAM.
A sprite sheet could use the same mechanism. First try two overlapping
selections against [`SharedGraphicsResources`](../src/Hypercube.GameCube/SharedGraphicsResources.cs).
Key each page by source identity, format, sampling settings and page index.
Verify that releasing one selection leaves the shared page alive and that
an interrupted upload releases only its own acquisitions.

Keep package decoding in the SDK and glyph mapping in the game. Measure
peak MEM1 and bytes read separately. [`TextureAtlasStream`][stream] reads the
whole source to hash it, even when only one page reaches the GPU.

## Cases to keep local

* **Visibility and detail.** [`WorldObjectCandidates`][bins] preserves object
  order across spatial bins, but its bounds assume a cylindrical town.
  [`VillagerLod`][lod] ties thresholds to a fixed camera and authored assets.
  Try a flat scene with moving props before generalizing either algorithm.
* **Title and transitions.** DolphinDotNet owns REL linking and unloading.
  AnimalTown decides when title callbacks, save operations and graphics leases
  have finished. Exercise cleanup in a sample before adding a scene framework.
* **Native patches.** Route reusable allocator, card I/O and GX operations to
  DolphinDotNet. Keep `tools/patch-native.ps1`, town save formats, seasonal
  effects and menu styling out of engine packages.

[game]: https://github.com/capz/AnimalTown/tree/f11a034c33b72291cb07ffbf5d3819ec29cdd69e
[services]: https://github.com/capz/AnimalTown/tree/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube
[staging]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube/GeometryStaging.cs
[loop]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube/Program.cs#L637-L721
[time]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube/VisualResidencyBudget.cs
[pressure]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/shared/AnimalTown.Domain/VisualMemoryPressure.cs
[checks]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/tools/AnimalTown.Tools/MemoryQualificationChecks.cs
[memory]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/docs/game-memory.md
[textures]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube/TextureCache.cs#L115-L161
[atlas]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/game/AnimalTown.GameCube/UiAtlasBacking.cs
[stream]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/shared/AnimalTown.Domain/TextureAtlasStream.cs
[bins]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/shared/AnimalTown.Domain/WorldObjectCandidates.cs
[lod]: https://github.com/capz/AnimalTown/blob/f11a034c33b72291cb07ffbf5d3819ec29cdd69e/shared/AnimalTown.Domain/VillagerLod.cs
