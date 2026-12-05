// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/demo/04-bytepusher of SDL: see README.md
using System.Buffers.Binary;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Demo;

/// <summary>
///     A computer that can only copy bytes: <see href="https://esolangs.org/wiki/BytePusher">BytePusher</see>. Drop a program for it on the
///     window, or add its path. The programs use 16 keys, from 0 to F. Enter changes whether those are the keys with these characters, or the
///     16 buttons from 1 to V.
/// </summary>
internal sealed class BytePusher(Game game) : RendererExample(game)
{
    private const int ScreenSize = 256;
    private const int MemorySize = 0x1000000;
    private const int FramesPerSecond = 60;
    private const int CopiesPerFrame = ScreenSize * ScreenSize;
    private const int SamplesPerFrame = 256;

    // When it's as many frames behind, the sound of those isn't played anymore
    private const int MaxLateFramesCount = 5;

    // Where a program finds the keys, and says what's next, what to show and what to play
    private const int KeysAddress = 0;
    private const int ProgramCounterAddress = 2;
    private const int ScreenAddress = 5;
    private const int SoundAddress = 6;

    // 3 seconds. The frame that it's set in counts one down at once
    private const int StatusFramesCount = (FramesPerSecond * 3) + 1;
    private const int MaxStatusLength = (ScreenSize / Renderer2D.DebugTextCharacterSize) - 1;

    // An address has 3 bytes, and a few more than the last one are read
    private readonly byte[] _memory = new byte[MemorySize + 8];

    private Palette? _palette;
    private Texture? _screen;
    private AudioStream? _sound;

    // The first frame is at once
    private TimeSpan _lateTime = TimeSpan.FromSeconds(1);
    private int _keys;
    private bool _isPositional;
    private bool _isHelpShown = true;
    private string _status = string.Empty;
    private int _statusFramesCount;

    public override Size StartWindowSize
    {
        get
        {
            // Up to two thirds of the display
            var zoom = 2;
            if (Game.Window.TryGetUsableDisplayBounds(out var bounds))
            {
                zoom = Math.Max(Math.Min(bounds.Width, bounds.Height) * 2 / 3 / ScreenSize, 1);
            }

            return new Size { Width = ScreenSize * zoom, Height = ScreenSize * zoom };
        }
    }

    // The programs need keys 1 and 2
    public override bool UsesNumberKeys => true;

    public override bool TryStart()
    {
        Renderer.SetLogicalSize(ScreenSize, ScreenSize, LogicalPresentation.IntegerScale);
        _palette = CreatePalette();
        _screen = Renderer.CreateTexture(ScreenSize, ScreenSize, TextureAccess.Streaming, PixelFormat.Index8);
        _screen.Palette = _palette;
        _screen.ScaleMode = ScaleMode.Nearest;

        var spec = new AudioSpec(AudioFormat.Signed8, 1, SamplesPerFrame * FramesPerSecond);
        if (!Game.TryOpenAudioStream(spec, out _sound))
        {
            return false;
        }

        // Programs can be loud
        _sound.Gain = 0.1f;
        _sound.Resume();

        SetStatus($"renderer: {Renderer.Name}");
        if (Game.Arguments is [var path, ..])
        {
            Load(Path.GetFullPath(path));
        }

        return true;
    }

    public override void OnStop()
    {
        _sound?.Dispose();
        _screen?.Dispose();
        _palette?.Dispose();
    }

    public override void OnFileDropped(in FileDropEvent e)
    {
        Load(e.Path);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Return)
        {
            _isPositional = !_isPositional;
            _keys = 0;
            SetStatus($"switched to {(_isPositional ? "positional" : "symbolic")} input");
        }

