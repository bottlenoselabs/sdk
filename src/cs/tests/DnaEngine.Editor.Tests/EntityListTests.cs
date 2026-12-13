// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Editor.Tests;

public sealed class EntityListTests : IDisposable
{
    private readonly Jobs _jobs = new(NullLogger.Instance, workerThreadCount: 1, backgroundThreadCount: 1);
    private readonly World _world;

    public EntityListTests()
    {
        _world = new World(_jobs, NullLogger.Instance);
    }

    [Fact]
    public void ChildrenAreListedUnderTheirParentOnceItsOpen()
    {
        var room = _world.Create(new StringName("Room"u8));
        var lamp = _world.Create(new Transform3D());
        var crate = _world.Create(new Transform3D());
        var bulb = _world.Create();
        _world.SetParent(lamp, room);
        _world.SetParent(bulb, lamp);
        var list = new EntityList();

        list.Update(_world, default);
        var closed = list.Rows.ToArray();
        list.SetOpen(room, isOpen: true);
        list.Update(_world, default);
        var open = list.Rows.ToArray();

        Assert.Equal([new EntityRow(room, 0, true), new EntityRow(crate, 0, false)], closed);
        Assert.Equal([new EntityRow(room, 0, true), new EntityRow(lamp, 1, true), new EntityRow(crate, 0, false)], open);
    }

    [Fact]
    public void TheFilterFindsEntitiesByNameOrComponentAtAnyDepth()
    {
        var room = _world.Create(new StringName("Room"u8));
        var lamp = _world.Create(new StringName("Lamp"u8), new Transform3D());
        _ = _world.Create(new StringName("Crate"u8));
        _world.SetParent(lamp, room);
        var list = new EntityList();

        list.Update(_world, "transform");
        var byComponent = list.Rows.ToArray();
        list.Update(_world, "ROO");
        var byName = list.Rows.ToArray();

        Assert.Equal([new EntityRow(lamp, 0, false)], byComponent);
        Assert.Equal([new EntityRow(room, 0, false)], byName);
    }

    [Fact]
    public void AnEntityIsLabelledByItsNameOrItsNumber()
    {
        var named = _world.Create(new StringName("Player"u8));
        var unnamed = _world.Create(new Transform3D());
        _world.SetParent(unnamed, named);
        var list = new EntityList();
        Span<char> text = stackalloc char[EntityList.LabelSize];

        var namedLabel = text[..EntityList.FormatLabel(_world, named, text)].ToString();
        var unnamedLabel = text[..EntityList.FormatLabel(_world, unnamed, text)].ToString();
        var components = text[..list.FormatComponents(_world, unnamed, text)].ToString();

        Assert.Equal("Player", namedLabel);
        Assert.Equal($"#{unnamed.Index}", unnamedLabel);
        Assert.Equal(["Transform3D", "WorldTransform3D"], components.Split(' ').Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheTitleHasHowManyEntitiesThereAreAndNamesTheSameWindow()
    {
        Span<char> text = stackalloc char[EntityList.TitleSize];

        var none = text[..EntityList.FormatTitle(0, text)].ToString();
        var many = text[..EntityList.FormatTitle(995_331, text)].ToString();
        var most = text[..EntityList.FormatTitle(int.MaxValue, text)].ToString();

        Assert.Equal("Entities (0)###Entities", none);
        Assert.Equal("Entities (995,331)###Entities", many);
        Assert.Equal("Entities (2,147,483,647)###Entities", most);
    }

    [Fact]
    public void ComponentNamesThatDontFitAreLeftOut()
    {
        var entity = _world.Create(new Transform3D());
        var list = new EntityList();
        Span<char> text = stackalloc char[EntityList.LabelSize];
        Span<char> shortText = stackalloc char[20];

        var all = text[..list.FormatComponents(_world, entity, text)].ToString();
        var some = shortText[..list.FormatComponents(_world, entity, shortText)].ToString();

        Assert.Contains(some, all.Split(' '));
    }

    public void Dispose()
    {
        _world.Dispose();
        _jobs.Dispose();
    }
}
