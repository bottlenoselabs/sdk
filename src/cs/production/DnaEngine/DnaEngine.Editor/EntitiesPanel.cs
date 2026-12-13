// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using bottlenoselabs.ImGui;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class EntitiesPanel
{
    private const int FilterSize = 64;
    private const int ComponentNamesSize = 160;
    private const float ListHeight = 140;

    private readonly World _world;
    private readonly bool _isCollapsedAtFirst;
    private readonly GuiComponentInspector _inspector;
    private readonly EntityList _list = new();
    private readonly List<ComponentType> _types = [];
    private readonly byte[] _filterUtf8 = new byte[FilterSize];
    private readonly char[] _filter = new char[FilterSize];
    private int _filterLength;
    private Entity _selectedEntity;

    public EntitiesPanel(World world, bool isCollapsedAtFirst)
    {
        _world = world;
        _isCollapsedAtFirst = isCollapsedAtFirst;
        _inspector = new GuiComponentInspector(world);
    }

    public Entity SelectedEntity
    {
        get => _selectedEntity;
        set
        {
            if (value != _selectedEntity)
            {
                _inspector.ForgetAngles();
            }

            _selectedEntity = value;
        }
    }

    public void Show()
    {
        Gui.SetNextWindowPosition(new Vector2(512, 210));
        Gui.SetNextWindowSize(new Vector2(420, 360));
        Gui.SetNextWindowCollapsed(_isCollapsedAtFirst);
        Span<char> title = stackalloc char[EntityList.TitleSize];
        var titleLength = EntityList.FormatTitle(_world.EntityCount, title);
        if (Gui.Begin(title[..titleLength]))
        {
            ShowFilter();
            ShowList();
            ShowDetails();
        }

        Gui.End();
    }

    private void ShowFilter()
    {
        Gui.SetNextItemWidth(-1);
        if (Gui.InputText("##Filter", "Filter by name or component", _filterUtf8))
        {
            var length = Array.IndexOf(_filterUtf8, (byte)0);
            _filterLength = Encoding.UTF8.GetChars(_filterUtf8.AsSpan(0, length < 0 ? _filterUtf8.Length : length), _filter);
        }
    }

    private void ShowList()
    {
        _list.Update(_world, _filter.AsSpan(0, _filterLength));
        if (Gui.BeginChild("List", new Vector2(0, ListHeight), isResizable: true))
        {
            var rows = _list.Rows;
            if (rows.IsEmpty)
            {
                Gui.TextDisabled(_filterLength > 0 ? "No entity matches." : "The world has no entities.");
            }

            var clipper = new GuiListClipper(rows.Length);
            while (clipper.Step())
            {
                for (var i = clipper.Start; i < clipper.End; i++)
                {
                    ShowRow(rows[i]);
                }
            }
        }

        Gui.EndChild();
    }

    private void ShowRow(EntityRow row)
    {
        Span<char> label = stackalloc char[EntityList.LabelSize + 8];
        Span<char> componentNames = stackalloc char[ComponentNamesSize];
        var labelLength = EntityList.FormatLabel(_world, row.Entity, label);
        "###Row".CopyTo(label[labelLength..]);
        var componentNamesLength = _list.FormatComponents(_world, row.Entity, componentNames);
        var flags = GuiTreeNodeFlags.OpenOnArrow | GuiTreeNodeFlags.OpenOnDoubleClick | GuiTreeNodeFlags.NoTreePushOnOpen;
        flags |= row.HasChildren ? GuiTreeNodeFlags.None : GuiTreeNodeFlags.Leaf;
        flags |= row.Entity == _selectedEntity ? GuiTreeNodeFlags.Selected : GuiTreeNodeFlags.None;
        var indent = row.Depth * Gui.TreeIndent;

        Gui.PushId(row.Entity.Index);
        if (indent > 0)
        {
            Gui.Indent(indent);
        }

        if (row.HasChildren)
        {
            Gui.SetNextItemOpen(_list.IsOpen(row.Entity));
        }

        var isOpen = Gui.TreeNode(label[..(labelLength + 6)], flags);
        if (Gui.IsItemToggledOpen())
        {
            _list.SetOpen(row.Entity, isOpen);
        }
        else if (Gui.IsItemClicked())
        {
            SelectedEntity = row.Entity;
        }

        Gui.SameLine();
        Gui.TextDisabled(componentNames[..componentNamesLength]);
        if (indent > 0)
        {
            Gui.Unindent(indent);
        }

        Gui.PopId();
    }

    private void ShowDetails()
    {
        _inspector.ClickedEntity = default;
        if (Gui.BeginChild("Details", Vector2.Zero))
        {
            if (_world.IsAlive(_selectedEntity))
            {
                ShowEntity(_selectedEntity);
            }
            else
            {
                Gui.TextDisabled("Choose an entity to see its components.");
            }

            ShowSingletons();
        }

        Gui.EndChild();
        if (_inspector.ClickedEntity.IsValid)
        {
            SelectedEntity = _inspector.ClickedEntity;
        }
    }

    private void ShowEntity(Entity entity)
    {
        Gui.PushId(entity.Index);
        ShowName(entity);
        Gui.SameLine();
        if (Gui.Button("Destroy"))
        {
            _world.Destroy(entity);
            SelectedEntity = default;
            Gui.PopId();
            return;
        }

        var parent = _world.GetParent(entity);
        if (parent.IsValid)
        {
            _inspector.ShowLink("Parent", parent);
        }

        EntityList.GetComponentTypes(_world, entity, _types);
        foreach (var type in _types)
        {
            if (!type.IsParent && type.Type != typeof(StringName))
            {
                ShowComponent(type, ref _world.GetComponentData(entity, type));
            }
        }

        ShowRelationships(entity);
        Gui.PopId();
    }

    private void ShowName(Entity entity)
    {
        Span<byte> text = stackalloc byte[StringName.MaximumLength + 1];
        text.Clear();
        var hasName = _world.TryGet<StringName>(entity, out var name);
        name.AsUtf8().CopyTo(text);
        Gui.SetNextItemWidth(-80);
        if (Gui.InputText("##Name", "Name", text))
        {
            var length = text.IndexOf((byte)0);
            if (length > 0)
            {
                _world.Set(entity, new StringName(text[..length]));
            }
            else if (hasName)
            {
                _world.Remove<StringName>(entity);
            }
        }
    }

    private void ShowComponent(ComponentType type, ref byte component)
    {
        Gui.PushId(type.Id);
        if (Gui.CollapsingHeader(type.Name))
        {
            if (type.IsWrittenByWorld)
            {
                Gui.Tooltip("The world works this out each frame, so it can't be changed here.");
            }

            Inspect(type, ref component);
        }

        Gui.PopId();
    }

    private void ShowRelationships(Entity entity)
    {
        Span<char> label = stackalloc char[EntityList.LabelSize * 2];
        for (var i = 0; i < _world.RelationshipTypeCount; i++)
        {
            var type = _world.GetRelationshipType(i);
            var targets = _world.GetRelationshipTargets(entity, type);
            for (var j = 0; j < targets.Length; j++)
            {
                var target = targets[j];
                var typeName = type.Name.AsSpan(0, Math.Min(type.Name.Length, EntityList.LabelSize - 2));
                typeName.CopyTo(label);
                ": ".CopyTo(label[typeName.Length..]);
                var labelLength = typeName.Length + 2;
                labelLength += EntityList.FormatLabel(_world, target, label[labelLength..]);
                Gui.PushId(type.Id);
                Gui.PushId(j);
                if (Gui.CollapsingHeader(label[..labelLength]))
                {
                    _inspector.ShowLink("Target", target);
                    Inspect(type, ref _world.GetRelationshipData(entity, target, type));
                }

                Gui.PopId();
                Gui.PopId();
            }
        }
    }

    private void ShowSingletons()
    {
        _world.GetSingletonTypes(_types);
        if (_types.Count == 0 || !Gui.CollapsingHeader("Singletons", isOpenAtFirst: false))
        {
            return;
        }

        foreach (var type in _types)
        {
            Gui.PushId(type.Id);
            if (Gui.TreeNode(type.Name, GuiTreeNodeFlags.DefaultOpen))
            {
                Inspect(type, ref _world.GetSingletonData(type));
                Gui.TreePop();
            }

            Gui.PopId();
        }
    }

    private void Inspect(ComponentType type, ref byte component)
    {
        var inspection = ComponentInspections.Find(type.Type);
        if (inspection == null || Unsafe.IsNullRef(ref component))
        {
            Gui.TextDisabled("No fields to show.");
            return;
        }

        _inspector.IsReadOnly = type.IsWrittenByWorld;
        inspection.Inspect(ref component, _inspector);
        _inspector.IsReadOnly = false;
    }
}
