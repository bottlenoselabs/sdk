// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

internal static class Entities
{
    public static string Check(World world)
    {
        world.SetSingleton(new Gravity(2));
        var parent = world.Create(new Speed(1));
        var child = world.Create(new Speed(10));
        world.SetParent(child, parent);
        world.Set(child, new Burning(3));
        world.Add<Likes>(child, parent);

        world.Run(new FallSystem());

        var speeds = $"{world.Get<Speed>(parent).Value} {world.Get<Speed>(child).Value}";
        var isBurning = world.Has<Burning>(child);
        var isLiking = world.Has<Likes>(child, parent);
        world.Destroy(parent);
        return $"speeds {speeds}, burning: {isBurning}, likes: {isLiking}, child after the parent: {world.IsAlive(child)}";
    }
}

[Singleton]
internal readonly record struct Gravity(int Acceleration);

internal record struct Speed(int Value);

[DontFragment]
internal readonly record struct Burning(int Seconds);

[Relationship]
internal struct Likes;

internal partial struct FallSystem : ISystem
{
    public void Execute(ref Speed speed, in Gravity gravity)
    {
        speed.Value += gravity.Acceleration;
    }
}
