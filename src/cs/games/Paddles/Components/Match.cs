// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

[Singleton]
internal record struct Match(
    int LeftScore,
    int RightScore,
    int ServeNumber,
    int ServeDirection,
    TimeSpan ServeCountdown)
{
    public const int WinningScore = 7;
    public static readonly TimeSpan ServeDelay = TimeSpan.FromSeconds(1);

    public static Match First => new(0, 0, 0, 1, ServeDelay);

    public readonly bool IsOver => LeftScore >= WinningScore || RightScore >= WinningScore;

    public void StartServe(int direction)
    {
        ServeDirection = direction;
        ServeCountdown = ServeDelay;
    }

    public void StartNewGame()
    {
        LeftScore = 0;
        RightScore = 0;
        StartServe(ServeNumber % 2 == 0 ? 1 : -1);
    }
}
