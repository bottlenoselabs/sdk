// A triangle that covers the whole window, from the vertex index alone, with texture coordinates from (0, 0) at the top left to
// (1, 1) at the bottom right
struct Output
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : SV_Position;
};

Output main(uint id : SV_VertexID)
{
    float2 texCoord = float2((id << 1) & 2, id & 2);
    Output output;
    output.TexCoord = texCoord;
    output.Position = float4(texCoord * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.0f, 1.0f);
    return output;
}
