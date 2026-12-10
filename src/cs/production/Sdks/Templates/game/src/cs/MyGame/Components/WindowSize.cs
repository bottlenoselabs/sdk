using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace MyGame;

[Singleton]
internal readonly record struct WindowSize(Vector2 Value);
