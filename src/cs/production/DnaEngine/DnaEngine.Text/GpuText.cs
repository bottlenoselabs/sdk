// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

[PublicAPI]
public sealed unsafe class GpuText : Disposable
{
    private readonly List<TextVertex> _vertices = [];
    private readonly List<MissingGlyph> _missingGlyphs = [];
    private readonly List<float> _baselines = [];

    private TTF_Text* _text;

    private char[] _characters = [];
    private int _length;
    private byte[] _utf8 = [];
    private float _size = 16;
    private float _wrapWidth;
    private Vector2 _layoutSize;
    private bool _isLaidOut;

    private GpuText(GpuFont font, TTF_Text* text)
    {
        Font = font;
        _text = text;
    }

    public GpuFont Font { get; }

    public ReadOnlySpan<char> String => _characters.AsSpan(0, _length);

    public float Size
    {
        get => _size;
        set
        {
            if (Checks.IsEnabled && value <= 0)
            {
                Checks.Fail($"GpuText.Size is more than 0, not {value}.");
                return;
            }

            if (value == _size)
            {
                return;
            }

            _size = value;
            if (_wrapWidth > 0)
            {
                SetWrapWidth();
            }
        }
    }

    public float WrapWidth
    {
        get => _wrapWidth;
        set
        {
            if (Checks.IsEnabled && (value < 0 || IsDisposed))
            {
                Checks.Fail(IsDisposed ? "GpuText.WrapWidth is for a text that isn't disposed, and this one was disposed." : $"GpuText.WrapWidth is at least 0, not {value}.");
                return;
            }

            if (value == _wrapWidth)
            {
                return;
            }

            _wrapWidth = value;
            SetWrapWidth();
        }
    }

    public float Width => LayOut().X * _size;

    public float Height => LayOut().Y * _size;

    public int LineCount
    {
        get
        {
            LayOut();
            return _baselines.Count;
        }
    }

    internal static Result<GpuText> Create(GpuFont font, ReadOnlySpan<char> value)
    {
        var handle = TTF_CreateText(null, font.Resources.Font, default, 0);
        if (handle == null)
        {
            return GpuFontResources.NativeFunctionFailed(nameof(TTF_CreateText));
        }

        var text = new GpuText(font, handle);
        text.SetString(value);
        return text;
    }

    public void SetString(ReadOnlySpan<char> value)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("GpuText.SetString is for a text that isn't disposed, and this one was disposed.");
            return;
        }

        if (value.SequenceEqual(String))
        {
            return;
        }

        if (value.Length > _characters.Length)
        {
            _characters = new char[value.Length];
        }

        value.CopyTo(_characters);
        _length = value.Length;

        var byteCount = Encoding.UTF8.GetByteCount(value);
        if (byteCount > _utf8.Length)
        {
            _utf8 = new byte[byteCount];
        }

        Encoding.UTF8.GetBytes(value, _utf8);
        TextLayout.SetString(_text, _utf8.AsSpan(0, byteCount));
        _isLaidOut = false;
    }

    public void SetString(ref DefaultInterpolatedStringHandler value)
    {
        SetString(value.Text);
        value.Clear();
    }

    public float GetBaseline(int line)
    {
        var lineCount = LineCount;
        if (line >= 0 && line < lineCount)
        {
            return _baselines[line] * _size;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"GpuText.GetBaseline takes a line from 0 to {lineCount - 1}, not {line}.");
        }

        return 0;
    }

    internal ReadOnlySpan<TextVertex> Vertices
    {
        get
        {
            LayOut();
            return CollectionsMarshal.AsSpan(_vertices);
        }
    }

    internal void SetFont(GpuFontResources resources)
    {
        TTF_SetTextFont(_text, resources.Font);
        _isLaidOut = false;
    }

    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        TTF_DestroyText(_text);
        _text = null;
        Font.Remove(this);
    }

    private void SetWrapWidth()
    {
        var wrapWidth = _wrapWidth / _size * TextLayout.Size;
        TTF_SetTextWrapWidth(_text, (int)MathF.Round(wrapWidth));
        _isLaidOut = false;
    }

    private Vector2 LayOut()
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("GpuText.Width, Height and its lines are for a text that isn't disposed, and this one was disposed.");
            return Vector2.Zero;
        }

        if (_isLaidOut)
        {
            return _layoutSize;
        }

        _vertices.Clear();
        _missingGlyphs.Clear();
        _layoutSize = TextLayout.LayOut(_text, Font.Resources.Glyphs, _vertices, _missingGlyphs, _baselines);
        foreach (var glyph in _missingGlyphs)
        {
            Font.WarnGlyphNotCooked(glyph);
        }

        _isLaidOut = true;
        return _layoutSize;
    }
}
