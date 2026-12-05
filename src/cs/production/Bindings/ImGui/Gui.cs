// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.ImGui.Interop;

namespace bottlenoselabs.ImGui;

/// <summary>
///     Dear ImGui's controls, for development tools. Call them each frame: a control is shown if it's called, and returns what the user did
///     with it.
/// </summary>
/// <remarks>
///     <para>
///         Controls are told apart by their label, so two in one window need different ones. What's after <c>##</c> isn't shown:
///         <c>Reload##Textures</c> and <c>Reload##Models</c> are two buttons that both say Reload.
///     </para>
///     <para>
///         This has the controls that tools have needed so far. <see cref="Interop" /> has everything, and can be mixed with this.
///     </para>
/// </remarks>
public static unsafe class Gui
{
    // Enough for most labels. Longer text is put in an array
    private const int StackSize = 256;

    /// <summary>
    ///     Gets the size of what's left of the window, from the next control to its bottom right.
    /// </summary>
    public static Vector2 AvailableSize => ImGui_GetContentRegionAvail();

    /// <summary>
    ///     Gets how many pixels there are for each unit of size where the window is, such as 2 on many laptops. For textures that are drawn for
    ///     <see cref="Image" />.
    /// </summary>
    public static float PixelDensity => Math.Max(ImGui_GetWindowViewport()->FramebufferScale.X, 1);

    /// <summary>
    ///     Begins a window, which the controls until <see cref="End" /> are in. Always call <see cref="End" />, whatever this returns.
    /// </summary>
    /// <param name="title">The title, which also tells windows apart.</param>
    /// <param name="flags">How the window looks and behaves.</param>
    /// <returns><c>true</c> if the window's controls can be seen; <c>false</c> if they can be skipped, such as when it's collapsed.</returns>
    public static bool Begin(ReadOnlySpan<char> title, GuiWindowFlags flags = GuiWindowFlags.None)
    {
        fixed (byte* titlePointer = ToUtf8(title, stackalloc byte[StackSize]))
        {
            return ImGui_Begin(titlePointer, null, (ImGuiWindowFlags)flags);
        }
    }

    /// <summary>
    ///     Begins a window with a button to close it. Always call <see cref="End" />, whatever this returns.
    /// </summary>
    /// <param name="title">The title, which also tells windows apart.</param>
    /// <param name="isOpen">Becomes <c>false</c> when the user closes the window. Don't call this while it is.</param>
    /// <param name="flags">How the window looks and behaves.</param>
    /// <returns><c>true</c> if the window's controls can be seen; <c>false</c> if they can be skipped, such as when it's collapsed.</returns>
    public static bool Begin(
        ReadOnlySpan<char> title,
        ref bool isOpen,
        GuiWindowFlags flags = GuiWindowFlags.None)
    {
        fixed (byte* titlePointer = ToUtf8(title, stackalloc byte[StackSize]))
        {
            CBool isOpenNative = isOpen;
            var isVisible = ImGui_Begin(titlePointer, &isOpenNative, (ImGuiWindowFlags)flags);
            isOpen = isOpenNative;
            return isVisible;
        }
    }

    /// <summary>
    ///     Ends the window.
    /// </summary>
    public static void End()
    {
        ImGui_End();
    }

    /// <summary>
    ///     Sets the position of the next window. Call it before <see cref="Begin(ReadOnlySpan{char}, GuiWindowFlags)" />.
    /// </summary>
    /// <param name="position">The position of its top left corner in the application's main window.</param>
    /// <param name="condition">When to set it.</param>
    public static void SetNextWindowPosition(Vector2 position, GuiCondition condition = GuiCondition.FirstUse)
    {
        // ImGui's own positions are on the desktop when its windows can leave the main one
        ImGui_SetNextWindowPos(ImGui_GetMainViewport()->Pos + position, GetCondition(condition));
    }

    /// <summary>
    ///     Sets the size of the next window. Call it before <see cref="Begin(ReadOnlySpan{char}, GuiWindowFlags)" />.
    /// </summary>
    /// <param name="size">The size.</param>
    /// <param name="condition">When to set it.</param>
    public static void SetNextWindowSize(Vector2 size, GuiCondition condition = GuiCondition.FirstUse)
    {
        ImGui_SetNextWindowSize(size, GetCondition(condition));
    }

