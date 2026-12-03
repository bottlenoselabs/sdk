// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.ImGui.Interop;

namespace bottlenoselabs.ImGui.Tests;

[Collection("ImGui")]
public sealed unsafe class GuiTests : IDisposable
{
    private readonly ImGuiContext* _context;

    public GuiTests()
    {
        Assert.SkipUnless(TryInitialize(), "Needs the native ImGui library: run ext/build-imgui.sh");

        _context = ImGui_CreateContext(null);
        var io = ImGui_GetIO();
        io->IniFilename = default;
        io->DisplaySize = new Vector2(1280, 720);
        io->ConfigFlags |= ImGuiConfigFlags.ImGuiConfigFlags_DockingEnable;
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
    public void ClickingACheckboxChecksIt()
    {
        var isChecked = false;
        var changes = 0;

        Click(0.1f, () => changes += Gui.Checkbox("Pause", ref isChecked) ? 1 : 0);

        Assert.True(isChecked);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ClickingASliderSetsItsValue()
    {
        var value = 0f;

        Click(0.35f, () => Gui.Slider("##Speed", ref value, 0, 10));

        Assert.InRange(value, 3, 4);
    }

    [Fact]
    public void ClickingAnItemOfAComboSelectsIt()
    {
        var selectedIndex = 0;
        var changes = 0;
        string[] items = ["Same name", "Same name", "Other"];
        void Show() => changes += Gui.Combo("##Texture", ref selectedIndex, items) ? 1 : 0;

        var box = Click(0.5f, Show);
        Assert.Equal(0, changes);

        // The list is below the box, with each item about as high as a line of text
        var style = ImGui_GetStyle();
        var lineHeight = ImGui_GetTextLineHeightWithSpacing();
        ClickAt(new Vector2(box.X, box.Y + (ImGui_GetFrameHeight() / 2) + style->WindowPadding.Y + (lineHeight * 1.5f)), Show);

        Assert.Equal(1, selectedIndex);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ACollapsedWindowIsOpenedByTheUserOnly()
    {
        var isOpen = true;
        void Show()
        {
            ImGui_NewFrame();
            Gui.SetNextWindowCollapsed(true);
            isOpen = Gui.Begin("Viewer");
            Gui.End();
            EndFrame();
        }

        Show();
        Show();
        Assert.False(isOpen);

        // As the arrow in its title does. It isn't collapsed again by the next frames
        ImGui_SetWindowCollapsedStr("Viewer"u8, false, ImGuiCond.ImGuiCond_Always);
        Show();
        Show();
        Assert.True(isOpen);
    }

    [Fact]
    public void PlotLinesHasTheSizeItIsGiven()
    {
        var size = Vector2.Zero;

        RunFrame(() =>
        {
            Gui.PlotLines("##Frames", [3, 1, 2], 0, 4, new Vector2(120, 40), firstIndex: 1);
            size = ImGui_GetItemRectSize();
        });

        Assert.Equal(new Vector2(120, 40), size);
    }

    [Fact]
    public void SeveralPlotLinesAreInTheSamePlace()
    {
        var (one, several) = (0f, 0f);

        RunFrame(() =>
        {
            var start = ImGui_GetCursorPosY();
            Gui.PlotLines("##One", [3, 1, 2], 0, 4, new Vector2(120, 40));
            one = ImGui_GetCursorPosY() - start;

            start = ImGui_GetCursorPosY();
            GuiPlotLine[] lines = [new(new float[] { 3, 1, 2 }, Vector4.One), new(new float[] { 0, float.MaxValue, 0 }, Vector4.UnitW, IsBars: true)];
            Gui.PlotLines("##Several", lines, 0, 4, new Vector2(120, 40));
            several = ImGui_GetCursorPosY() - start;
        });

        Assert.True(one >= 40);
        Assert.Equal(one, several);
    }

    [Fact]
    public void TextsAndPlotLinesMakeNoGarbage()
    {
        var values = new float[] { 3, 1, 2 };
        var text = "Frames".ToCharArray();
        var size = 0L;
        for (var i = 0; i < 2; i++)
        {
            // The first time, there's also what .NET only does once
            RunFrame(() =>
            {
                var start = GC.GetAllocatedBytesForCurrentThread();
                Gui.Text(text.AsSpan(0, 5), Vector4.One);
                Gui.Text($"{values.Length} values, {values[0]:F2} is the first");
                Gui.Text($"{values.Length} values", Vector4.One);
                Gui.TextWrapped("This is longer than the others, as what explains something is: more than a hundred characters, over two lines.");
                ReadOnlySpan<GuiPlotLine> lines = [new(values, Vector4.One), new(values, Vector4.UnitW, IsBars: true)];
                Gui.PlotLines("##Lines", lines, 0, 4, new Vector2(120, 40));
                size = GC.GetAllocatedBytesForCurrentThread() - start;
            });
        }

        Assert.Equal(0, size);
    }

    [Fact]
    public void ButtonsInATablesRowsAreToldApart()
    {
        var pressed = string.Empty;

        Click(0.5f, () =>
        {
            if (Gui.BeginTable("Assets", ["Name", string.Empty]))
            {
                foreach (var name in (string[])["First", "Second"])
                {
                    Gui.PushId(name);
                    Gui.NextColumn();
                    Gui.TextWrapped(name);
                    Gui.NextColumn();
                    if (Gui.SmallButton("Cook"))
                    {
                        pressed += name;
                    }

                    Gui.PopId();
                }

                // The table's last item is its own; the click is for the second button
                var (minimum, maximum) = (ImGui_GetItemRectMin(), ImGui_GetItemRectMax());
                Gui.EndTable();
                ImGui_SetCursorScreenPos(minimum);
                ImGui_Dummy(maximum - minimum);
            }
        });

        Assert.Equal("Second", pressed);
    }

    [Fact]
    public void DraggingAnImageDoesNotMoveTheWindow()
    {
        var io = ImGui_GetIO();
        var total = Vector2.Zero;
        var wheelTotal = 0f;
        var (imagePosition, windowPosition) = (Vector2.Zero, Vector2.Zero);
        void Show()
        {
            Gui.DragImage("View", new ImTextureRef { _TexID = 1 }, new Vector2(100, 100), out var drag, out var wheel);
            total += drag;
            wheelTotal += wheel;
            (imagePosition, windowPosition) = (ImGui_GetItemRectMin(), ImGui_GetWindowPos());
        }

        RunFrame(Show);
        RunFrame(Show);
        var windowPositionBefore = windowPosition;
        ImGuiIO_AddMousePosEvent(io, imagePosition.X + 50, imagePosition.Y + 50);
        RunFrame(Show);
        ImGuiIO_AddMouseWheelEvent(io, 0, 2);
        RunFrame(Show);
        ImGuiIO_AddMouseButtonEvent(io, 0, true);
        RunFrame(Show);
        ImGuiIO_AddMousePosEvent(io, imagePosition.X + 250, imagePosition.Y + 60); // Outside of it
        RunFrame(Show);
        ImGuiIO_AddMouseButtonEvent(io, 0, false);
        RunFrame(Show);
        ImGuiIO_AddMousePosEvent(io, imagePosition.X, imagePosition.Y);
        RunFrame(Show);

        Assert.Equal(new Vector2(200, 10), total);
        Assert.Equal(2, wheelTotal);
        Assert.Equal(windowPositionBefore, windowPosition);
    }

    [Fact]
    public void AComboCanHaveNothingSelected()
    {
        var selectedIndex = -1;

        RunFrame(() => Gui.Combo("Texture", ref selectedIndex, ["One"]));

        Assert.Equal(-1, selectedIndex);
    }

    [Fact]
    public void TextCanBeLongAndHaveAnyCharacters()
    {
        var text = new string('é', 5000) + "%s";
        var width = 0f;

        RunFrame(() =>
        {
            Gui.Text(text);
            width = ImGui_GetItemRectSize().X;
        });

        Assert.True(width > 5000);
    }

    [Fact]
    public void AWindowIsPlacedInTheMainWindow()
    {
        var position = Vector2.Zero;

        for (var i = 0; i < 2; i++)
        {
            ImGui_NewFrame();
            Gui.DockSpaceOverMainWindow();
            Gui.SetNextWindowPosition(new Vector2(100, 50));
            Gui.SetNextWindowSize(new Vector2(300, 200));
            Gui.Begin("Placed");
            position = ImGui_GetWindowPos();
            Gui.End();
            EndFrame();
        }

        Assert.Equal(new Vector2(100, 50), position);
    }

    // Returns where it clicked: at a part of the control's width
    private static Vector2 Click(float x, Action showControl)
    {
        var position = Vector2.Zero;
        for (var i = 0; i < 2; i++)
        {
            RunFrame(() =>
            {
                showControl();
                var minimum = ImGui_GetItemRectMin();
                position = minimum + (ImGui_GetItemRectSize() * new Vector2(x, 0.5f));
            });
        }

        ClickAt(position, showControl);
        return position;
    }

    private static void ClickAt(Vector2 position, Action showControl)
    {
        var io = ImGui_GetIO();
        ImGuiIO_AddMousePosEvent(io, position.X, position.Y);
        RunFrame(showControl);
        ImGuiIO_AddMouseButtonEvent(io, 0, true);
        RunFrame(showControl);
        ImGuiIO_AddMouseButtonEvent(io, 0, false);
        RunFrame(showControl);
        RunFrame(showControl);
    }

    private static void RunFrame(Action showControls)
    {
        ImGui_NewFrame();
        Gui.SetNextWindowSize(new Vector2(400, 300));
        if (Gui.Begin("Tools"))
        {
            showControls();
        }

        Gui.End();
        EndFrame();
    }

    private static void EndFrame()
    {
        ImGui_Render();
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
