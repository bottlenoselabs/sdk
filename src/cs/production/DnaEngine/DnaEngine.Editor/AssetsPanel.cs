// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.ImGui;

namespace bottlenoselabs.GameEngine.Editor;

// The game's assets: which are cooking or couldn't be cooked, and why
internal sealed class AssetsPanel : IDisposable
{
    private static readonly string[] Headers = ["Asset", "Status", string.Empty];
    private static readonly Vector4 FailedColor = new(1, 0.45f, 0.4f, 1);
    private static readonly Vector4 CookingColor = new(1, 0.8f, 0.35f, 1);

    private readonly AssetList _assets = new();
    private readonly string? _projectFolder;
    private readonly IReadOnlyList<string> _command;
    private AssetyardProcess? _process;
    private bool _isShowingOnlyFailed;

    // Without a project's folder, the game wasn't started from its source code, and there's nothing to cook
    public AssetsPanel(string? projectFolder, IReadOnlyList<string>? command)
    {
        _projectFolder = projectFolder;
        _command = command ?? (projectFolder == null ? [] : AssetyardCommand.Find(projectFolder));
        Start();
    }

    // Also when the panel isn't shown, so what Assetyard says doesn't pile up
    public void Update()
    {
        while (_process != null && _process.TryTakeEvent(out var e))
        {
            _assets.Apply(e);
        }
    }

    public void Show()
    {
        Gui.SetNextWindowPosition(new Vector2(16, 320));
        Gui.SetNextWindowSize(new Vector2(480, 260));
        if (Gui.Begin("Assets"))
        {
            if (_projectFolder == null)
            {
                Gui.TextWrapped("The game loads the assets it was published with. Run it in Debug to cook them from here.");
            }
            else
            {
                ShowState();
                ShowErrors();
                ShowAssets();
            }
        }

        Gui.End();
    }

    public void Dispose()
    {
        _process?.Dispose();
    }

    private void Start()
    {
        if (_projectFolder == null)
        {
            return;
        }

        _process?.Dispose();
        _assets.Clear();
        _process = AssetyardProcess.Start(_command, _projectFolder, out var error);
        if (error != null)
        {
            _assets.AddError(error);
            _assets.AddError("Install Assetyard with: dotnet tool install --global bottlenoselabs.Assetyard");
        }
    }

    private void ShowState()
    {
        if (_process is not { IsRunning: true })
        {
            if (_process == null)
            {
                Gui.Text("Assetyard isn't running", FailedColor);
            }
            else
            {
                Gui.Text($"Assetyard stopped, with exit code {_process.ExitCode}", FailedColor);
            }

            Gui.SameLine();
            if (Gui.SmallButton("Start"))
            {
                Start();
            }

            return;
        }

        if (_assets.CookingCount > 0)
        {
            Gui.Text($"Cooking {_assets.CookingCount} of {_assets.Assets.Count}", CookingColor);
        }
        else if (!_assets.IsReady)
        {
            Gui.Text("Starting Assetyard", CookingColor);
        }
        else if (_assets.FailedCount > 0)
        {
            Gui.Text($"{_assets.FailedCount} of {_assets.Assets.Count} assets failed", FailedColor);
        }
        else
        {
            Gui.Text($"{_assets.Assets.Count} assets, cooked again when they're saved");
        }

        Gui.Checkbox("Only failed", ref _isShowingOnlyFailed);
    }

    private void ShowErrors()
    {
        for (var i = 0; i < _assets.Errors.Count; i++)
        {
            Gui.TextWrapped(_assets.Errors[i]);
        }
    }

    private void ShowAssets()
    {
        if (!Gui.BeginTable("Assets", Headers))
        {
            return;
        }

        // Not foreach, which makes garbage for an interface
        var assets = _assets.FailedFirst;
        for (var i = 0; i < assets.Count; i++)
        {
            var asset = assets[i];
            if (_isShowingOnlyFailed && asset.Status != AssetStatus.Failed)
            {
                continue;
            }

            Gui.PushId(asset.Name);
            Gui.NextColumn();
            Gui.Text(asset.Name.AsSpan(asset.Name.IndexOf('/', StringComparison.Ordinal) + 1)); // Without Raw/, which they all have
            if (asset.Error != null)
            {
                Gui.TextWrapped(asset.Error);
            }

            Gui.NextColumn();
            ShowStatus(asset.Status);
            Gui.NextColumn();
            Gui.BeginDisabled(asset.Status == AssetStatus.Cooking || _process is not { IsRunning: true });
            if (Gui.SmallButton("Cook"))
            {
                _process!.Cook(asset.Path);
            }

            Gui.EndDisabled();
            Gui.PopId();
        }

        Gui.EndTable();
    }

    private static void ShowStatus(AssetStatus status)
    {
        switch (status)
        {
            case AssetStatus.Cooking:
                Gui.Text("Cooking", CookingColor);
                break;
            case AssetStatus.Failed:
                Gui.Text("Failed", FailedColor);
                break;
            default:
                Gui.Text("Cooked");
                break;
        }
    }
}
