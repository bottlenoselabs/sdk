// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using static bottlenoselabs.ImGui.Interop;

namespace bottlenoselabs.ImGui.Tests;

[Collection("ImGui")] // It has one context for the process, so its tests can't run at the same time
public sealed unsafe class InteropTests : IDisposable
{
    private readonly ImGuiContext* _context;

    public InteropTests()
    {
        Assert.SkipUnless(TryInitialize(), "Needs the native ImGui library: run ext/build-imgui.sh");

        _context = ImGui_CreateContext(null);
        var io = ImGui_GetIO();
        io->IniFilename = default; // Don't save window positions
        io->DisplaySize = new Vector2(1280, 720);
        io->BackendFlags |= ImGuiBackendFlags.ImGuiBackendFlags_RendererHasTextures;
    }

    public void Dispose()
    {
        if (_context != null)
        {
            ImGui_DestroyContext(_context);
        }
    }

    [Fact]
    public void StructsHaveTheSizesImGuiWasBuiltWith()
    {
        var isSame = ImGui_DebugCheckVersionAndDataLayout(
            "1.93.1"u8,
            (ulong)sizeof(ImGuiIO),
            (ulong)sizeof(ImGuiStyle),
            (ulong)sizeof(Vector2),
            (ulong)sizeof(Vector4),
            (ulong)sizeof(ImDrawVert),
            sizeof(ushort));

        Assert.True(isSame);
    }

    [Fact]
    public void EveryFunctionIsInTheNativeLibrary()
    {
        var library = NativeLibrary.Load("dcimgui", typeof(InteropTests).Assembly, DllImportSearchPath.AssemblyDirectory);
        var names = typeof(Interop).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(static method => method.Name.StartsWith("Im", StringComparison.Ordinal))
            .Select(static method => method.Name)
            .ToArray();

        Assert.True(names.Length > 700);
        Assert.DoesNotContain(names, name => !NativeLibrary.TryGetExport(library, name, out _));
    }

    [Fact]
    public void ClickingAButtonPressesIt()
    {
        var io = ImGui_GetIO();
        var center = Vector2.Zero;
        var presses = 0;

        for (var frame = 0; frame < 6; frame++)
        {
            switch (frame)
            {
                case 2:
                    ImGuiIO_AddMousePosEvent(io, center.X, center.Y);
                    break;
                case 3:
                    ImGuiIO_AddMouseButtonEvent(io, 0, true);
                    break;
                case 4:
                    ImGuiIO_AddMouseButtonEvent(io, 0, false);
                    break;
            }

            DrawFrame(() =>
            {
                if (ImGui_Button("Reload"u8))
                {
                    presses++;
                }

                center = (ImGui_GetItemRectMin() + ImGui_GetItemRectMax()) / 2;
            });
        }

        Assert.Equal(1, presses);
    }

    [Fact]
    public void DrawDataHasVerticesInsideTheDisplay()
    {
        for (var frame = 0; frame < 3; frame++)
        {
            DrawFrame(static () => ImGui_TextUnformatted("100% ready"u8));
        }

        var drawData = ImGui_GetDrawData();
        Assert.True(drawData->CmdLists.Size > 0);
        var vertexCount = 0;
        for (var i = 0; i < drawData->CmdLists.Size; i++)
        {
            var vertices = drawData->CmdLists.Data[i]->VtxBuffer;
            vertexCount += vertices.Size;
            foreach (var vertex in new ReadOnlySpan<ImDrawVert>(vertices.Data, vertices.Size))
            {
                Assert.InRange(vertex.pos.X, 0, 1280);
                Assert.InRange(vertex.pos.Y, 0, 720);
                Assert.InRange(vertex.uv.X, 0, 1);
                Assert.InRange(vertex.uv.Y, 0, 1);
            }
        }

        Assert.Equal(drawData->TotalVtxCount, vertexCount);
    }

    [Fact]
    public void GlyphsHaveTheirBitfields()
    {
        var letter = default(ImFontGlyph);
        var space = default(ImFontGlyph);
        DrawFrame(() =>
        {
            var font = ImGui_GetFontBaked();
            letter = *ImFontBaked_FindGlyph(font, 'A');
            space = *ImFontBaked_FindGlyph(font, ' ');
        });

        Assert.Equal('A', letter.Codepoint);
        Assert.True(letter.Visible);
        Assert.False(letter.Colored);
        Assert.Equal(' ', space.Codepoint);
        Assert.False(space.Visible);
    }

    private static void DrawFrame(Action drawWindow)
    {
        ImGui_NewFrame();
        if (ImGui_Begin("Tools"u8, null, ImGuiWindowFlags.ImGuiWindowFlags_None))
        {
            drawWindow();
        }

        ImGui_End();
        ImGui_Render();

        // What a renderer does, without a GPU: say that each texture was created or updated
        var textures = ImGui_GetDrawData()->Textures;
        for (var i = 0; i < textures->Size; i++)
        {
            var texture = textures->Data[i];
            if (texture->Status == ImTextureStatus.ImTextureStatus_WantCreate)
            {
                ImTextureData_SetTexID(texture, 1);
            }

            ImTextureData_SetStatus(texture, ImTextureStatus.ImTextureStatus_OK);
        }
    }
}