        _keys |= GetKeyBit(e);
    }

    public override void OnKeyUp(in KeyboardEvent e)
    {
        _keys &= ~GetKeyBit(e);
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        // This is multiplied instead of dividing a second, so that nothing is lost: each frame takes a second of it
        _lateTime += deltaTime * FramesPerSecond;
        if (_lateTime < TimeSpan.FromSeconds(1))
        {
            return;
        }

        var isTooLate = _lateTime >= TimeSpan.FromSeconds(MaxLateFramesCount);
        if (isTooLate)
        {
            _sound!.Clear();
        }

        while (_lateTime >= TimeSpan.FromSeconds(1))
        {
            _lateTime -= TimeSpan.FromSeconds(1);
            RunFrame();

            // When it's too late, only the last frame can be heard
            if (!isTooLate || _lateTime < TimeSpan.FromSeconds(1))
            {
                var samplesAddress = BinaryPrimitives.ReadUInt16BigEndian(_memory.AsSpan(SoundAddress)) << 8;
                _sound!.Put<byte>(_memory.AsSpan(samplesAddress, SamplesPerFrame));
            }
        }

        var screenAddress = _memory[ScreenAddress] << 16;
        _screen!.Update(_memory.AsSpan(screenAddress, ScreenSize * ScreenSize), ScreenSize);
        _statusFramesCount = Math.Max(_statusFramesCount - 1, 0);
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        if (_isHelpShown)
        {
            DrawText("Drop a BytePusher file in this", 4, 4);
            DrawText("window to load and run it!", 8, 12);
            DrawText("Press ENTER to switch between", 4, 28);
            DrawText("positional and symbolic input.", 8, 36);
        }
        else
        {
            Renderer.RenderTexture(_screen!);
        }

        if (_statusFramesCount > 0)
        {
            DrawText(_status, 4, ScreenSize - 12);
        }

        Renderer.Present();
    }

    // Red, green and blue have 6 steps each. The other 40 colors are black
    private static Palette CreatePalette()
    {
        const int StepsCount = 6;
        const int StepSize = 0x33;
        var colors = new Rgba8U[256];
        Array.Fill(colors, Rgba8U.Black);
        for (var i = 0; i < StepsCount * StepsCount * StepsCount; i++)
        {
            var red = i / (StepsCount * StepsCount);
            var green = i / StepsCount % StepsCount;
            var blue = i % StepsCount;
            colors[i] = new Rgba8U((byte)(red * StepSize), (byte)(green * StepSize), (byte)(blue * StepSize), 255);
        }

        return new Palette(colors);
    }

    private void Load(string path)
    {
        Array.Clear(_memory);
        var name = Path.GetFileName(path);
        if (!Game.FileSystem.TryLoadFile(path, out var file))
        {
            _isHelpShown = true;
            SetStatus($"load failed: {name}");
            return;
        }

        using (file)
        {
            file.Bytes[..Math.Min(file.Size, MemorySize)].CopyTo(_memory);
        }

        _sound!.Clear();
        _isHelpShown = false;
        SetStatus($"loaded {name}");
    }

    private void RunFrame()
    {
        _memory[KeysAddress] = (byte)(_keys >> 8);
        _memory[KeysAddress + 1] = (byte)_keys;

        // An instruction is three addresses: where to copy a byte from, where to, and where the next instruction is
        var instruction = ReadAddress(ProgramCounterAddress);
        for (var i = 0; i < CopiesPerFrame; i++)
        {
            var source = ReadAddress(instruction);
            var destination = ReadAddress(instruction + 3);
            _memory[destination] = _memory[source];
            instruction = ReadAddress(instruction + 6);
        }
    }

    // The highest byte is first
    private int ReadAddress(int address)
    {
        return (_memory[address] << 16) | (_memory[address + 1] << 8) | _memory[address + 2];
    }

    private void SetStatus(string text)
    {
        _status = text.Length > MaxStatusLength ? text[..MaxStatusLength] : text;
        _statusFramesCount = StatusFramesCount;
    }

    // White, with a black shadow
    private void DrawText(
        string text,
        int x,
        int y)
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.RenderDebugText(text, x + 1, y + 1);
        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderDebugText(text, x, y);
    }

    // Each of the 16 keys is a bit. Others have none
    private int GetKeyBit(in KeyboardEvent e)
    {
        var key = _isPositional ? GetKey(e.Button) : GetKey(e.Key);
        return key == null ? 0 : 1 << key.Value;
    }

    private static int? GetKey(KeyboardKey key)
    {
        return key switch
        {
            >= KeyboardKey.Number0 and <= KeyboardKey.Number9 => (int)(key - KeyboardKey.Number0),
            >= KeyboardKey.A and <= KeyboardKey.F => (int)(key - KeyboardKey.A) + 0xA,
            _ => null
        };
    }

    private static int? GetKey(KeyboardButton button)
    {
        return button switch
        {
            KeyboardButton.Number1 => 0x1,
            KeyboardButton.Number2 => 0x2,
            KeyboardButton.Number3 => 0x3,
            KeyboardButton.Number4 => 0xC,
            KeyboardButton.Q => 0x4,
            KeyboardButton.W => 0x5,
            KeyboardButton.E => 0x6,
            KeyboardButton.R => 0xD,
            KeyboardButton.A => 0x7,
            KeyboardButton.S => 0x8,
            KeyboardButton.D => 0x9,
            KeyboardButton.F => 0xE,
            KeyboardButton.Z => 0xA,
            KeyboardButton.X => 0x0,
            KeyboardButton.C => 0xB,
            KeyboardButton.V => 0xF,
            _ => null
        };
    }
}
