// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[Without<GpuModelPose>]
internal partial struct AddModelsSystem : ISystem
{
    public ModelRenderer Renderer;

    public void Execute(in WorldTransform3D transform, in GpuModel model)
    {
        Renderer.AddItem(model, default, transform.Matrix);
    }
}
