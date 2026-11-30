// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads the command line and runs the command: <c>build</c> or <c>watch</c>.
/// </summary>
internal static class CommandLine
{
    public const int ExitSuccess = 0;
    public const int ExitAssetsFailed = 1;
    public const int ExitUsage = 2;

    private const string Usage = """
        Assetyard builds a game's assets from their sources.

        Usage:
          assetyard build [folder]    Build every asset once
          assetyard watch [folder]    Build every asset, then each one again when its source changes, until Ctrl+C

        Asset sources are in an AssetSources folder next to a game's .csproj, and are built into the Assets folder next to it,
        keeping their subfolders. [folder] is that project folder, or any folder above it: every AssetSources folder inside is
        built. It defaults to the current folder.

        Assets:
          Shaders    HLSL files named <name>.vert.hlsl, <name>.frag.hlsl or <name>.comp.hlsl, built to <name>.<stage>.spv
                     (Vulkan), .msl (Metal), .dxil (Direct3D 12) and .json (the resource counts SDL needs). Other .hlsl and
                     .hlsli files can be included with #include, by a path relative to the shader (or to the including file);
                     changing one rebuilds every shader in its AssetSources folder.
        """;

    public static int Run(string[] args)
    {
        if (args.Length is < 1 or > 2 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return args.Length == 1 && args[0] is "-h" or "--help" or "help" ? ExitSuccess : ExitUsage;
        }

        var folder = Path.GetFullPath(args.Length == 2 ? args[1] : Directory.GetCurrentDirectory());
        if (!Directory.Exists(folder))
        {
            Log.Error($"No such folder: {folder}");
            return ExitUsage;
        }

        var projects = AssetProject.FindAll(folder);
        if (projects.Count == 0)
        {
            Log.Error($"No {AssetProject.SourcesFolderName} folder in {folder} or below it.");
            return ExitUsage;
        }

        var shaderCross = ShaderCross.Find();
        if (shaderCross == null)
        {
            return ExitAssetsFailed;
        }

        switch (args[0])
        {
            case "build":
                return Builder.BuildAll(projects, shaderCross) ? ExitSuccess : ExitAssetsFailed;
            case "watch":
                Watcher.Run(projects, shaderCross);
                return ExitSuccess;
            default:
                Log.Error($"Unknown command: {args[0]}");
                Console.WriteLine(Usage);
                return ExitUsage;
        }
    }
}
