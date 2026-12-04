RWStructuredBuffer<float4> Particles : register(u0, space1);

[numthreads(64, 1, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    Particles[id.x] += float4(0.0f, -0.01f, 0.0f, 0.0f);
}
