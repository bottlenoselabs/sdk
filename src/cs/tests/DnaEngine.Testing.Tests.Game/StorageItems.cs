// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     What the storage buffers of Storage.shader.cs have in them.
/// </summary>
internal static class StorageItems
{
    /// <summary>
    ///     Gets the ones that the game uses. Each value is different.
    /// </summary>
    public static StorageItem[] CreateItems()
    {
        return Enumerable.Range(0, 4).Select(CreateItem).ToArray();
    }

    /// <summary>
    ///     Gets the colors that the game uses, which are 12 bytes each.
    /// </summary>
    public static Vector3[] CreateColors()
    {
        return Enumerable.Range(0, 8).Select(i => new Vector3(0.1f + (i * 0.1f), 0.9f - (i * 0.1f), 0.05f + (i * 0.07f))).ToArray();
    }

    private static StorageItem CreateItem(int index)
    {
        var step = index * 0.11f;
        var details = new StorageItemDetails(new Vector2(0.15f, 0.25f) + new Vector2(step), (uint)(7 - index), -index - 1, new Vector3(0.6f, 0.4f, 0.2f) + new Vector3(step));
        var transform = new Matrix4x4(
            0.31f, 0.22f, 0.13f, 0.04f,
            0.05f, 0.36f, 0.27f, 0.18f,
            0.29f, 0.11f, 0.32f, 0.23f,
            0.24f, 0.15f, 0.06f, 0.37f);
        return new StorageItem(0.5f + step, new Vector3(0.1f, 0.3f, 0.5f) + new Vector3(step), details, transform * (1 + step), new Vector4(0.5f, 0.2f, 0.4f, 0.3f));
    }
}