    /// <summary>
    ///     Sets whether the next window is collapsed, so only its title is shown until the user opens it.
    /// </summary>
    /// <param name="isCollapsed">Whether it's collapsed.</param>
    /// <param name="condition">When to set it.</param>
    public static void SetNextWindowCollapsed(bool isCollapsed, GuiCondition condition = GuiCondition.FirstUse)
    {
        ImGui_SetNextWindowCollapsed(isCollapsed, GetCondition(condition));
    }

    /// <summary>
    ///     Lets windows be docked to the edges of the application's main window. The game stays visible, and gets the mouse, where nothing is
    ///     docked. Call it each frame, before the windows.
    /// </summary>
    public static void DockSpaceOverMainWindow()
    {
        ImGui_DockSpaceOverViewportEx(0, null, ImGuiDockNodeFlags.ImGuiDockNodeFlags_PassthruCentralNode, null);
    }

    /// <summary>
    ///     Shows text.
    /// </summary>
    /// <param name="text">The text.</param>
    public static void Text(ReadOnlySpan<char> text)
    {
        fixed (byte* textPointer = ToUtf8(text, stackalloc byte[StackSize]))
        {
            ImGui_TextUnformatted(textPointer);
        }
    }

    /// <summary>
    ///     Shows text with values in it, such as <c>$"{count} triangles"</c>. It doesn't become a string, so it makes no garbage.
    /// </summary>
    /// <param name="text">The text.</param>
    public static void Text(ref DefaultInterpolatedStringHandler text)
    {
        Text(text.Text);
        text.Clear();
    }

    /// <summary>
    ///     Shows text with values in it in a color. It doesn't become a string, so it makes no garbage.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The color's red, green, blue and opacity, from 0 to 1.</param>
    public static void Text(ref DefaultInterpolatedStringHandler text, Vector4 color)
    {
        Text(text.Text, color);
        text.Clear();
    }

