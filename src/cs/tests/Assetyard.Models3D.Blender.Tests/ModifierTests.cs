// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender.Tests;

public sealed class ModifierTests
{
    [Fact]
    public void OnlySettingsThatAreSetAreWritten()
    {
        Assert.Equal("""{"type":"BEVEL","settings":{}}""", Write(new BevelModifier()));
        Assert.Equal(
            """{"type":"BEVEL","settings":{"width":0.02,"segments":2,"face_strength_mode":"FSTR_NEW"}}""",
            Write(new BevelModifier { Segments = 2, Width = 0.02f, FaceStrengthMode = BevelFaceStrengthMode.New }));
    }

    [Fact]
    public void ObjectsAreWrittenByName()
    {
        var model = new Model();
        var modifier = new BooleanModifier { Object = model.AddMesh("Cutter", new Mesh()), Operation = BooleanOperation.Difference };
        Assert.Equal(
            """{"type":"BOOLEAN","settings":{"object":{"object":"Cutter"},"operation":"DIFFERENCE"}}""",
            Write(modifier, model));
        Assert.Throws<InvalidOperationException>(() => Write(modifier, new Model()));
    }

    [Fact]
    public void AxesFlagsAndVectorsAreWrittenAsArrays()
    {
        Assert.Equal(
            """{"type":"MIRROR","settings":{"use_axis":[true,false,true]}}""",
            Write(new MirrorModifier { UseAxis = Axes.X | Axes.Z }));
        Assert.Equal(
            """{"type":"DECIMATE","settings":{"delimit":["SEAM","UV"]}}""",
            Write(new DecimateModifier { Delimit = DecimateDelimit.Uv | DecimateDelimit.Seam }));
        Assert.Equal(
            """{"type":"ARRAY","settings":{"relative_offset_displace":[0,1.5,0]}}""",
            Write(new ArrayModifier { RelativeOffsetDisplace = new Vector3(0, 1.5f, 0) }));
    }

    private static string Write(Modifier modifier, Model? model = null)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            modifier.Write(json, model ?? new Model());
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
