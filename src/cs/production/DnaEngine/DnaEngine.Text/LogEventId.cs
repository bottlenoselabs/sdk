// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Text;

// Logged with the application's logger: apart from the IDs of DnaEngine, DnaEngine.Models3D.Gltf (1000) and DnaEngine.ImGui (2000)
internal static class LogEventId
{
    public const int FontLoadFailed = 3000;
    public const int FontReloaded = 3001;
    public const int FontReloadFailed = 3002;
    public const int GlyphNotCooked = 3003;
}