    /// <summary>
    ///     Shows text in a color.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The color's red, green, blue and opacity, from 0 to 1.</param>
    public static void Text(ReadOnlySpan<char> text, Vector4 color)
    {
        ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_Text, color);
        Text(text);
        ImGui_PopStyleColor();
    }

    /// <summary>
    ///     Shows text that goes on in the next line where the window ends.
    /// </summary>
    /// <param name="text">The text.</param>
    public static void TextWrapped(ReadOnlySpan<char> text)
    {
        ImGui_PushTextWrapPos(0);
        Text(text);
        ImGui_PopTextWrapPos();
    }

    /// <summary>
    ///     Shows a line across the window.
    /// </summary>
    public static void Separator()
    {
        ImGui_Separator();
    }

    /// <summary>
    ///     Shows a line across the window with a heading in it.
    /// </summary>
    /// <param name="text">The heading.</param>
    public static void SeparatorText(ReadOnlySpan<char> text)
    {
        fixed (byte* textPointer = ToUtf8(text, stackalloc byte[StackSize]))
        {
            ImGui_SeparatorText(textPointer);
        }
    }

    /// <summary>
    ///     Puts the next control to the right of the previous one, instead of below it.
    /// </summary>
    public static void SameLine()
    {
        ImGui_SameLine();
    }

    /// <summary>
    ///     Shows the controls until <see cref="EndDisabled" /> in gray, and the user can't change them.
    /// </summary>
    /// <param name="isDisabled">If <c>false</c>, the controls are as usual. <see cref="EndDisabled" /> has to be called all the same.</param>
    public static void BeginDisabled(bool isDisabled = true)
    {
        ImGui_BeginDisabled(isDisabled);
    }

    /// <summary>
    ///     Ends what <see cref="BeginDisabled" /> began.
    /// </summary>
    public static void EndDisabled()
    {
        ImGui_EndDisabled();
    }

    /// <summary>
    ///     Shows a button.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <returns><c>true</c> if the user pressed it; otherwise, <c>false</c>.</returns>
    public static bool Button(ReadOnlySpan<char> label)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_Button(labelPointer);
        }
    }

    /// <summary>
    ///     Shows a button that's as high as text, for between other text.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <returns><c>true</c> if the user pressed it; otherwise, <c>false</c>.</returns>
    public static bool SmallButton(ReadOnlySpan<char> label)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_SmallButton(labelPointer);
        }
    }

    /// <summary>
    ///     Shows a checkbox.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="isChecked">Whether it's checked.</param>
    /// <returns><c>true</c> if the user changed it; otherwise, <c>false</c>.</returns>
    public static bool Checkbox(ReadOnlySpan<char> label, ref bool isChecked)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            CBool isCheckedNative = isChecked;
            var isChanged = ImGui_Checkbox(labelPointer, &isCheckedNative);
            isChecked = isCheckedNative;
            return isChanged;
        }
    }

    /// <summary>
    ///     Shows a slider for a number. Ctrl+click (Cmd+click on macOS) lets the user type one, which can be outside of the range.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="value">The number.</param>
    /// <param name="minimum">The number at the left.</param>
    /// <param name="maximum">The number at the right.</param>
    /// <returns><c>true</c> if the user changed it; otherwise, <c>false</c>.</returns>
    public static bool Slider(
        ReadOnlySpan<char> label,
        ref float value,
        float minimum,
        float maximum)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (float* valuePointer = &value)
        {
            return ImGui_SliderFloat(labelPointer, valuePointer, minimum, maximum);
        }
    }

    /// <summary>
    ///     Shows a slider for an angle, in degrees, from -360 to 360.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="radians">The angle, in radians.</param>
    /// <returns><c>true</c> if the user changed it; otherwise, <c>false</c>.</returns>
    public static bool SliderAngle(ReadOnlySpan<char> label, ref float radians)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (float* radiansPointer = &radians)
        {
            return ImGui_SliderAngle(labelPointer, radiansPointer);
        }
    }

    /// <summary>
    ///     Shows a color, which the user can change with numbers or by picking one.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="color">The color's red, green and blue, from 0 to 1.</param>
    /// <returns><c>true</c> if the user changed it; otherwise, <c>false</c>.</returns>
    public static bool ColorEdit(ReadOnlySpan<char> label, ref Vector3 color)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (Vector3* colorPointer = &color)
        {
            return ImGui_ColorEdit3(labelPointer, (float*)colorPointer, ImGuiColorEditFlags.ImGuiColorEditFlags_None);
        }
    }

    /// <summary>
    ///     Shows a list to choose one thing from, which opens when it's clicked.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="selectedIndex">The index of what's chosen. Nothing is if there's no such item, such as for -1.</param>
    /// <param name="items">The names of what to choose from.</param>
    /// <returns><c>true</c> if the user chose something else; otherwise, <c>false</c>.</returns>
    public static bool Combo(
        ReadOnlySpan<char> label,
        ref int selectedIndex,
        ReadOnlySpan<string> items)
    {
        var selectedItem = selectedIndex >= 0 && selectedIndex < items.Length ? items[selectedIndex] : string.Empty;
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (byte* selectedItemPointer = ToUtf8(selectedItem, stackalloc byte[StackSize]))
        {
            if (!ImGui_BeginCombo(labelPointer, selectedItemPointer, ImGuiComboFlags.ImGuiComboFlags_None))
            {
                return false;
            }
        }

        var previousIndex = selectedIndex;
        Span<byte> buffer = stackalloc byte[StackSize];
        for (var i = 0; i < items.Length; i++)
        {
            // By index, because two items can have the same name
            ImGui_PushIDInt(i);
            fixed (byte* itemPointer = ToUtf8(items[i], buffer))
            {
                if (ImGui_SelectableEx(itemPointer, i == previousIndex, ImGuiSelectableFlags.ImGuiSelectableFlags_None, Vector2.Zero))
                {
                    selectedIndex = i;
                }
            }

            ImGui_PopID();
        }

        ImGui_EndCombo();
        return selectedIndex != previousIndex;
    }

    /// <summary>
    ///     Shows numbers as a line, such as how long the last frames took.
    /// </summary>
    /// <param name="label">The label, to the right of it.</param>
    /// <param name="values">The numbers, from left to right.</param>
    /// <param name="minimum">The number at the bottom.</param>
    /// <param name="maximum">The number at the top.</param>
    /// <param name="size">How big to show it, without the label.</param>
    /// <param name="firstIndex">
    ///     The index of the number at the left, if the oldest isn't the first in <paramref name="values" />. Those before it come after the last.
    /// </param>
    public static void PlotLines(
        ReadOnlySpan<char> label,
        ReadOnlySpan<float> values,
        float minimum,
        float maximum,
        Vector2 size,
        int firstIndex = 0)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (float* valuesPointer = values)
        {
            ImGui_PlotLinesEx(labelPointer, valuesPointer, values.Length, firstIndex, null, minimum, maximum, size, sizeof(float));
        }
    }

    /// <summary>
    ///     Shows several lines over each other, to compare them. The mouse shows the numbers of the first.
    /// </summary>
    /// <param name="label">The label, to the right of them.</param>
    /// <param name="lines">The lines. The last is in front.</param>
    /// <param name="minimum">The number at the bottom.</param>
    /// <param name="maximum">The number at the top.</param>
    /// <param name="size">How big to show them, without the label.</param>
    /// <param name="firstIndex">The index of the number at the left, the same for all lines.</param>
    public static void PlotLines(
        ReadOnlySpan<char> label,
        ReadOnlySpan<GuiPlotLine> lines,
        float minimum,
        float maximum,
        Vector2 size,
        int firstIndex = 0)
    {
        PushId(label);
        var position = ImGui_GetCursorScreenPos();
        for (var i = 0; i < lines.Length; i++)
        {
            ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_PlotLines, lines[i].Color);
            ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_PlotHistogram, lines[i].Color);
            if (i > 0)
            {
                // In the same place, without hiding the lines before it
                ImGui_SetCursorScreenPos(position);
                ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_FrameBg, Vector4.Zero);
            }

            // Only the first shows the label
            var lineLabel = i == 0 ? label : "##Line";
            ImGui_PushIDInt(i);
            var values = lines[i].Values.Span;
            if (lines[i].IsBars)
            {
                PlotBars(lineLabel, values, minimum, maximum, size, firstIndex);
            }
            else
            {
                PlotLines(lineLabel, values, minimum, maximum, size, firstIndex);
            }

            PopId();
            ImGui_PopStyleColorEx(i > 0 ? 3 : 2);
        }

        PopId();
    }

    /// <summary>
    ///     Begins a table. Only call <see cref="EndTable" /> if this returns <c>true</c>.
    /// </summary>
    /// <param name="id">What tells the table apart from others in the window. It isn't shown.</param>
    /// <param name="headers">The columns' headings. The first column gets the room that the others leave.</param>
    /// <returns><c>true</c> if the table can be seen; otherwise, <c>false</c>.</returns>
    public static bool BeginTable(ReadOnlySpan<char> id, ReadOnlySpan<string> headers)
    {
        fixed (byte* idPointer = ToUtf8(id, stackalloc byte[StackSize]))
        {
            if (!ImGui_BeginTable(idPointer, headers.Length, ImGuiTableFlags.ImGuiTableFlags_RowBg))
            {
                return false;
            }
        }

        Span<byte> buffer = stackalloc byte[StackSize];
        for (var i = 0; i < headers.Length; i++)
        {
            fixed (byte* headerPointer = ToUtf8(headers[i], buffer))
            {
                ImGui_TableSetupColumn(
                    headerPointer,
                    i == 0 ? ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthStretch : ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed);
            }
        }

        ImGui_TableHeadersRow();
        return true;
    }

    /// <summary>
    ///     Goes to the table's next column, or the first one of a new row. Call it before each cell.
    /// </summary>
    public static void NextColumn()
    {
        _ = ImGui_TableNextColumn();
    }

    /// <summary>
    ///     Ends the table.
    /// </summary>
    public static void EndTable()
    {
        ImGui_EndTable();
    }

    /// <summary>
    ///     Tells the controls until <see cref="PopId" /> apart from others with the same labels, such as the buttons in a table's rows.
    /// </summary>
    /// <param name="id">What's different about them, such as the row's name.</param>
    public static void PushId(ReadOnlySpan<char> id)
    {
        fixed (byte* idPointer = ToUtf8(id, stackalloc byte[StackSize]))
        {
            ImGui_PushID(idPointer);
        }
    }

    /// <summary>
    ///     Ends what <see cref="PushId" /> began.
    /// </summary>
    public static void PopId()
    {
        ImGui_PopID();
    }

    /// <summary>
    ///     Shows a texture.
    /// </summary>
    /// <param name="texture">The texture, from what draws ImGui.</param>
    /// <param name="size">How big to show it.</param>
    public static void Image(ImTextureRef texture, Vector2 size)
    {
        ImGui_Image(texture, size);
    }

    /// <summary>
    ///     Shows a texture that the user can drag and use the mouse wheel on, such as a view to turn. Neither moves or scrolls the window.
    /// </summary>
    /// <param name="id">What tells the image apart from others in the window. It isn't shown.</param>
    /// <param name="texture">The texture, from what draws ImGui.</param>
    /// <param name="size">How big to show it. At least 1 by 1.</param>
    /// <param name="drag">How far the mouse was dragged since the last frame, also after it leaves the image.</param>
    /// <param name="wheel">How far the mouse wheel was turned over the image since the last frame. Away from the user is positive.</param>
    public static void DragImage(
        ReadOnlySpan<char> id,
        ImTextureRef texture,
        Vector2 size,
        out Vector2 drag,
        out float wheel)
    {
        fixed (byte* idPointer = ToUtf8(id, stackalloc byte[StackSize]))
        {
            _ = ImGui_InvisibleButton(idPointer, Vector2.Max(size, Vector2.One), ImGuiButtonFlags.ImGuiButtonFlags_None);
        }

        _ = ImGui_SetItemKeyOwner(ImGuiKey.ImGuiKey_MouseWheelY);
        ImDrawList_AddImage(ImGui_GetWindowDrawList(), texture, ImGui_GetItemRectMin(), ImGui_GetItemRectMax());
        var io = ImGui_GetIO();
        drag = ImGui_IsItemActive() ? io->MouseDelta : Vector2.Zero;
        wheel = ImGui_IsItemHovered(ImGuiHoveredFlags.ImGuiHoveredFlags_None) ? io->MouseWheel : 0;
    }

    private static ImGuiCond GetCondition(GuiCondition condition)
    {
        return condition switch
        {
            GuiCondition.Once => ImGuiCond.ImGuiCond_Once,
            GuiCondition.Appearing => ImGuiCond.ImGuiCond_Appearing,
            GuiCondition.Always => ImGuiCond.ImGuiCond_Always,
            _ => ImGuiCond.ImGuiCond_FirstUseEver
        };
    }

    private static void PlotBars(
        ReadOnlySpan<char> label,
        ReadOnlySpan<float> values,
        float minimum,
        float maximum,
        Vector2 size,
        int firstIndex)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (float* valuesPointer = values)
        {
            ImGui_PlotHistogramEx(labelPointer, valuesPointer, values.Length, firstIndex, null, minimum, maximum, size, sizeof(float));
        }
    }

    private static ReadOnlySpan<byte> ToUtf8(ReadOnlySpan<char> text, Span<byte> buffer)
    {
        // With a 0 at the end, as C wants it
        if (Encoding.UTF8.GetMaxByteCount(text.Length) >= buffer.Length)
        {
            // Most texts need much less than that
            var neededSize = Encoding.UTF8.GetByteCount(text) + 1;
            if (neededSize > buffer.Length)
            {
                buffer = new byte[neededSize];
            }
        }

        var size = Encoding.UTF8.GetBytes(text, buffer);
        buffer[size] = 0;
        return buffer[..(size + 1)];
    }
}
