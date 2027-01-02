using Dolphin.IO;
using Dolphin.Modules;
using Dolphin.Storage;
using Hypercube;

internal static class Program
{
    private static int Main()
    {
        var mount = LaunchContent.Mount("", new LaunchContentOptions {
            Fallbacks = new[] { new LaunchContentLocation(MountConfiguration.Disc()) }
        });
        if (!mount.Succeeded) return 1;
        using var content = mount.Content!;
        using var binding = ModuleLoader.UseContent(content);
        using (var scene = SceneModule.Load())
        {
            int capacity = scene.Capacity(9);
            System.Console.WriteLine("HYPERCUBE / SCENE.REL");
            System.Console.WriteLine("VERTICES 9  CAPACITY " + capacity);
            System.Console.WriteLine("CODE " + scene.Info.CodeSize + "  BSS " + scene.Info.BssSize);
            if (capacity != 12 || scene.Info.CodeSize <= 0 || scene.Info.BssSize < 0) return 2;
        }
        System.Console.WriteLine("SCENE UNLOADED");
        return 0;
    }
}

[RelocatableModule("scene")]
internal static class Scene
{
    [ModuleExport]
    internal static int Capacity(int count) => BufferGrowth.Next(0, count, 96);
}
