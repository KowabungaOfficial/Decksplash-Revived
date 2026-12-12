// Decksplash Revived 1.9.23: the passes the plugin draws, around the SMAA reference (SMAA.hlsl, put in front of this
// by make_embed.py). One full-screen triangle per pass, no vertex buffer.
// Textures: t0 / t1 / t2 per pass as below. Samplers: s0 linear-clamp, s1 point-clamp (SMAA.hlsl's two, given
// registers by make_embed.py). b0: SMAA_RT_METRICS (1/width, 1/height, width, height).

Texture2D Tex0 : register(t0);
Texture2D Tex1 : register(t1);
Texture2D Tex2 : register(t2);

void DsrTriangle(uint id, out float4 pos, out float2 tc)
{
    tc = float2((id << 1) & 2, id & 2);
    pos = float4(tc * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
}

// 1: edges (Tex0 = the picture, read without sRGB decoding: luma edges want gamma values)
void EdgeVS(uint id : SV_VertexID, out float4 pos : SV_POSITION, out float2 tc : TEXCOORD0, out float4 off[3] : TEXCOORD1)
{
    DsrTriangle(id, pos, tc);
    SMAAEdgeDetectionVS(tc, off);
}
float2 EdgePS(float4 pos : SV_POSITION, float2 tc : TEXCOORD0, float4 off[3] : TEXCOORD1) : SV_Target
{
    return SMAALumaEdgeDetectionPS(tc, off, Tex0);
}

// 2: blending weights (Tex0 = edges, Tex1 = area texture, Tex2 = search texture)
void WeightVS(uint id : SV_VertexID, out float4 pos : SV_POSITION, out float2 tc : TEXCOORD0, out float2 pix : TEXCOORD1, out float4 off[3] : TEXCOORD2)
{
    DsrTriangle(id, pos, tc);
    SMAABlendingWeightCalculationVS(tc, pix, off);
}
float4 WeightPS(float4 pos : SV_POSITION, float2 tc : TEXCOORD0, float2 pix : TEXCOORD1, float4 off[3] : TEXCOORD2) : SV_Target
{
    return SMAABlendingWeightCalculationPS(tc, pix, off, Tex0, Tex1, Tex2, float4(0.0, 0.0, 0.0, 0.0));
}

// 3: blending (Tex0 = the picture, read with sRGB decoding when it has it; Tex1 = the weights)
void BlendVS(uint id : SV_VertexID, out float4 pos : SV_POSITION, out float2 tc : TEXCOORD0, out float4 off : TEXCOORD1)
{
    DsrTriangle(id, pos, tc);
    SMAANeighborhoodBlendingVS(tc, off);
}
float4 BlendPS(float4 pos : SV_POSITION, float2 tc : TEXCOORD0, float4 off : TEXCOORD1) : SV_Target
{
    return SMAANeighborhoodBlendingPS(tc, off, Tex0, Tex1);
}
