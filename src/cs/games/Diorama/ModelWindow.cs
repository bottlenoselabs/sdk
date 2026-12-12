// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.ImGui;

namespace Diorama;

internal static class ModelWindow
{
    public static void Show(
        ModelInfo model,
        int drawCount,
        int drawnTriangleCount)
    {
        Gui.SetNextWindowPosition(new Vector2(956, 562));
        Gui.SetNextWindowSize(new Vector2(308, 142));
        if (Gui.Begin("Model"))
        {
            if (model.LoadTime is { } loadTime)
            {
                Gui.Text($"Loaded in {loadTime.TotalMilliseconds:F0} ms, {ToMegabytes(model.FileSize):N1} MB file");
            }
            else
            {
                Gui.Text($"Hot reloaded, {ToMegabytes(model.FileSize):N1} MB file");
            }

            Gui.Text($"{model.TriangleCount:N0} triangles, {drawnTriangleCount:N0} drawn");
            Gui.Text($"{model.VertexCount:N0} vertices");
            Gui.Text($"{drawCount:N0} draw {(drawCount == 1 ? "call" : "calls")}");
            Gui.Text($"Mesh on the GPU: {ToMegabytes(model.MeshSize):N1} MB");
            Gui.Text($"Textures on the GPU: {ToMegabytes(model.TextureSize):N1} MB for {model.TextureCount}");
        }

        Gui.End();
    }

    private static double ToMegabytes(long bytes)
    {
        return bytes / 1_000_000.0;
    }
}
