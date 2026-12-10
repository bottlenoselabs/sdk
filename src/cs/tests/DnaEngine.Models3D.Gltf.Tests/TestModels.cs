// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

internal static class TestModels
{
    public static GltfModel Read(string name)
    {
        return Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", name)));
    }

    public static GltfModel Read(byte[] file)
    {
        Assert.True(GltfReader.TryRead(file, out var model, out var error), error);
        return model;
    }

    public static string ReadError(byte[] file)
    {
        Assert.False(GltfReader.TryRead(file, out _, out var error));
        return error;
    }
}
