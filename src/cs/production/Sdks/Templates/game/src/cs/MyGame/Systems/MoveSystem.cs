using bottlenoselabs.DnaEngine;

namespace MyGame;

internal partial struct MoveSystem : ISystem
{
    public void Execute(
        ref Position position,
        in Velocity velocity,
        in FrameTime time)
    {
        position.Value += velocity.Value * time.DeltaSeconds;
    }
}
