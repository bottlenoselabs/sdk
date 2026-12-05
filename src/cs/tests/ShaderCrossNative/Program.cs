// An app that compiles a shader while it runs, with the bottlenoselabs.DnaEngine.ShaderCross.Native package: HLSL to SPIR-V through
// SDL_shadercross's C API. Checks the SPIR-V, and that the process loaded one SDL library: bottlenoselabs.DnaEngine.Native's.
using System.Runtime.InteropServices;

if (!Native.SDL_ShaderCross_Init())
{
    return Fail("SDL_ShaderCross_Init failed");
}

var source = Marshal.StringToCoTaskMemUTF8("float4 main() : SV_Target0 { return float4(1.0f, 0.5f, 0.25f, 1.0f); }");
var entryPoint = Marshal.StringToCoTaskMemUTF8("main");
var info = new Native.HlslInfo { Source = source, EntryPoint = entryPoint, ShaderStage = Native.ShaderStageFragment };
var code = Native.SDL_ShaderCross_CompileSPIRVFromHLSL(ref info, out var size);
Marshal.FreeCoTaskMem(source);
Marshal.FreeCoTaskMem(entryPoint);
if (code == IntPtr.Zero)
{
    return Fail("compiling HLSL to SPIR-V failed");
}

// Every SPIR-V module starts with this number
var magic = (uint)Marshal.ReadInt32(code);
Native.SDL_free(code);
Native.SDL_ShaderCross_Quit();
if (magic != 0x07230203)
{
    return Fail($"not SPIR-V: starts with 0x{magic:x8}");
}

Console.WriteLine($"Compiled HLSL to {size} bytes of SPIR-V");

var sdlLibraries = LoadedLibraries().Where(path => Path.GetFileName(path).StartsWith("libSDL3.", StringComparison.Ordinal)).Distinct().ToList();
if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
{
    Console.WriteLine($"SDL libraries loaded: {string.Join(", ", sdlLibraries)}");
    // From the app's output: next to it once published, or in runtimes/<runtime identifier>/native/ in a build
    if (sdlLibraries.Count != 1 || !sdlLibraries[0].StartsWith(AppContext.BaseDirectory, StringComparison.Ordinal))
    {
        return Fail("the process should load exactly one SDL library, from the app's output");
    }
}

Console.WriteLine("SDL_shadercross works from bottlenoselabs.DnaEngine.ShaderCross.Native");
return 0;

static int Fail(string message)
{
    Console.Error.WriteLine($"FAIL: {message}");
    return 1;
}

// The full paths of the native libraries the process loaded
static IEnumerable<string> LoadedLibraries()
{
    if (OperatingSystem.IsLinux())
    {
        return File.ReadAllLines("/proc/self/maps").Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(parts => parts.Length >= 6).Select(parts => parts[5]);
    }

    if (OperatingSystem.IsMacOS())
    {
        var count = Native.DyldImageCount();
        return Enumerable.Range(0, (int)count).Select(i => Marshal.PtrToStringUTF8(Native.DyldGetImageName((uint)i)) ?? string.Empty);
    }

    return [];
}

internal static class Native
{
    public const int ShaderStageFragment = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct HlslInfo
    {
        public IntPtr Source;
        public IntPtr EntryPoint;
        public IntPtr IncludeDirectory;
        public IntPtr Defines;
        public int ShaderStage;
        public uint Properties;
    }

    [DllImport("SDL3_shadercross")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool SDL_ShaderCross_Init();

    [DllImport("SDL3_shadercross")]
    public static extern void SDL_ShaderCross_Quit();

    [DllImport("SDL3_shadercross")]
    public static extern IntPtr SDL_ShaderCross_CompileSPIRVFromHLSL(ref HlslInfo info, out nuint size);

    [DllImport("SDL3")]
    public static extern void SDL_free(IntPtr memory);

    [DllImport("libSystem.dylib", EntryPoint = "_dyld_image_count")]
    public static extern uint DyldImageCount();

    [DllImport("libSystem.dylib", EntryPoint = "_dyld_get_image_name")]
    public static extern IntPtr DyldGetImageName(uint index);
}
