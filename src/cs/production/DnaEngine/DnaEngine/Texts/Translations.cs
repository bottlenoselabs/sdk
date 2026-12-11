// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe partial class Translations
{
    private const int FirstBufferLength = 1024;
    private const int MaximumNumberLength = 20;

    private readonly ILogger<Translations> _logger;
    private readonly Assets _assets;
    private readonly Func<IReadOnlyList<string>> _getPlayersLanguages;
    private readonly HashSet<string> _missingIds = new(StringComparer.Ordinal);
    private Dictionary<string, TextMessage> _messages = new(StringComparer.Ordinal);
    private LanguagesFile? _languages;
    private TextsFile? _texts;
    private string? _chosenLanguage;
    private char[] _buffer = new char[FirstBufferLength];
    private int _bufferLength;
    private int _textStart;

    internal Translations(
        ILogger<Translations> logger,
        Assets assets,
        Func<IReadOnlyList<string>>? getPlayersLanguages = null)
    {
        _logger = logger;
        _assets = assets;
        _getPlayersLanguages = getPlayersLanguages ?? GetPlayersLanguages;
        _assets.Changed += OnAssetChanged;
    }

    public event EventHandler? Changed;

    public string Language => _texts?.Language ?? string.Empty;

    public string FirstLanguage => _languages?.FirstLanguage ?? string.Empty;

    public IReadOnlyList<string> Languages => _languages?.Languages ?? [];

    public bool IsPlayersLanguage => _chosenLanguage == null;

    internal int MainThreadId { get; set; } = Environment.CurrentManagedThreadId;

    public Result SetLanguage(string language)
    {
        var found = FindLanguage(Languages, language);
        if (found == null)
        {
            return new Error(
                ErrorCode.NotFound,
                Languages.Count == 0
                    ? $"The game has no texts in '{language}', nor in any language: cook them with Assetyard, from Assets/Raw/Texts."
                    : $"The game has no texts in '{language}', only in {string.Join(", ", Languages)}.");
        }

        _chosenLanguage = found;
        return LoadLanguage(found);
    }

    public Result UsePlayersLanguage()
    {
        _chosenLanguage = null;
        return Languages.Count == 0 ? Result.Success : LoadLanguage(PickLanguage(Languages, _getPlayersLanguages(), FirstLanguage));
    }

    public ReadOnlySpan<char> Get(string id)
    {
        if (Checks.IsEnabled)
        {
            CheckThread();
        }

        if (!_messages.TryGetValue(id, out var message))
        {
            return GetMissing(id);
        }

        return message.Literal is { } literal ? literal : Write(message, default(NoValues));
    }

    public ReadOnlySpan<char> Format<TValues>(string id, scoped in TValues values)
        where TValues : ITextValues, allows ref struct
    {
        if (Checks.IsEnabled)
        {
            CheckThread();
        }

        if (!_messages.TryGetValue(id, out var message))
        {
            return GetMissing(id);
        }

        return message.Literal is { } literal ? literal : Write(message, values);
    }

    internal static string PickLanguage(
        IReadOnlyList<string> languages,
        IReadOnlyList<string> playersLanguages,
        string firstLanguage)
    {
        foreach (var playersLanguage in playersLanguages)
        {
            var found = FindLanguage(languages, playersLanguage) ?? FindRelatedLanguage(languages, playersLanguage);
            if (found != null)
            {
                return found;
            }
        }

        return firstLanguage;
    }

    internal void Load()
    {
        var bytesResult = _assets.ReadFile(LanguagesFile.Path);
        if (!bytesResult.TryGetValue(out var bytes))
        {
            if (bytesResult.Error.Code != ErrorCode.FileMissing)
            {
                LogLoadFailed(LanguagesFile.Path, bytesResult.Error.Message);
            }

            return;
        }

        if (!LanguagesFile.TryRead(bytes, out var languages, out var error))
        {
            LogLoadFailed(LanguagesFile.Path, error);
            return;
        }

        _languages = languages;
        var language = _chosenLanguage != null && FindLanguage(languages.Languages, _chosenLanguage) is { } chosen
            ? chosen
            : PickLanguage(languages.Languages, _getPlayersLanguages(), languages.FirstLanguage);
        _ = LoadLanguage(language);
    }

    internal void BeginFrame()
    {
        _bufferLength = 0;
        _textStart = 0;
    }

    internal void OnPlayersLanguagesChanged()
    {
        if (_chosenLanguage == null && Languages.Count > 0)
        {
            _ = UsePlayersLanguage();
        }
    }

    internal Command CreateCommand()
    {
        return new Command("language", "Shows the language of the game's texts, or changes it", RunCommand)
        {
            IsDeveloper = true,
            Parameters = [new CommandParameter("language", "string") { IsOptional = true }]
        };
    }

    private static string? FindLanguage(IReadOnlyList<string> languages, string language)
    {
        foreach (var candidate in languages)
        {
            if (string.Equals(candidate, language, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? FindRelatedLanguage(IReadOnlyList<string> languages, string playersLanguage)
    {
        var separator = playersLanguage.IndexOf('-', StringComparison.Ordinal);
        var language = separator < 0 ? playersLanguage : playersLanguage[..separator];
        if (string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase))
        {
            var region = separator < 0 ? string.Empty : playersLanguage[(separator + 1)..];
            var script = region.ToUpperInvariant() is "TW" or "HK" or "MO" ? "zh-Hant" : "zh-Hans";
            if (FindLanguage(languages, script) is { } chinese)
            {
                return chinese;
            }
        }

        if (FindLanguage(languages, language) is { } found)
        {
            return found;
        }

        foreach (var candidate in languages)
        {
            if (candidate.Length > language.Length &&
                candidate[language.Length] == '-' &&
                candidate.StartsWith(language, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    internal static List<string> GetPlayersLanguages()
    {
        var languages = new List<string>();
        int count;
        var locales = SDL_GetPreferredLocales(&count);
        if (locales == null)
        {
            return languages;
        }

        for (var i = 0; i < count; i++)
        {
            var locale = locales[i];
            if (locale == null || locale->language.IsNull)
            {
                continue;
            }

            var language = CString.ToString(locale->language);
            languages.Add(locale->country.IsNull ? language : $"{language}-{CString.ToString(locale->country)}");
        }

        SDL_free(locales);
        return languages;
    }

    private Result LoadLanguage(string language)
    {
        var path = TextsFile.GetPath(language);
        var bytesResult = _assets.ReadFile(path);
        if (!bytesResult.TryGetValue(out var bytes))
        {
            LogLoadFailed(path, bytesResult.Error.Message);
            return bytesResult.Error;
        }

        if (!TextsFile.TryRead(bytes, out var texts, out var error))
        {
            LogLoadFailed(path, error);
            return new Error(ErrorCode.FileDamaged, error);
        }

        var messages = new Dictionary<string, TextMessage>(texts.Texts.Count, StringComparer.Ordinal);
        foreach (var text in texts.Texts)
        {
            messages[text.Id] = text.Message;
        }

        _texts = texts;
        _messages = messages;
        _missingIds.Clear();
        LogLanguage(texts.Language);
        Changed?.Invoke(this, EventArgs.Empty);
        return Result.Success;
    }

    private void OnAssetChanged(object? sender, AssetChangedEventArgs e)
    {
        if (e.Path == LanguagesFile.Path)
        {
            Load();
        }
        else if (_texts != null && e.Path == TextsFile.GetPath(_texts.Language))
        {
            _ = LoadLanguage(_texts.Language);
        }
    }

    private ReadOnlySpan<char> GetMissing(string id)
    {
        if (_missingIds.Add(id))
        {
            if (_texts == null)
            {
                LogNoTexts(id);
            }
            else
            {
                LogTextMissing(id, _texts.Language);
            }
        }

        return id;
    }

    private ReadOnlySpan<char> Write<TValues>(TextMessage message, scoped in TValues values)
        where TValues : ITextValues, allows ref struct
    {
        _textStart = _bufferLength;
        Write(message, values, 0);
        var text = _buffer.AsSpan(_textStart, _bufferLength - _textStart);
        _textStart = _bufferLength;
        return text;
    }

    private void Write<TValues>(
        TextMessage message,
        scoped in TValues values,
        long pound)
        where TValues : ITextValues, allows ref struct
    {
        var parts = message.Parts;
        for (var i = 0; i < parts.Count; i++)
        {
            switch (parts[i])
            {
                case TextMessage.LiteralPart literal:
                    Append(literal.Text);
                    break;
                case TextMessage.TextPart text:
                    Append(values.GetText(text.Value));
                    break;
                case TextMessage.NumberPart number:
                    AppendNumber(values.GetNumber(number.Value));
                    break;
                case TextMessage.PoundPart:
                    AppendNumber(pound);
                    break;
                case TextMessage.PluralPart plural:
                    var value = values.GetNumber(plural.Value);
                    var shown = value - plural.Offset;
                    var rules = plural.IsOrdinal ? _texts!.Ordinals : _texts!.Cardinals;
                    Write(plural.Find(value, rules.Select(shown)), values, shown);
                    break;
                case TextMessage.SelectPart select:
                    Write(select.Find(values.GetText(select.Value)), values, pound);
                    break;
                default:
                    break;
            }
        }
    }

    private void Append(scoped ReadOnlySpan<char> text)
    {
        Reserve(text.Length);
        text.CopyTo(_buffer.AsSpan(_bufferLength));
        _bufferLength += text.Length;
    }

    private void AppendNumber(long number)
    {
        Reserve(MaximumNumberLength);
        _ = number.TryFormat(_buffer.AsSpan(_bufferLength), out var written, default, CultureInfo.InvariantCulture);
        _bufferLength += written;
    }

    private void Reserve(int length)
    {
        if (_bufferLength + length <= _buffer.Length)
        {
            return;
        }

        var textLength = _bufferLength - _textStart;
        var buffer = new char[Math.Max(_buffer.Length, textLength + length) * 2];
        _buffer.AsSpan(_textStart, textLength).CopyTo(buffer);
        _buffer = buffer;
        _textStart = 0;
        _bufferLength = textLength;
    }

    private void CheckThread()
    {
        if (Environment.CurrentManagedThreadId != MainThreadId)
        {
            Checks.Fail("Texts are written on the main thread: they share one buffer, for each frame.");
        }
    }

    private CommandResult RunCommand(ReadOnlySpan<string> arguments)
    {
        if (arguments.Length == 1)
        {
            var result = SetLanguage(arguments[0]);
            if (result.IsError)
            {
                return result.Error;
            }
        }

        if (Languages.Count == 0)
        {
            return "The game has no cooked texts.";
        }

        var whose = IsPlayersLanguage ? "the player's language" : "chosen by the game";
        return $"{Language} ({whose}), of {string.Join(", ", Languages)}";
    }

    [LoggerMessage(LogEventId.TextsLoadFailed, LogLevel.Warning, "Texts: {Path} can't be read: {Message}")]
    private partial void LogLoadFailed(string path, string message);

    [LoggerMessage(LogEventId.TextsLanguage, LogLevel.Information, "Texts: in {Language}")]
    private partial void LogLanguage(string language);

    [LoggerMessage(LogEventId.TextMissing, LogLevel.Warning, "Texts: there's no text '{Id}' in {Language}: cook the texts with Assetyard")]
    private partial void LogTextMissing(string id, string language);

    [LoggerMessage(LogEventId.TextsMissing, LogLevel.Warning, "Texts: there are no cooked texts, so '{Id}' shows as its name: cook them with Assetyard, from Assets/Raw/Texts")]
    private partial void LogNoTexts(string id);

    private readonly ref struct NoValues : ITextValues
    {
        public long GetNumber(int index)
        {
            return 0;
        }

        public ReadOnlySpan<char> GetText(int index)
        {
            return default;
        }
    }
}
