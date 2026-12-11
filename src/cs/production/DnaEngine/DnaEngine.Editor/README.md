# bottlenoselabs.DnaEngine.Editor

An editor for games made with [DNA Engine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine), shown over the game while it runs. Games that use `bottlenoselabs.Sdk.GameApp` already have it.

- **Assets:** which are cooking, the errors of those that can't be cooked, and a button to cook one again. In Debug, once it's open, it runs `assetyard watch` for the game's project, so assets are cooked again when they're saved.
- **Models:** any of the game's cooked models, to turn with the mouse and zoom with its wheel, with its animations and shape keys. Only for games that draw with the GPU API.
- **Entities:** the entities in the game's world, and the components of the one you choose, to change while the game runs: numbers, vectors, colors, transforms as a position, a rotation and a scale, and links to other entities.

```csharp
using bottlenoselabs.DnaEngine.Editor;

_ = GameEditor.Create(device, window).TryGetValue(out var editor);  // Once, after the device claims the window
_ = GameEditor.Create(window).TryGetValue(out var editor);          // Or this, for a window with a Renderer2D

return editor?.HandleEvent(e) == true;                              // In OnPreviewEvent: true for what the editor used

editor?.BeginFrame(deltaTime);                                      // Each frame. Your own tools can come after it
editor?.Draw(commandBuffer, swapchainTexture);                      // After the game's render pass; null if there's no swapchain texture
editor?.Draw(renderer);                                             // Or this, before renderer.Present()
```

F1 shows and hides it. See [Game tools](https://github.com/bottlenoselabs/sdk/blob/main/docs/game-tools.md#the-editor). It's for development: a game published with NativeAOT only has what it uses.

MIT license, in `LICENSE`.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
