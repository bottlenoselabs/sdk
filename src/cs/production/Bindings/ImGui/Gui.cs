// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.ImGui.Interop;

namespace bottlenoselabs.ImGui;

public static unsafe class Gui
{
    private const int StackSize = 256;

    public static Vector2 AvailableSize => ImGui_GetContentRegionAvail();

    public static float TreeIndent => ImGui_GetTreeNodeToLabelSpacing();

    public static float PixelDensity => Math.Max(ImGui_GetWindowViewport()->FramebufferScale.X, 1);

    public static bool Begin(ReadOnlySpan<char> title, GuiWindowFlags flags = GuiWindowFlags.None)
    {
        fixed (byte* titlePointer = ToUtf8(title, stackalloc byte[StackSize]))
        {
            return ImGui_Begin(titlePointer, null, (ImGuiWindowFlags)flags);
        }
    }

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

    public static void End()
    {
        ImGui_End();
    }

    public static void SetNextWindowPosition(Vector2 position, GuiCondition condition = GuiCondition.FirstUse)
    {
        ImGui_SetNextWindowPos(ImGui_GetMainViewport()->Pos + position, GetCondition(condition));
    }

    public static void SetNextWindowSize(Vector2 size, GuiCondition condition = GuiCondition.FirstUse)
    {
        ImGui_SetNextWindowSize(size, GetCondition(condition));
    }

    public static void SetNextWindowCollapsed(bool isCollapsed, GuiCondition condition = GuiCondition.FirstUse)
    {
        ImGui_SetNextWindowCollapsed(isCollapsed, GetCondition(condition));
    }

    public static void DockSpaceOverMainWindow()
    {
        ImGui_DockSpaceOverViewportEx(0, null, ImGuiDockNodeFlags.ImGuiDockNodeFlags_PassthruCentralNode, null);
    }

    public static void Text(ReadOnlySpan<char> text)
    {
        fixed (byte* textPointer = ToUtf8(text, stackalloc byte[StackSize]))
        {
            ImGui_TextUnformatted(textPointer);
        }
    }

    public static void Text(ReadOnlySpan<byte> utf8)
    {
        fixed (byte* textPointer = utf8)
        {
            ImGui_TextUnformattedEx(textPointer, textPointer + utf8.Length);
        }
    }

