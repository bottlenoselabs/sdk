// The lava's colors, from 0 (the background) to 1 (the hottest). Change them while the game runs, with `assetyard watch` running,
// to see hot reload: Lava.frag.hlsl includes this file, so it's cooked again too
float3 Palette(float heat)
{
    const float3 background = float3(0.08f, 0.02f, 0.06f);
    const float3 red = float3(0.80f, 0.12f, 0.05f);
    const float3 yellow = float3(1.00f, 0.82f, 0.30f);
    return heat < 0.5f ? lerp(background, red, heat * 2.0f) : lerp(red, yellow, (heat - 0.5f) * 2.0f);
}
