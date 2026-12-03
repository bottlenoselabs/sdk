// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Library;

namespace Tests;

public sealed class GreeterTests
{
    [Fact]
    public async Task GreetsByName()
    {
        // Also that tests can await without ConfigureAwait
        await Task.Yield();
        Assert.Equal("Hello, Ada!", Greeter.Greet("Ada"));
    }
}
