// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Editor;
using bottlenoselabs.SDL;

namespace Fireworks;

internal sealed partial class Game(ApplicationOptions options) : Application(options)
{
    private const int LauncherCount = 8;
    private const int MeasuredFrameCount = 60;
    private const float HighestBurstY = 60;
    private const float LowestBurstHeight = 120;

    private readonly Quads _scenery = new();
    private readonly Quads _lights = new();
    private readonly long[] _systemsTimestampSpans = new long[MeasuredFrameCount];
    private Window _window = null!;
    private GameEditor? _editor;
    private Entity _firstLauncher;
    private RandomNumbers _randomNumbers = RandomNumbers.FromSeed(LauncherCount + 1);
    private long _updateStartTimestamp;
    private long _allocatedBytesAtUpdateStart;
    private long _garbageBytes;
    private int _frameNumber;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions
        {
            Title = "Fireworks",
            Width = Sky.Width,
            Height = Sky.Height,
            IsResizable = false,
            IsEnabledCreateRenderer = true
        };
        if (!CreateWindow(windowOptions).TryGetValue(out var window))
        {
            Exit();
            return;
        }

        _window = window;

        World.SetSingleton(new Gravity(new Vector2(0, 220)));
        for (var i = 0; i < LauncherCount; i++)
        {
            var x = Sky.Width * (i + 0.5f) / LauncherCount;
            var name = default(StringName);
            _ = name.AppendFormat("Launcher {0}"u8, i + 1);
            var launcher = World.Create(
                new Launcher(x, Countdown: 0.3f + (i * 0.17f), VolleyLeft: 0, RandomNumbers.FromSeed((uint)i + 1)),
                name);
            if (i == 0)
            {
                _firstLauncher = launcher;
            }
        }

        World.AddSystem(new LaunchSystem());
        World.AddSystem(new FallSystem());
        World.AddSystem(new SlowDownSystem());
        World.AddSystem(new MoveSystem());
        World.AddSystem(new BurstSystem());
        World.AddSystem(new FadeSystem());

        _scenery.Add(Vector2.Zero, new Vector2(Sky.Width, Sky.GroundY), Sky.TopColor, Sky.HorizonColor);
        _scenery.Add(new Vector2(0, Sky.GroundY), new Vector2(Sky.Width, Sky.Height - Sky.GroundY), Sky.GroundColor);
        World.Run(new DrawLaunchersSystem { Quads = _scenery });

        if (GameEditor.Create(_window).TryGetValue(out _editor))
        {
            _editor.IsShown = false;
            _editor.SelectedEntity = _firstLauncher;
        }
    }

    protected override bool OnPreviewEvent(in Interop.SDL_Event e)
    {
        return _editor?.HandleEvent(e) == true;
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.IsRepeat)
        {
            return;
        }

        switch (e.Key)
        {
            case KeyboardKey.Escape:
                Exit();
                break;
            case KeyboardKey.Space:
                World.Run(new StartFinaleSystem());
                break;
            default:
                break;
        }
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        if (e.MouseButton != MouseButton.Left)
        {
            return;
        }

        var burstY = Math.Clamp(e.Position.Y, HighestBurstY, Sky.GroundY - LowestBurstHeight);
        var gravity = World.GetSingleton<Gravity>().Acceleration;
        _ = World.Create(
            new Position(new Vector2(e.Position.X, Sky.GroundY)),
            new Velocity(Rocket.GetLaunchVelocity(Sky.GroundY - burstY, drift: 0, gravity)),
            Rocket.Random(ref _randomNumbers));
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _frameNumber++;
        _updateStartTimestamp = Stopwatch.GetTimestamp();
        _allocatedBytesAtUpdateStart = GC.GetTotalAllocatedBytes(precise: true);
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        _systemsTimestampSpans[_frameNumber % MeasuredFrameCount] = Stopwatch.GetTimestamp() - _updateStartTimestamp;

        _editor?.BeginFrame(deltaTime);
        var renderer = _window.Renderer!;
        renderer.DrawBlendMode = BlendMode.None;
        _scenery.Draw(renderer);

        _lights.Clear();
        World.Run(new DrawSparksSystem { Quads = _lights, Bursts = World.GetReadOnlyComponents<Burst>() });
        World.Run(new DrawRocketsSystem { Quads = _lights });
        renderer.DrawBlendMode = BlendMode.Add;
        _lights.Draw(renderer);

        _editor?.Draw(renderer);
        renderer.Present();
        _garbageBytes += GC.GetTotalAllocatedBytes(precise: true) - _allocatedBytesAtUpdateStart;
    }

    protected override void OnExit()
    {
        _editor?.Dispose();
        _window?.Dispose();
    }

    [DeveloperCommand("How many entities there are: launchers, rockets, bursts and sparks", Name = "entities")]
    private string EntityCount()
    {
        return World.EntityCount.ToString(CultureInfo.InvariantCulture);
    }

    [DeveloperCommand("How long the systems took, in milliseconds, on average over the last 60 frames", Name = "systems")]
    private string SystemsTime()
    {
        long sum = 0;
        foreach (var span in _systemsTimestampSpans)
        {
            sum += span;
        }

        var milliseconds = sum * 1000.0 / Stopwatch.Frequency / MeasuredFrameCount;
        return milliseconds.ToString("0.000", CultureInfo.InvariantCulture);
    }

    [DeveloperCommand("How many bytes all threads allocated during frames since this was last asked", Name = "garbage")]
    private string TakeGarbageBytes()
    {
        var bytes = _garbageBytes;
        _garbageBytes = 0;
        return bytes.ToString(CultureInfo.InvariantCulture);
    }
}
