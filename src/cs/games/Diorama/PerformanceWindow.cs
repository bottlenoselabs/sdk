// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.ImGui;

namespace Diorama;

/// <summary>
///     Shows how long frames take, how much memory the game uses, and how much there is to the model.
/// </summary>
internal sealed class PerformanceWindow
{
    private static readonly Vector4 TotalColor = new(0.4f, 0.65f, 1, 1);
    private static readonly Vector4 ObjectsColor = new(0.4f, 0.9f, 0.4f, 1);
    private static readonly Vector4 NativeColor = new(1, 0.4f, 0.4f, 1);
    private static readonly Vector4 CollectionsColor = new(1, 0.85f, 0.2f, 1);

    private bool _isWaitingForScreen = true;

    /// <summary>
    ///     Shows the window.
    /// </summary>
    /// <returns><c>true</c> if the user changed <paramref name="isWaitingForScreen" />; otherwise, <c>false</c>.</returns>
    public bool Show(
        FrameTimes times,
        MemoryHistory memory,
        ModelInfo model,
        int drawCount,
        int drawnTriangleCount,
        out bool isWaitingForScreen)
    {
        var isChanged = false;
        Gui.SetNextWindowPosition(new Vector2(956, 16));
        Gui.SetNextWindowSize(new Vector2(308, 538));
        if (Gui.Begin("Performance"))
        {
            isChanged = ShowFrames(times);
            ShowMemory(memory);
            ShowModel(model, drawCount, drawnTriangleCount);
        }

        Gui.End();
        isWaitingForScreen = _isWaitingForScreen;
        return isChanged;
    }

    private bool ShowFrames(FrameTimes times)
    {
        Gui.SeparatorText("Frames");
        var average = times.Average;
        Gui.Text($"{average:F2} ms, {(average > 0 ? 1000 / average : 0):F0} a second");
        Gui.Text($"Slowest: {times.Slowest:F2} ms");
        Gui.Text($"Drawing, on the CPU: {times.AverageDrawing:F2} ms");
        // At least a frame at 60 a second, so small differences don't look big
        Gui.PlotLines("##Frames", times.Frames, 0, Math.Max(times.Slowest, 1000f / 60), new Vector2(Gui.AvailableSize.X, 48), times.FirstIndex);
        // While it waits, all models that are fast enough take as long as the screen does
        return Gui.Checkbox("Wait for the screen (vsync)", ref _isWaitingForScreen);
    }

    private static void ShowMemory(MemoryHistory memory)
    {
        Gui.SeparatorText("Memory");
        Gui.Text($"RAM: {memory.Total.Span[memory.LastIndex]:N1} MB", TotalColor);
        Gui.Text($"C# (Managed): {memory.Objects.Span[memory.LastIndex]:N1} MB", ObjectsColor);
        Gui.Text($"Native (Unmanaged): {memory.Native.Span[memory.LastIndex]:N1} MB", NativeColor);
        Gui.Text($"Garbage collections: {memory.CollectionCount:N0}", CollectionsColor);
        ShowMemoryChart(
            "##RAM",
            memory,
            [
                new(memory.Total, TotalColor),
                new(memory.Collections, CollectionsColor with { W = 0.5f }, IsBars: true),
                new(memory.Native, NativeColor),
                new(memory.Objects, ObjectsColor)
            ]);
        if (!GpuMemory.IsMeasured)
        {
            Gui.Text("VRAM: only measured on macOS");
            return;
        }

        Gui.Text($"VRAM: {memory.Gpu.Span[memory.LastIndex]:N1} MB", TotalColor);
        ShowMemoryChart("##VRAM", memory, [new(memory.Gpu, TotalColor)]);
    }

    // The first line is the highest. The chart ends a bit above it, so that it isn't at the edge
    private static void ShowMemoryChart(
        string label,
        MemoryHistory memory,
        ReadOnlySpan<GuiPlotLine> lines)
    {
        var highest = 0f;
        foreach (var value in lines[0].Values.Span)
        {
            highest = Math.Max(highest, value);
        }

        Gui.PlotLines(label, lines, 0, Math.Max(highest, 1) * 1.1f, new Vector2(Gui.AvailableSize.X, 48), memory.FirstIndex);
    }

    private static void ShowModel(
        ModelInfo model,
        int drawCount,
        int drawnTriangleCount)
    {
        Gui.SeparatorText("Model");
        if (model.LoadTime is { } loadTime)
        {
            Gui.Text($"Loaded in {loadTime.TotalMilliseconds:F0} ms, {ToMegabytes(model.FileSize):N1} MB file");
        }
        else
        {
            Gui.Text($"Hot reloaded, {ToMegabytes(model.FileSize):N1} MB file");
        }

        // Fewer are drawn when parts far away have levels of detail
        Gui.Text($"{model.TriangleCount:N0} triangles, {drawnTriangleCount:N0} drawn");
        Gui.Text($"{model.VertexCount:N0} vertices");
        Gui.Text($"{drawCount:N0} draw {(drawCount == 1 ? "call" : "calls")}");
        Gui.Text($"Mesh on the GPU: {ToMegabytes(model.MeshSize):N1} MB");
        Gui.Text($"Textures on the GPU: {ToMegabytes(model.TextureSize):N1} MB for {model.TextureCount}");
    }

    private static double ToMegabytes(long bytes)
    {
        return bytes / 1_000_000.0;
    }
}
