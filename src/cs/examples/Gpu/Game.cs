// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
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
    // To add an example, add it here
    private static readonly ImmutableArray<(string Name, Func<Game, Example> Create)> AllExamples =
    [
        (nameof(ClearScreen), game => new ClearScreen(game)),
        (nameof(ClearScreenMultiWindow), game => new ClearScreenMultiWindow(game)),
        (nameof(BasicTriangle), game => new BasicTriangle(game)),
        (nameof(BasicVertexBuffer), game => new BasicVertexBuffer(game)),
        (nameof(CullMode), game => new CullMode(game)),
        (nameof(BasicStencil), game => new BasicStencil(game)),
        (nameof(InstancedIndexed), game => new InstancedIndexed(game)),
        (nameof(TexturedQuad), game => new TexturedQuad(game)),
        (nameof(TexturedAnimatedQuad), game => new TexturedAnimatedQuad(game)),
        (nameof(Clear3DSlice), game => new Clear3DSlice(game)),
        (nameof(BasicCompute), game => new BasicCompute(game)),
        (nameof(ComputeUniforms), game => new ComputeUniforms(game)),
        (nameof(ComputeSampler), game => new ComputeSampler(game))
    ];

    private int _index = firstExample;
    private Example? _example;

    /// <summary>
    ///     Gets the names of all examples, in order.
    /// </summary>
    public static IEnumerable<string> ExampleNames => AllExamples.Select(example => example.Name);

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
    ///     Gets the index of an example, or -1 if there's none with this name.
    /// </summary>
    public static int FindExample(string name)
    {
        for (var i = 0; i < AllExamples.Length; i++)
        {
            if (AllExamples[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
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

    private void StartExample()
    {
        _example?.OnStop();
        var (name, create) = AllExamples[_index];
        _example = create(this);
        if (!_example.TryStart())
        {
            ExitWithError($"{name} couldn't start. If its shaders aren't cooked, cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/examples/Gpu");
            return;
        }

        ShowStatus();
    }

    private void ShowStatus()
    {
        var name = AllExamples[_index].Name;
        var status = _example!.Status;
        Window.Title = status.Length == 0 ? name : $"{name}: {status}";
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
