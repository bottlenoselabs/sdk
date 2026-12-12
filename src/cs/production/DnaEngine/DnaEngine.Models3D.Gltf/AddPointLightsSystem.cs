// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal partial struct AddPointLightsSystem : ISystem
{
    public ModelLightList Lights;

    public void Execute(in WorldTransform3D transform, in PointLight light)
    {
        Lights.Add(light, transform.Matrix);
    }
}
