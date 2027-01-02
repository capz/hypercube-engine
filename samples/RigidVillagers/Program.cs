using Dolphin.Diagnostics;
using Dolphin.Graphics;
using Dolphin.Input;
using Dolphin.Storage;
using Hypercube;
using Hypercube.GameCube;

// Two close actors, four medium and ten distant. No character data is
// distributed with the sample. See docs/rigid-models.md for export settings.
internal static class Program
{
    private const int Copies = 16;

    private static Vector3 Position(int i)
    {
        if (i < 2) return new Vector3((i - .5f) * 1.14f, 0, 0);
        if (i < 6) return new Vector3((i - 3.5f) * 1.01f, 0, -1.65f);
        return new Vector3((i - 10.5f) * .66f, 0, -4.7f);
    }

    private static Mesh Ground()
    {
        var grass = new Color32(149, 194, 118);
        var shade = new Color32(93, 150, 94);
        var v = new VertexPositionColor[6 + Copies * 36];
        int at = 0;
        foreach (int i in new[] { 0, 1, 2, 2, 3, 0 })
            v[at++] = new VertexPositionColor(new Vector3(i == 1 || i == 2 ? 32 : -32, -.02f, i > 1 ? 32 : -32), grass);
        for (int i = 0; i < Copies; i++) {
            var p = Position(i);
            for (int j = 0; j < 12; j++) {
                v[at++] = new VertexPositionColor(p, shade);
                for (int k = j; k <= j + 1; k++) {
                    double a = k * Math.PI / 6;
                    v[at++] = new VertexPositionColor(new Vector3(p.X + .29f * (float)Math.Cos(a),
                        0, p.Z + .19f * (float)Math.Sin(a)), shade);
                }
            }
        }
        return Mesh.Create(v);
    }

    private static int Main()
    {
        DebugOverlay.TextVisible = false;
        var device = GraphicsDevice.Default;
        var renderer = new Renderer(device, Copies);
        var camera = new Camera(32, 4f / 3, .1f, 60);
        camera.LookAt(new Vector3(0, 1.96f, 4), new Vector3(0, .48f, -1.46f), new Vector3(0, 1, 0));
        using var ground = Ground();
        var groundMaterial = new Material { Cull = CullMode.None };
        var identity = new Transform();

#if EMBED_RIGS
        using var near = Model.FromPackage(RigPackages.Near());
        using var mid = Model.FromPackage(RigPackages.Mid());
        using var far = Model.FromPackage(RigPackages.Far());
#else
        if (!Storage.Mount(StorageDevice.SdSerialPort2)) return 1;
        using var near = Model.FromPackage(File.ReadAllBytes("sd:/actor_GX10.dndmodel"));
        using var mid = Model.FromPackage(File.ReadAllBytes("sd:/actor_GX5.dndmodel"));
        using var far = Model.FromPackage(File.ReadAllBytes("sd:/actor_GX1.dndmodel"));
#endif
        var worlds = new Transform[Copies];
#if RIGID_CONTROL
        var actors = new ModelInstance[Copies];
#else
        const int budget = 768 * 1024;
        var levels = new RigidLodSet(new RigidModel(near, budget), new RigidModel(mid, budget),
            new RigidModel(far, budget), new RigidLodPolicy(5, 7, .2f));
        var actors = new RigidActor[Copies];
        var batch = new RigidModelBatch(Copies);
#endif
        for (int i = 0; i < Copies; i++) {
            var p = Position(i);
            double angle = .31 * Math.Cos(i * 3.7);
            worlds[i] = new Transform { LocalPosition = p,
                LocalRotation = new Quaternion(0, (float)Math.Sin(angle), 0, (float)Math.Cos(angle)) };
            float phase = (i * 7 % 16) / 16f;
            float speed = .73f + .11f * (i % 6);
#if RIGID_CONTROL
            var model = i < 2 ? near : i < 6 ? mid : far;
            var actor = model.CreateInstance();
            actor.Animator.Play(model.Animations[0].Name, true);
            actor.Animator.Seek(phase * model.Animations[0].DurationSeconds);
            actor.Animator.SetSpeed(speed);
#else
            var actor = new RigidActor(levels.Select(4 - p.Z));
            actor.Play(actor.Rig.Model.Animations[0].Name);
            actor.SeekNormalized(phase);
            actor.Speed = speed;
#endif
            actors[i] = actor;
        }
#if VERIFY_RIGID
#if RIGID_CONTROL
        const int expected = 16;
#else
        const int expected = 5;
#endif
        bool checkedDraw = false;
#endif
        while (true) {
            Controller.Update();
            if (Controller.GetState(0).B.WasPressed) break;
            for (int i = 0; i < Copies; i++) {
#if !FREEZE_POSE
                actors[i].Update(1f / 60);
#endif
#if !RIGID_CONTROL
                if (!batch.TryAdd(actors[i], worlds[i])) return 2;
#endif
            }
            device.BeginFrame(new Color32(147, 211, 240));
            renderer.Begin3D(camera);
            renderer.DrawMesh(ground, groundMaterial, identity);
#if VERIFY_RIGID
            var before = GpuProfiler.Snapshot();
#endif
#if RIGID_CONTROL
            for (int i = 0; i < Copies; i++) renderer.DrawModel(actors[i], worlds[i]);
#else
            batch.Flush(renderer);
#endif
#if VERIFY_RIGID
            if (!checkedDraw) {
                var after = GpuProfiler.Snapshot();
                if (after.DrawSubmissions - before.DrawSubmissions != expected)
                    throw new InvalidOperationException("Unexpected actor draw count");
                checkedDraw = true;
            }
#endif
            renderer.End3D();
            device.EndFrame();
        }
        for (int i = 0; i < Copies; i++) actors[i].Dispose();
        return 0;
    }
}
