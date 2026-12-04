// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using bottlenoselabs.SDL;
using Gpu.Examples;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace Gpu;

/// <summary>
///     Has the window and the GPU device, and shows one example at a time.
/// </summary>
internal sealed partial class Game(ApplicationOptions options, int firstExample) : Application(options)
{
    // To add an example, add it here. The numbers are its place in SDL_gpu_examples
    private static readonly ImmutableArray<(int Number, string Name, Func<Game, Example> Create)> AllExamples =
    [
        (1, nameof(ClearScreen), game => new ClearScreen(game)),
        (2, nameof(ClearScreenMultiWindow), game => new ClearScreenMultiWindow(game)),
        (3, nameof(BasicTriangle), game => new BasicTriangle(game)),
        (4, nameof(BasicVertexBuffer), game => new BasicVertexBuffer(game)),
        (5, nameof(CullMode), game => new CullMode(game)),
        (6, nameof(BasicStencil), game => new BasicStencil(game)),
        (7, nameof(InstancedIndexed), game => new InstancedIndexed(game)),
        (8, nameof(TexturedQuad), game => new TexturedQuad(game)),
        (9, nameof(TexturedAnimatedQuad), game => new TexturedAnimatedQuad(game)),
        (10, nameof(Clear3DSlice), game => new Clear3DSlice(game)),
        (11, nameof(BasicCompute), game => new BasicCompute(game)),
        (12, nameof(ComputeUniforms), game => new ComputeUniforms(game)),
        (13, nameof(ToneMapping), game => new ToneMapping(game)),
        (14, nameof(CustomSampling), game => new CustomSampling(game)),
        (15, nameof(DrawIndirect), game => new DrawIndirect(game)),
        (16, nameof(ComputeSampler), game => new ComputeSampler(game)),
        (17, nameof(CopyAndReadback), game => new CopyAndReadback(game)),
        (18, nameof(CopyConsistency), game => new CopyConsistency(game)),
        (19, nameof(Texture2DArray), game => new Texture2DArray(game)),
        (20, nameof(TriangleMSAA), game => new TriangleMSAA(game)),
        (21, nameof(Cubemap), game => new Cubemap(game)),
        (22, nameof(WindowResize), game => new WindowResize(game)),
        (23, nameof(Blit2DArray), game => new Blit2DArray(game)),
        (24, nameof(BlitCube), game => new BlitCube(game)),
        (25, nameof(BlitMirror), game => new BlitMirror(game)),
        (26, nameof(GenerateMipmaps), game => new GenerateMipmaps(game)),
        (27, nameof(Latency), game => new Latency(game)),
        (28, nameof(DepthSampler), game => new DepthSampler(game)),
        (29, nameof(DepthArray), game => new DepthArray(game)),
        (30, nameof(ComputeSpriteBatch), game => new ComputeSpriteBatch(game)),
        (31, nameof(PullSpriteBatch), game => new PullSpriteBatch(game)),
        (32, nameof(TextureTypeTest), game => new TextureTypeTest(game)),
        (33, nameof(CompressedTextures), game => new CompressedTextures(game)),
        (34, nameof(Bloom), game => new Bloom(game)),
        (35, nameof(UploadStride), game => new UploadStride(game))
    ];

    private int _index = firstExample;
    private Example? _example;

    /// <summary>
    ///     Gets the names of all examples, in order, with their numbers.
    /// </summary>
    public static IEnumerable<string> ExampleNames => AllExamples.Select(GetTitle);

    /// <summary>
    ///     Gets the window that the examples draw into.
    /// </summary>
    public Window Window { get; private set; } = null!;

    /// <summary>
    ///     Gets the GPU device, which the window belongs to.
    /// </summary>
    public GpuDevice Device { get; private set; } = null!;

    /// <summary>
    ///     Gets the process's exit code: 1 if an example couldn't start.
    /// </summary>
    public int ExitCode { get; private set; }

    /// <summary>
    ///     Gets the index of an example, or -1 if there's none with this name or number.
    /// </summary>
    public static int FindExample(string nameOrNumber)
    {
        for (var i = 0; i < AllExamples.Length; i++)
        {
            var (number, name, _) = AllExamples[i];
            if (name.Equals(nameOrNumber, StringComparison.OrdinalIgnoreCase) || number.ToString(CultureInfo.InvariantCulture) == nameOrNumber)
            {
                return i;
            }
        }

        return -1;
    }

    protected override void OnStart()
    {
        // It keeps its size, so the examples don't have to make new textures when it changes
        using var windowOptions = new WindowOptions { Title = "GPU Examples", Width = 640, Height = 480, IsResizable = false };
        Window = CreateWindow(windowOptions);
        Device = CreateGpuDevice();
        if (!Device.TryClaimWindow(Window))
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        StartExample();
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
        else if (e.Key is KeyboardKey.Number1 or KeyboardKey.Number2)
        {
            var step = e.Key == KeyboardKey.Number1 ? -1 : 1;
            _index = (_index + step + AllExamples.Length) % AllExamples.Length;
            StartExample();
        }
        else
        {
            _example?.OnKeyDown(e.Key);
            ShowStatus();
        }
    }

    protected override void OnEvent(in SDL_Event e)
    {
        // With two windows, closing one of them doesn't quit by itself
        if (e.type == (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED)
        {
            Exit();
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _example?.OnUpdate(deltaTime);
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        _example?.OnDraw();
    }

    protected override void OnExit()
    {
        _example?.OnStop();
        Device.ReleaseWindow(Window);
        Device.Dispose();
        Window.Dispose();
    }

    private static string GetTitle((int Number, string Name, Func<Game, Example> Create) example)
    {
        return $"({example.Number}) {example.Name}";
    }

    private void StartExample()
    {
        _example?.OnStop();
        var example = AllExamples[_index];
        _example = example.Create(this);
        if (!_example.TryStart())
        {
            ExitWithError($"{GetTitle(example)} couldn't start. If its shaders aren't cooked, cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/examples/Gpu");
            return;
        }

        ShowStatus();
    }

    private void ShowStatus()
    {
        var title = GetTitle(AllExamples[_index]);
        var status = _example!.Status;
        Window.Title = status.Length == 0 ? title : $"{title}: {status}";
    }

    private void ExitWithError(string message)
    {
        LogError(Logger, message);
        ExitCode = 1;
        Exit();
    }

    [LoggerMessage(LogLevel.Error, "{Message}")]
    private static partial void LogError(ILogger logger, string message);
}
