// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Numerics;
using bottlenoselabs.ImGui;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class PerformancePanel : IDisposable
{
    private const float PlotHeight = 48;
    private const float SixtyFramesASecond = 1000f / 60;

    private static readonly Vector4 TotalColor = new(0.4f, 0.65f, 1, 1);
    private static readonly Vector4 ObjectsColor = new(0.4f, 0.9f, 0.4f, 1);
    private static readonly Vector4 NativeColor = new(1, 0.4f, 0.4f, 1);
    private static readonly Vector4 CollectionsColor = new(1, 0.85f, 0.2f, 1);
    private static readonly Vector4 BudgetedColor = new(0.8f, 0.5f, 1, 1);
    private static readonly Vector4 OverBudgetColor = new(1, 0.3f, 0.3f, 1);
    private static readonly string[] SystemHeaders = ["System", "ms", "Changes", "Chunks"];

    private const int BudgetLineCapacity = 96;
    private const float BudgetMegabyte = 1024 * 1024;

    private readonly World _world;
    private readonly MemoryManager _memoryManager;
    private readonly MemoryAllocatedStringFixedSize[] _budgetLines;
    private readonly Window? _window;
    private readonly bool _isCollapsedAtFirst;
    private readonly FrameHistory _frames = new();
    private readonly MemoryHistory _memory;
    private readonly SystemList _systems = new();
    private readonly GuiPlotLine[] _ramLines;
    private readonly GuiPlotLine[] _vramLines;

    public PerformancePanel(
        World world,
        MemoryManager memory,
        GpuDevice? device,
        Window? window,
        bool isCollapsedAtFirst)
    {
        _world = world;
        _memoryManager = memory;
        _window = window;
        _isCollapsedAtFirst = isCollapsedAtFirst;
        _memory = new MemoryHistory(device, memory);
        _budgetLines = new MemoryAllocatedStringFixedSize[memory.Budgets.Length];
        for (var i = 0; i < _budgetLines.Length; i++)
        {
            _budgetLines[i] = MemoryAllocatedStringFixedSize.Create(memory.Heap, BudgetLineCapacity);
        }

        _ramLines =
        [
            new GuiPlotLine(_memory.Total, TotalColor),
            new GuiPlotLine(_memory.Budgeted, BudgetedColor),
            new GuiPlotLine(_memory.Collections, CollectionsColor with { W = 0.5f }, IsBars: true),
            new GuiPlotLine(_memory.Native, NativeColor),
            new GuiPlotLine(_memory.Objects, ObjectsColor)
        ];
        _vramLines = [new GuiPlotLine(_memory.Gpu, TotalColor)];
    }

    public void Show(TimeSpan deltaTime)
    {
        _frames.BeginFrame(Stopwatch.GetTimestamp(), _window?.Swapchain?.TakeWaitTime() ?? TimeSpan.Zero);
        _memory.Update(deltaTime);

        Gui.SetNextWindowPosition(new Vector2(956, 16));
        Gui.SetNextWindowSize(new Vector2(308, 538));
        Gui.SetNextWindowCollapsed(_isCollapsedAtFirst);
        var isOpen = Gui.Begin("Performance");
        _world.IsMeasuringSystems = isOpen;
        if (isOpen)
        {
            ShowFrames();
            ShowSystems();
            ShowMemory();
            ShowBudgets();
        }

        Gui.End();
    }

    public void Pause()
    {
        _frames.Pause();
        _memory.Pause();
        _world.IsMeasuringSystems = false;
    }

    public void Dispose()
    {
        _memory.Dispose();
        foreach (var line in _budgetLines)
        {
            line.Dispose();
        }
    }

    private void ShowFrames()
    {
        Gui.SeparatorText("Frames");
        var average = _frames.Average;
        var slowest = _frames.Slowest;
        Gui.Text($"{average:F2} ms, {(average > 0 ? 1000 / average : 0):F0} a second");
        Gui.Text($"Slowest: {slowest:F2} ms");
        if (_window?.Swapchain is not { } swapchain)
        {
            Gui.PlotLines("##Frames", _frames.Frames, 0, Math.Max(slowest, SixtyFramesASecond), new Vector2(Gui.AvailableSize.X, PlotHeight), _frames.FirstIndex);
            return;
        }

        Gui.Text($"Without waiting for the screen: {_frames.AverageWithoutWait:F2} ms");
        Gui.PlotLines("##Frames", _frames.Frames, 0, Math.Max(slowest, SixtyFramesASecond), new Vector2(Gui.AvailableSize.X, PlotHeight), _frames.FirstIndex);
        var isWaitingForScreen = swapchain.PresentMode == GpuPresentMode.VSync;
        if (Gui.Checkbox("Wait for the screen (vsync)", ref isWaitingForScreen))
        {
            var presentMode = isWaitingForScreen ? GpuPresentMode.VSync : GpuPresentMode.Immediate;
            if (!swapchain.SetParameters(swapchain.Composition, presentMode).IsError)
            {
                _frames.Clear();
            }
        }
    }

    private void ShowSystems()
    {
        Gui.SeparatorText("Systems");
        _systems.Update(_world);
        if (_systems.ListedCount == 0)
        {
            Gui.TextDisabled("No system ran in the last frames.");
            return;
        }

        if (!Gui.BeginTable("Systems", SystemHeaders))
        {
            return;
        }

        foreach (var row in _systems.Rows)
        {
            if (row.IsListed)
            {
                ShowSystem(row.ShortName, row.Name, row.ExecuteMilliseconds, row.ApplyMilliseconds, row.ChunkCount);
            }
        }

        ShowSystem("All", "All the systems in this list", _systems.ExecuteMilliseconds, _systems.ApplyMilliseconds, _systems.ChunkCount);
        Gui.EndTable();
    }

    private static void ShowSystem(
        string shortName,
        string name,
        float executeMilliseconds,
        float applyMilliseconds,
        int chunkCount)
    {
        Gui.NextColumn();
        Gui.Text(shortName);
        Gui.Tooltip(name);
        Gui.NextColumn();
        Gui.Text($"{executeMilliseconds:F2}");
        Gui.Tooltip("Milliseconds a frame that the system took, on all threads together");
        Gui.NextColumn();
        Gui.Text($"{applyMilliseconds:F2}");
        Gui.Tooltip("Milliseconds a frame that applying the system's changes took, on the main thread");
        Gui.NextColumn();
        Gui.Text($"{chunkCount:N0}");
        Gui.Tooltip("Chunks of entities that the system went through in a frame");
    }

    private void ShowMemory()
    {
        Gui.SeparatorText("Memory");
        var last = _memory.LastIndex;
        Gui.Text($"RAM: {_memory.Total.Span[last]:N1} MB", TotalColor);
        Gui.Text($"C# (Managed): {_memory.Objects.Span[last]:N1} MB", ObjectsColor);
        Gui.Text($"Native (Unmanaged): {_memory.Native.Span[last]:N1} MB", NativeColor);
        Gui.Text($"Budgets (the engine's own): {_memory.Budgeted.Span[last]:N1} MB", BudgetedColor);
        Gui.Text($"Garbage collections: {_memory.CollectionCount:N0}", CollectionsColor);
        Gui.Text($"Allocated: {_memory.AllocatedBytesPerSecond / 1000:N1} KB a second");
        ShowMemoryPlot("##RAM", _ramLines);
        if (!_memory.IsGpuMeasured)
        {
            Gui.Text("VRAM: only measured on macOS");
            return;
        }

        Gui.Text($"VRAM: {_memory.Gpu.Span[last]:N1} MB", TotalColor);
        ShowMemoryPlot("##VRAM", _vramLines);
    }

    private void ShowBudgets()
    {
        Gui.SeparatorText("Memory budgets");
        if (_memoryManager.IsStruggling)
        {
            Gui.Text("Over budget: the game is short of memory"u8, OverBudgetColor);
        }

        var budgets = _memoryManager.Budgets;
        for (var i = 0; i < budgets.Length && i < _budgetLines.Length; i++)
        {
            var budget = budgets[i];
            var line = _budgetLines[i];
            line.Clear();
            _ = line.AppendFormat("{0}: {1:N1} of {2:N0} MB, at most {3:N1}"u8, budget.Name, budget.Committed / BudgetMegabyte, budget.Limit / BudgetMegabyte, budget.Peak / BudgetMegabyte);
            Gui.Text(line.AsUtf8(), budget.IsOver ? OverBudgetColor : BudgetedColor);
        }
    }

    private void ShowMemoryPlot(string label, ReadOnlySpan<GuiPlotLine> lines)
    {
        var highest = 0f;
        foreach (var value in lines[0].Values.Span)
        {
            highest = Math.Max(highest, value);
        }

        Gui.PlotLines(label, lines, 0, Math.Max(highest, 1) * 1.1f, new Vector2(Gui.AvailableSize.X, PlotHeight), _memory.FirstIndex);
    }
}
