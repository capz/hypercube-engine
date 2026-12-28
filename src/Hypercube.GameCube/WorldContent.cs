using Dolphin.IO;
using Dolphin.Storage;

namespace Hypercube.GameCube;

/// <summary>Keep the returned content alive until the packed world and its streams are closed.</summary>
public static class WorldContent
{
    public static LaunchContentLocation[] Fallbacks(string directory)
    {
        var loose=LaunchContentLocation.AppFallbacks(directory);
        var locations=new LaunchContentLocation[loose.Length+1];
        locations[0]=new LaunchContentLocation(MountConfiguration.Disc());
        for(int i=0;i<loose.Length;i++)locations[i+1]=loose[i];
        return locations;
    }

    private static bool HasWorld(LaunchContent content)
        =>Dolphin.IO.File.Exists(content.GetPath("world.hcp"));

    /// <summary>Look in the disc root first, then the named folder on each supported app volume.</summary>
    public static LaunchContent Mount(string directory="hypercube")
    {
        var result=LaunchContent.Mount("",new LaunchContentOptions {
            Fallbacks=Fallbacks(directory), Validate=HasWorld
        });
        if(!result.Succeeded)
            throw new System.IO.IOException("Could not load world.hcp from the disc or "+directory+"/ on an app volume ("+(int)result.Failure+").");
        return result.Content!;
    }
}
