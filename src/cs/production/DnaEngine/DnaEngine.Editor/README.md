# bottlenoselabs.DnaEngine.Editor

An editor for games made with [DNA Engine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine), shown over the game while it runs. Games that use `bottlenoselabs.Sdk.GameApp` already have it.

- **Assets:** which are cooking, the errors of those that can't be cooked, and a button to cook one again. In Debug, it runs `assetyard watch` for the game's project, so assets are cooked again when they're saved.
- **Models:** any of the game's cooked models, to turn with the mouse and zoom with its wheel, with its animations and shape keys.

```csharp
using bottlenoselabs.DnaEngine.Editor;

_ = GameEditor.Create(device, window).TryGetValue(out var editor);  // Once, after the device claims the window

editor?.HandleEvent(e);                                             // In OnEvent

editor?.BeginFrame(deltaTime);                                      // Each frame. Your own tools can come after it
editor?.Draw(commandBuffer, swapchainTexture);                      // After the game's render pass; null if there's no swapchain texture
```

See [Game tools](https://github.com/bottlenoselabs/sdk/blob/main/docs/game-tools.md#the-editor). It's for development: a game published with NativeAOT only has what it uses.

MIT license, in `LICENSE`.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
