# NuGet distribution

The package IDs are **Capz.Hypercube.Core** and **Capz.Hypercube.GameCube**.
The generic HyperCube.Core ID belongs to an unrelated project. Assembly names
and namespaces remain Hypercube.Core / Hypercube and Hypercube.GameCube.
Both packages declare GPL-2.0-only, matching DolphinDotNet.

Core is a portable .NET 8 library. GameCube adds the engine's graphics and
streaming adapters and depends on Core plus a specific published
DolphinDotNet.GameCube version. The DolphinDotNet MSBuild SDK/compiler is a
separate application requirement; it is not copied into an engine library nupkg.
`Directory.Build.props` pins the package dependency version to
`DolphinDotNet.GameCube` **0.7.0**. The matching compiler/runtime
source is **0c303170b530e8d0a3a8bcd6a218d14c2539e730**, also pinned in
`.sdk-revision` for source validation. Ordered passes retain their native SDK
backend by default; the portable comparison remains available through
`HypercubeNativePasses=false`.

SDK 0.7.0 requires DNDM v3. Rebuild model packages with the matching
DolphinDotNet.Assets tool. The native compiler selects modules from reachable
managed calls. Consumers that also compile custom C can request additional
modules with `DndNativeFeatures`.

### Optional GameCube REL modules

A game can declare a `[RelocatableModule]` and call Hypercube code from
its exported methods. The compiler keeps Hypercube in the resident DOL and
places eligible game methods in `modules/<name>.rel`. Games without modules
keep their existing deployment layout. The [external consumer fixture](../tests/fixtures/sdk_module_consumer.cs)
uses only the engine package and the SDK. It calls `BufferGrowth.Next` across
that boundary and reads the loaded module's code and BSS sizes. The native
fixture enables `DndSampleControls` so you can read `SCENE UNLOADED` and
`MANAGED MAIN: OK` in Dolphin before pressing START to exit.

For a module game, deploy the DOL and matching `modules/` directory together.
Bind the selected content mount for the lifetime of the game loop and
release graphics resources before disposing the owner. See the
[SDK module guide](https://github.com/capz/DolphinDotNet/blob/0c303170b530e8d0a3a8bcd6a218d14c2539e730/docs/gamecube-rel-modules.md).

### Other SDK capabilities

The SDK provides `Dolphin.IO.LaunchContent` to resolve and mount content from
the incoming GameCube launch device and directory, with explicit fallback
locations and an application identity validator. AnimalTown can use this SDK
API for its standalone Dolphin Depot app profile. The relocated package consumer
builds and AOT-bundles a content resolver with a validator and generation-bound
file access, and checks that the SDK captures launcher arguments before managed
startup. See the [SDK launch-content contract](https://github.com/capz/DolphinDotNet/blob/0c303170b530e8d0a3a8bcd6a218d14c2539e730/docs/launch-context.md)
for source selection, ownership and emulator limitations.

Existing native ordered passes, rendering, full-resolution AA and scrolling
water material capabilities remain in the same exact SDK dependency closure.
The relocated consumer builds these APIs with a single engine reference and no
runtime override or NU1608 suppression.

The SDK also separates asynchronous DNMD loading from source-format dispatch.
Applications that load only cooked DNMD models can discard the FBX, glTF and OBJ
importer code and tables from their AOT executables. Source-format importers
remain available to applications that call them; loading APIs, cancellation and
native memory budgets are preserved.

AnimalTown must pin a verified, published engine preview containing this SDK
dependency before consuming the combination. Engine previews are published only
by the existing release workflow after its publication trigger; this update
does not reserve a future package number or publish an unverified package.

## Build and test without publishing

```sh
python3 eng/pack.py --version 0.1.0-preview.1
python3 tests/nuget_consumer.py --workspace '/tmp/external engine consumer' --native
```

The packer builds against the public SDK package, checks package IDs, versions,
license/readme/PDB contents and dependency metadata, and emits packages.json with
the source commit. It fails on an accidental source-checkout SDK dependency.
The consumer relocates the nupkgs, uses an isolated NuGet cache outside the
repository, executes Core, then builds the Rendering sample and water-material consumer through PackageReference
and the published DolphinDotNet SDK. It verifies transitive dependencies, confirms the SDK packages match the reviewed
source revision in `.sdk-revision`, and checks AOT bundling and, with --native,
actual Rendering, launch-content and water DOL/ELF output. No SDK source checkout is
needed to consume the packages.

## Publish

The NuGet preview workflow verifies packages and native consumption before an
upload. PRs only verify. Explicit `nuget-preview-*` tags request preview
publication, including before the packaging PR is merged; manual publish=true
is restricted to main. Versions are `0.1.0-preview.RUN.ATTEMPT`; rerunning
verification produces a new version. Both packages from a run share the version.
The publishing job downloads the exact verified artifacts rather than rebuilding.
Retrying only publication reuses those artifacts and skips existing versions,
so a partial upload can resume without failing on the first package again.

Trusted publishing needs a policy on NuGet.org for account **capz**:

- Repository owner: capz; repository: hypercube-engine.
- Workflow: nuget-preview.yml; environment: nuget-preview.
- Authorize both new Capz.Hypercube package IDs (and their ownership/creation).

GitHub OIDC supplies a short-lived publishing credential through NuGet/login.
No API key belongs in source, chat, or the engine packages. Repository environment
protection, if configured by its owner, still applies. A missing NuGet trusted
publisher policy blocks the publish job even when GitHub tests pass. The workflow
cannot create that external account policy on its own.

Application consumption:

```xml
<Project Sdk="DolphinDotNet.Sdk/SDK_VERSION">
  <ItemGroup>
    <PackageReference Include="Capz.Hypercube.GameCube" Version="ENGINE_VERSION" />
  </ItemGroup>
</Project>
```

Use the SDK version pinned by that engine release. Desktop applications need
only Capz.Hypercube.Core and the normal Microsoft.NET.Sdk.

### Packed world discovery

`WorldContent.Mount()` checks `dvd:/world.hcp` first. If unavailable, it
checks `hypercube/world.hcp` on SD2SP2, Slot B, GC Loader, FlippyDrive SD,
Slot A and Wiikey/Wasp Fusion in SDK order. Pass another relative directory
to change the loose installation folder. Keep the content session alive
until the world closes.

```csharp
using var content = WorldContent.Mount();
using var world = new PackedWorld(content.GetPath("world.hcp"));
```
