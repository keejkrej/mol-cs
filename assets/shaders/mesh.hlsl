cbuffer SceneConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    float3 CameraPosition;
    float Padding;
};

struct VertexInput
{
    float3 Position : POSITION;
    float3 Normal : NORMAL;
    float3 Color : COLOR;
};

struct VertexOutput
{
    float4 Position : SV_Position;
    float3 WorldPos : TEXCOORD0;
    float3 Color : COLOR;
    float3 Normal : NORMAL;
};

VertexOutput VSMain(VertexInput input)
{
    VertexOutput output;
    output.Position = mul(float4(input.Position, 1.0), ViewProjection);
    output.WorldPos = input.Position;
    output.Color = input.Color;
    output.Normal = normalize(input.Normal);
    return output;
}

float4 PSMain(VertexOutput input) : SV_Target
{
    float3 lightDir = normalize(float3(0.3, 0.8, 0.5));
    float3 normal = normalize(input.Normal);
    float3 viewDir = normalize(CameraPosition - input.WorldPos);
    if (dot(normal, viewDir) < 0.0)
    {
        normal = -normal;
    }

    float diffuse = saturate(dot(normal, lightDir));
    float ambient = 0.3;
    float3 lit = input.Color * (ambient + diffuse * 0.7);
    return float4(lit, 1.0);
}
