// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads the command line and runs the command: <c>cook</c>, <c>watch</c> or <c>extract</c>.
/// </summary>
internal static class CommandLine
{
    public const int ExitSuccess = 0;
    public const int ExitAssetsFailed = 1;
    public const int ExitUsage = 2;

    private const string Usage = """
        Assetyard cooks a game's assets: from the files you edit, in Assets/Raw, to the files the game loads, in Assets/Cooked.

        Usage:
          assetyard cook [folder]     Cook every asset once
          assetyard watch [folder]    Cook every asset, then each one again when its raw file changes, until Ctrl+C
          assetyard watch --json [folder]
                                      The same for a program, such as bottlenoselabs.GameEngine.Editor: writes a line of JSON for each
                                      thing that happens, cooks {"path": "<raw file>"} again for each line it reads, and stops
                                      when its input is closed
          assetyard extract <name>.shader [folder]
                                      Write the code in a cooked shader to [folder], as a file for each stage and format, to look
                                      at it. It defaults to the current folder. For <name>.shader.cs, write the HLSL it becomes

        Assets/Raw is next to a game's .csproj; Assets/Cooked gets the same folders and file names. [folder] is the project's
        folder, or any folder above it: every Assets/Raw inside is cooked. It defaults to the current folder.

        Assets:
          Shaders     HLSL files named <name>.hlsl, with a function for each stage: VertexMain, FragmentMain or ComputeMain. Cooked
                      to <name>.shader, with the code for Vulkan (SPIR-V), Metal (MSL) and Direct3D 12 (DXIL). .hlsli files can be
                      included with #include, by a path relative to the shader; changing one cooks every shader in its
                      Assets/Raw again.
                      Or C# files named <name>.shader.cs, with the package bottlenoselabs.Assetyard.Shaders.
          Models      Blender files named <name>.blend, or C# scripts named <name>.model.cs that describe a model with the package
                      bottlenoselabs.Assetyard.Models3D.Blender, cooked to <name>.glb (binary glTF). Needs Blender, from PATH, its
                      usual folder, or the ASSETYARD_BLENDER environment variable. Other .cs files can be included with
                      #:include, by a path relative to the script; changing one cooks every script in its Assets/Raw again.
          Fonts       Fonts named <name>.ttf or <name>.otf, cooked to <name>.font, with the font and its glyphs as multi-channel
                      signed distance fields. With the characters of Unicode's Basic Latin and Latin-1 Supplement; add more in
                      <name>.ttf.json or <name>.otf.json: {"characters": "ĀāĂă"}.
          Any other   Copied as it is.
        """;

    public static int Run(string[] args)
    {
        if (args is ["watch", "--json", ..])
        {
            Log.IsJson = true;
            args = ["watch", .. args[2..]];
        }

        if (args is ["extract", _] or ["extract", _, _])
        {
            var outputFolder = args.Length == 3 ? args[2] : Directory.GetCurrentDirectory();
            return ShaderCooker.Extract(args[1], outputFolder) ? ExitSuccess : ExitAssetsFailed;
        }

        if (args.Length is < 1 or > 2 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return args.Length == 1 && args[0] is "-h" or "--help" or "help" ? ExitSuccess : ExitUsage;
        }

        if (args[0] is not ("cook" or "watch"))
        {
            Log.Error($"Unknown command: {args[0]}");
            Console.WriteLine(Usage);
            return ExitUsage;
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
            Log.Error($"No {AssetProject.AssetsFolderName}/{AssetProject.RawFolderName} folder in {folder} or below it.");
            return ExitUsage;
        }

        var shaderCross = ShaderCross.Find();
        if (shaderCross == null)
        {
            return ExitAssetsFailed;
        }

        if (args[0] == "watch")
        {
            return Watcher.Run(projects, shaderCross) ? ExitSuccess : ExitAssetsFailed;
        }

        return Cooker.CookAll(projects, shaderCross) ? ExitSuccess : ExitAssetsFailed;
    }
}
