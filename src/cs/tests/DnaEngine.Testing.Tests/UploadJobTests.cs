// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class UploadJobTests
{
    [Fact]
    public void ABufferUploadsAsAJobOverFramesAndKeepsItsData()
    {
        using var game = Games.StartTestGame("gpu");
        game.Step(3);

        game.SendCommand("upload-buffer-as-job");
        var result = "uploading";
        game.WaitUntil(() => (result = game.SendCommand("uploaded-buffer")) != "uploading", TimeSpan.FromSeconds(20));

        Assert.Matches("^uploaded in [0-9]+ frames$", result);
        var frameCount = int.Parse(result.Split(' ')[2], CultureInfo.InvariantCulture);
        Assert.True(frameCount >= 4, $"It took {frameCount} frames, and a frame only uploads 64 KiB of the 193 KiB.");
    }
}
