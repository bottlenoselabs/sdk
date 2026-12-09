// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Globalization;
using System.Reflection;

namespace bottlenoselabs.DnaEngine;

public unsafe partial class Application
{
    private static readonly SearchValues<char> NotInFileNames = SearchValues.Create("<>:\"/\\|?*");

    private readonly LogFile? _logFile;

    private readonly string _product;
    private readonly string? _version;

    public string? LogFilePath => _logFile?.FilePath;

    private static LogFile? TryCreateLogFile(
        ApplicationOptions options,
        string product,
        string? company,
        string? version,
        out string? error)
    {
        var name = ToFileName(product);
        var directory = GetLogDirectory(options, company, name);
        if (directory == null)
        {
            error = "There's no folder for the user's files.";
            return null;
        }

        try
        {
            var file = LogFile.Create(directory, name);
            file.WriteHeader(GetLogHeader(product, version));
            error = null;
            return file;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error = $"'{directory}': {e.Message}";
            return null;
        }
    }

    private static (string Product, string? Company, string? Version) GetIdentity()
    {
        var assembly = Assembly.GetEntryAssembly();
        var assemblyName = assembly?.GetName().Name ?? Path.GetFileNameWithoutExtension(Environment.ProcessPath) ?? "Application";
        var product = assembly?.GetCustomAttribute<AssemblyProductAttribute>()?.Product;
        var company = assembly?.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company;
        var version = assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        var hasCompany = !string.IsNullOrWhiteSpace(company) && company != assemblyName;
        return (string.IsNullOrWhiteSpace(product) ? assemblyName : product, hasCompany ? company : null, version);
    }

    private static string? GetLogDirectory(
        ApplicationOptions options,
        string? company,
        string name)
    {
        if (options.LogDirectory != null)
        {
            return options.LogDirectory;
        }

        var userDirectory = GetUserDirectory(company == null ? null : ToFileName(company), name);
        return userDirectory == null ? null : Path.Combine(userDirectory, "Logs");
    }

    internal static string? GetUserDirectory(string? organization, string name)
    {
        var folder = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? Environment.SpecialFolder.ApplicationData
            : Environment.SpecialFolder.LocalApplicationData;

        var root = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
        if (root.Length == 0)
        {
            return null;
        }

        return organization == null ? Path.Combine(root, name) : Path.Combine(root, organization, name);
    }

    internal static string ToFileName(string name)
    {
        var characters = name.Trim().ToCharArray();
        for (var i = 0; i < characters.Length; i++)
        {
            if (char.IsControl(characters[i]) || NotInFileNames.Contains(characters[i]))
            {
                characters[i] = '_';
            }
        }

        var fileName = new string(characters).TrimEnd('.', ' ');
        return fileName.Length == 0 ? "Application" : fileName;
    }

    private static string GetLogHeader(string product, string? version)
    {
        var now = DateTimeOffset.Now;
        var engineVersion = typeof(Application).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var compiler = RuntimeFeature.IsDynamicCodeSupported ? "JIT" : "NativeAOT";
        var memoryMegabytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024);
        string[] lines =
        [
            string.Create(CultureInfo.InvariantCulture, $"Application: {product} {version}"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Started: {now.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC, which is {now:yyyy-MM-dd HH:mm:ss zzz} where it runs"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Engine: DNA Engine {engineVersion}, on {RuntimeInformation.FrameworkDescription} ({compiler})"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Operating system: {RuntimeInformation.OSDescription} ({RuntimeInformation.RuntimeIdentifier})"),
            $"Processor: {CpuInfo.Current}",
            string.Create(CultureInfo.InvariantCulture, $"Memory: {memoryMegabytes} MB")
        ];

        return string.Join('\n', lines);
    }

    private void WriteToLogFile(string message)
    {
        _logFile?.Write(LogLevel.Information, LogFile.Category, message);
    }

    private void WriteDisplaysToLogFile()
    {
        if (_logFile == null)
        {
            return;
        }

        var version = SDL_GetVersion();
        var videoDriver = CString.ToString(SDL_GetCurrentVideoDriver());
        WriteToLogFile(string.Create(
            CultureInfo.InvariantCulture,
            $"SDL {version / 1_000_000}.{version / 1000 % 1000}.{version % 1000}, with the video driver \"{videoDriver}\""));

        int count;
        var displays = SDL_GetDisplays(&count);
        for (var i = 0; displays != null && i < count; i++)
        {
            var mode = SDL_GetCurrentDisplayMode(displays[i]);
            if (mode == null)
            {
                continue;
            }

            var name = CString.ToString(SDL_GetDisplayName(displays[i]));
            var contentScale = SDL_GetDisplayContentScale(displays[i]);
            WriteToLogFile(string.Create(
                CultureInfo.InvariantCulture,
                $"Display {i + 1}: {name}, {mode->w} by {mode->h} at {mode->refresh_rate:0.##} Hz, with pixel density {mode->pixel_density:0.##} and content scale {contentScale:0.##}"));
        }

        SDL_free(displays);
    }

    private void WriteGpuDeviceToLogFile(GpuDevice device)
    {
        if (_logFile == null)
        {
            return;
        }

        var properties = SDL_GetGPUDeviceProperties(device.HandleTyped);
        var name = CString.ToString(SDL_GetStringProperty(properties, SDL_PROP_GPU_DEVICE_NAME_STRING, default));
        var driverName = CString.ToString(SDL_GetStringProperty(properties, SDL_PROP_GPU_DEVICE_DRIVER_NAME_STRING, default));
        var driverInfo = CString.ToString(SDL_GetStringProperty(properties, SDL_PROP_GPU_DEVICE_DRIVER_INFO_STRING, default));
        var driverVersion = CString.ToString(SDL_GetStringProperty(properties, SDL_PROP_GPU_DEVICE_DRIVER_VERSION_STRING, default));
        var driver = string.Join(' ', new[] { driverName, driverInfo.Length == 0 ? driverVersion : driverInfo }.Where(static text => text.Length != 0));
        WriteToLogFile(
            $"GPU device: {(name.Length == 0 ? "unknown" : name)}, with {device.Driver}{(driver.Length == 0 ? string.Empty : $" and the driver {driver}")}");
    }

    [LoggerMessage(LogEventId.LogFileFailed, LogLevel.Warning, "The log file couldn't be created. {Error}")]
    private static partial void LogLogFileFailed(ILogger logger, string error);
}
