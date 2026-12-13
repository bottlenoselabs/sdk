// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class ComponentInspectionTests
{
    [Fact]
    public void AGeneratedInspectionShowsAndChangesAComponent()
    {
        using var test = new WorldTests.WorldTest();
        var world = test.World;
        var entity = world.Create(new WorldTests.Health(10), new WorldTests.Position(1, 2));
        var inspector = new RecordingInspector { NewInt = 25 };

        var inspection = ComponentInspections.Find(typeof(WorldTests.Health));
        Assert.NotNull(inspection);
        inspection.Inspect(ref world.GetComponentData(entity, ComponentType.Of<WorldTests.Health>()), inspector);

        Assert.Equal(["Points"], inspector.Names);
        Assert.Equal(25, world.Get<WorldTests.Health>(entity).Points);
        Assert.Equal(new Vector2(1, 2), world.Get<WorldTests.Position>(entity).Value);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AnInspectionLeavesAComponentAsItIsWhenNothingChanges()
    {
        using var test = new WorldTests.WorldTest();
        var world = test.World;
        var entity = world.Create(new WorldTests.Position(1, 2));
        var inspector = new RecordingInspector();

        ComponentInspections.Find(typeof(WorldTests.Position))!.Inspect(ref world.GetComponentData(entity, ComponentType.Of<WorldTests.Position>()), inspector);

        Assert.Equal(["Value"], inspector.Names);
        Assert.Equal(new Vector2(1, 2), world.Get<WorldTests.Position>(entity).Value);
    }

    [Fact]
    public void TheWorldListsAnEntitysComponentsInTablesAndOutside()
    {
        using var test = new WorldTests.WorldTest();
        var world = test.World;
        var entity = world.Create(new WorldTests.Position(1, 2), new WorldTests.Health(3));
        world.Set(entity, new WorldTests.Burning(4));
        world.Set(entity, new StringName("Torch"u8));
        var types = new List<ComponentType>();

        world.GetComponentTypes(entity, types);

        Assert.Equal(["Burning", "Health", "Position", "StringName"], types.Select(x => x.Name).Order(StringComparer.Ordinal));
        Assert.Equal(4, Unsafe.As<byte, float>(ref world.GetComponentData(entity, ComponentType.Of<WorldTests.Burning>())));
        Assert.Equal("Torch", Utf8Strings.ToString(Unsafe.As<byte, StringName>(ref world.GetComponentData(entity, ComponentType.Of<StringName>()))));
        Assert.True(Unsafe.IsNullRef(ref world.GetComponentData(entity, ComponentType.Of<WorldTests.Velocity>())));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void TheWorldListsItsEntitiesSingletonsAndRelationships()
    {
        using var test = new WorldTests.WorldTest();
        var world = test.World;
        var first = world.Create();
        var second = world.Create();
        var third = world.Create();
        world.Destroy(second);
        world.SetSingleton(new WorldTests.Gravity(9.8f));
        world.Set(first, third, new WorldTests.Likes(7));
        var singletons = new List<ComponentType>();

        world.GetSingletonTypes(singletons);
        var likes = ComponentType.Of<WorldTests.Likes>();

        Assert.Equal([first, default, third], Enumerable.Range(0, world.EntitySlotCount).Select(world.FindEntityInSlot));
        Assert.Equal("Gravity", Assert.Single(singletons).Name);
        Assert.Equal(9.8f, Unsafe.As<byte, float>(ref world.GetSingletonData(singletons[0])));
        Assert.Contains(likes, Enumerable.Range(0, world.RelationshipTypeCount).Select(world.GetRelationshipType));
        Assert.Equal([third], world.GetRelationshipTargets(first, likes).ToArray());
        Assert.Equal(7, Unsafe.As<byte, int>(ref world.GetRelationshipData(first, third, likes)));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void TheWorldsTransformsAreMarkedAsWrittenByIt()
    {
        Assert.True(ComponentType.Of<WorldTransform3D>().IsWrittenByWorld);
        Assert.True(ComponentType.Of<WorldTransform2D>().IsWrittenByWorld);
        Assert.False(ComponentType.Of<Transform3D>().IsWrittenByWorld);
    }

    [Fact]
    public void ANameKeepsItsTextAsUtf8()
    {
        var name = new StringName("Player"u8);

        Assert.Equal("Player", Utf8Strings.ToString(name));
        Assert.Equal(6, name.Length);
        Assert.True(name.AsUtf8().SequenceEqual("Player"u8));
        Assert.Equal(new StringName("Player"u8), name);
        Assert.NotEqual(new StringName("Players"u8), name);
        Assert.True(new StringName(""u8).IsEmpty);
        Assert.True(default(StringName).IsEmpty);
    }

    [Fact]
    public void ANameThatIsTooLongKeepsWholeCharacters()
    {
        var text = System.Text.Encoding.UTF8.GetBytes(new string('é', 20));

        var name = new StringName(text);

        Assert.Equal(new string('é', 15), Utf8Strings.ToString(name));
        Assert.Equal(30, name.Length);
    }

    [Fact]
    public void ANameIsFormattedWithoutMakingAString()
    {
        var name = new StringName("Crate"u8);
        Span<char> chars = stackalloc char[8];
        Span<byte> bytes = stackalloc byte[8];

        Assert.True(name.TryFormat(chars, out var charCount, default, null));
        Assert.True(name.TryFormat(bytes, out var byteCount, default, null));
        Assert.False(name.TryFormat(stackalloc byte[2], out _, default, null));

        Assert.Equal("Crate", chars[..charCount].ToString());
        Assert.True(bytes[..byteCount].SequenceEqual("Crate"u8));
    }

    [Fact]
    public void NamingAnEntityDoesntMoveIt()
    {
        using var test = new WorldTests.WorldTest();
        var world = test.World;
        var entity = world.Create(new WorldTests.Position(1, 2));
        var tableCount = world.TableCount;

        world.Set(entity, new StringName("Crate"u8));

        Assert.Equal(tableCount, world.TableCount);
        Assert.Equal("Crate", Utf8Strings.ToString(world.Get<StringName>(entity)));
        Assert.Empty(test.Problems);
    }

    private sealed class RecordingInspector : IComponentInspector
    {
        public List<string> Names { get; } = [];

        public int? NewInt { get; init; }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref bool value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref int value,
            bool isReadOnly)
        {
            Names.Add(name.ToString());
            if (NewInt is not { } newValue || isReadOnly)
            {
                return false;
            }

            value = newValue;
            return true;
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref long value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref float value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref double value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Vector2 value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Vector3 value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Vector4 value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Quaternion value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Matrix3x2 value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Matrix4x4 value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref TimeSpan value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Entity value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref StringName value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Rgba32F value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool Edit(
            ReadOnlySpan<char> name,
            ref Rgba8U value,
            bool isReadOnly)
        {
            return Record(name);
        }

        public bool EditEnum(
            ReadOnlySpan<char> name,
            ref long value,
            ReadOnlySpan<string> names,
            ReadOnlySpan<long> values,
            bool isReadOnly)
        {
            return Record(name);
        }

        public void ShowUnknown(ReadOnlySpan<char> name, ReadOnlySpan<char> typeName)
        {
            _ = Record(name);
        }

        private bool Record(ReadOnlySpan<char> name)
        {
            Names.Add(name.ToString());
            return false;
        }
    }
}
