// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class UploadJobTests
{
    [Fact]
    public void AnUploadJobThatIsNotScheduledInTheFrameThatItWasMadeInIsChecked()
    {
        using var logger = new ListLoggerFactory();
        using var uploads = new GpuUploads(null!, logger, 1024);

        _ = uploads.CreateBuilder();
        uploads.UploadFrame();

        Assert.Contains(logger.Messages, message => message.Contains("wasn't scheduled in the frame that it was made in", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUploadJobThatIsScheduledInTheFrameThatItWasMadeInIsNotChecked()
    {
        using var logger = new ListLoggerFactory();
        using var uploads = new GpuUploads(null!, logger, 1024);

        var uploadJob = uploads.CreateBuilder().Schedule();
        uploads.UploadFrame();

        Assert.True(uploadJob.IsDone);
        Assert.False(uploadJob.Result.IsError);
        Assert.Empty(logger.Messages);
    }
}