    public static void Text(ReadOnlySpan<byte> utf8, Vector4 color)
    {
        ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_Text, color);
        Text(utf8);
        ImGui_PopStyleColor();
    }

    public static void Text(ref DefaultInterpolatedStringHandler text)
    {
        Text(text.Text);
        text.Clear();
    }

    public static void Text(ref DefaultInterpolatedStringHandler text, Vector4 color)
    {
        Text(text.Text, color);
        text.Clear();
    }

    public static void Text(ReadOnlySpan<char> text, Vector4 color)
    {
        ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_Text, color);
        Text(text);
        ImGui_PopStyleColor();
    }

    public static void TextWrapped(ReadOnlySpan<char> text)
    {
        ImGui_PushTextWrapPos(0);
        Text(text);
        ImGui_PopTextWrapPos();
    }

    public static void Separator()
    {
        ImGui_Separator();
    }

    public static void SeparatorText(ReadOnlySpan<char> text)
    {
        fixed (byte* textPointer = ToUtf8(text, stackalloc byte[StackSize]))
        {
            ImGui_SeparatorText(textPointer);
        }
    }

    public static void SameLine()
    {
        ImGui_SameLine();
    }

    public static void BeginDisabled(bool isDisabled = true)
    {
        ImGui_BeginDisabled(isDisabled);
    }

    public static void EndDisabled()
    {
        ImGui_EndDisabled();
    }

    public static bool Button(ReadOnlySpan<char> label)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_Button(labelPointer);
        }
    }

    public static bool SmallButton(ReadOnlySpan<char> label)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_SmallButton(labelPointer);
        }
    }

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

    public static bool SliderAngle(ReadOnlySpan<char> label, ref float radians)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (float* radiansPointer = &radians)
        {
            return ImGui_SliderAngle(labelPointer, radiansPointer);
        }
    }

    public static bool ColorEdit(ReadOnlySpan<char> label, ref Vector3 color)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (Vector3* colorPointer = &color)
        {
            return ImGui_ColorEdit3(labelPointer, (float*)colorPointer, ImGuiColorEditFlags.ImGuiColorEditFlags_None);
        }
    }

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
                ImGui_SetCursorScreenPos(position);
                ImGui_PushStyleColorImVec4(ImGuiCol.ImGuiCol_FrameBg, Vector4.Zero);
            }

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

    public static void NextColumn()
    {
        _ = ImGui_TableNextColumn();
    }

    public static void EndTable()
    {
        ImGui_EndTable();
    }

    public static void PushId(ReadOnlySpan<char> id)
    {
        fixed (byte* idPointer = ToUtf8(id, stackalloc byte[StackSize]))
        {
            ImGui_PushID(idPointer);
        }
    }

    public static void PopId()
    {
        ImGui_PopID();
    }

    public static void Image(ImTextureRef texture, Vector2 size)
    {
        ImGui_Image(texture, size);
    }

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

    public static void TextDisabled(ReadOnlySpan<char> text)
    {
        fixed (byte* textPointer = ToUtf8(text, stackalloc byte[StackSize]))
        {
            ImGui_TextDisabledUnformatted(textPointer);
        }
    }

    public static void TextDisabled(ref DefaultInterpolatedStringHandler text)
    {
        TextDisabled(text.Text);
        text.Clear();
    }

    public static void Tooltip(ReadOnlySpan<char> text)
    {
        fixed (byte* textPointer = ToUtf8(text, stackalloc byte[StackSize]))
        {
            ImGui_SetItemTooltipUnformatted(textPointer);
        }
    }

    public static bool TreeNode(ReadOnlySpan<char> label, GuiTreeNodeFlags flags = GuiTreeNodeFlags.None)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_TreeNodeEx(labelPointer, (ImGuiTreeNodeFlags)flags);
        }
    }

    public static void TreePop()
    {
        ImGui_TreePop();
    }

    public static void SetNextItemOpen(bool isOpen)
    {
        ImGui_SetNextItemOpen(isOpen, ImGuiCond.ImGuiCond_Always);
    }

    public static bool IsItemClicked()
    {
        return ImGui_IsItemClicked();
    }

    public static bool IsItemToggledOpen()
    {
        return ImGui_IsItemToggledOpen();
    }

    public static bool CollapsingHeader(ReadOnlySpan<char> label, bool isOpenAtFirst = true)
    {
        var flags = isOpenAtFirst ? ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_DefaultOpen : ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_None;
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_CollapsingHeader(labelPointer, flags);
        }
    }

    public static bool Selectable(ReadOnlySpan<char> label, bool isSelected)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        {
            return ImGui_SelectableEx(labelPointer, isSelected, ImGuiSelectableFlags.ImGuiSelectableFlags_None, Vector2.Zero);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref float value,
        float speed = 0.01f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (float* valuePointer = &value)
        {
            return ImGui_DragFloatEx(labelPointer, valuePointer, speed, 0, 0, DecimalFormat, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref Vector2 value,
        float speed = 0.01f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (Vector2* valuePointer = &value)
        {
            return ImGui_DragFloat2Ex(labelPointer, (float*)valuePointer, speed, 0, 0, DecimalFormat, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref Vector3 value,
        float speed = 0.01f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (Vector3* valuePointer = &value)
        {
            return ImGui_DragFloat3Ex(labelPointer, (float*)valuePointer, speed, 0, 0, DecimalFormat, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref Vector4 value,
        float speed = 0.01f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (Vector4* valuePointer = &value)
        {
            return ImGui_DragFloat4Ex(labelPointer, (float*)valuePointer, speed, 0, 0, DecimalFormat, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref double value,
        float speed = 0.01f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (double* valuePointer = &value)
        {
            return ImGui_DragScalarEx(labelPointer, ImGuiDataType.ImGuiDataType_Double, valuePointer, speed, null, null, DecimalFormat, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref int value,
        float speed = 0.2f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (int* valuePointer = &value)
        {
            return ImGui_DragIntEx(labelPointer, valuePointer, speed, 0, 0, null, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool Drag(
        ReadOnlySpan<char> label,
        ref long value,
        float speed = 0.2f)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (long* valuePointer = &value)
        {
            return ImGui_DragScalarEx(labelPointer, ImGuiDataType.ImGuiDataType_S64, valuePointer, speed, null, null, null, ImGuiSliderFlags.ImGuiSliderFlags_None);
        }
    }

    public static bool InputText(ReadOnlySpan<char> label, Span<byte> utf8)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (byte* textPointer = utf8)
        {
            return ImGui_InputText(labelPointer, textPointer, (ulong)utf8.Length, ImGuiInputTextFlags.ImGuiInputTextFlags_None);
        }
    }

    public static bool InputText(
        ReadOnlySpan<char> label,
        ReadOnlySpan<char> hint,
        Span<byte> utf8)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (byte* hintPointer = ToUtf8(hint, stackalloc byte[StackSize]))
        fixed (byte* textPointer = utf8)
        {
            return ImGui_InputTextWithHint(labelPointer, hintPointer, textPointer, (ulong)utf8.Length, ImGuiInputTextFlags.ImGuiInputTextFlags_None);
        }
    }

    public static bool ColorEdit(ReadOnlySpan<char> label, ref Vector4 color)
    {
        fixed (byte* labelPointer = ToUtf8(label, stackalloc byte[StackSize]))
        fixed (Vector4* colorPointer = &color)
        {
            return ImGui_ColorEdit4(labelPointer, (float*)colorPointer, ImGuiColorEditFlags.ImGuiColorEditFlags_Float);
        }
    }

    public static bool BeginChild(
        ReadOnlySpan<char> id,
        Vector2 size,
        bool isResizable = false)
    {
        var flags = isResizable ? ImGuiChildFlags.ImGuiChildFlags_Borders | ImGuiChildFlags.ImGuiChildFlags_ResizeY : ImGuiChildFlags.ImGuiChildFlags_None;
        fixed (byte* idPointer = ToUtf8(id, stackalloc byte[StackSize]))
        {
            return ImGui_BeginChild(idPointer, size, flags, ImGuiWindowFlags.ImGuiWindowFlags_None);
        }
    }

    public static void EndChild()
    {
        ImGui_EndChild();
    }

    public static void Indent(float width)
    {
        ImGui_IndentEx(width);
    }

    public static void Unindent(float width)
    {
        ImGui_UnindentEx(width);
    }

    public static void SetNextItemWidth(float width)
    {
        ImGui_SetNextItemWidth(width);
    }

    public static void PushId(int id)
    {
        ImGui_PushIDInt(id);
    }

    public static uint GetId(ReadOnlySpan<char> id)
    {
        fixed (byte* idPointer = ToUtf8(id, stackalloc byte[StackSize]))
        {
            return ImGui_GetID(idPointer);
        }
    }

    private static CString DecimalFormat => "%.3f"u8;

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
        if (Encoding.UTF8.GetMaxByteCount(text.Length) >= buffer.Length)
        {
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
