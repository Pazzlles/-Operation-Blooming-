Shader "Blooming/ResultBlur"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay-1" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma target 3.0
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            struct InputVertex
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                fixed alpha : TEXCOORD0;
                float4 screen : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(InputVertex input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.screen = ComputeNonStereoScreenPos(output.vertex);
                output.alpha = input.color.a;
                return output;
            }
            fixed4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.screen.xy / input.screen.w;
                // A 1:16 mip plus a Gaussian kernel keeps detail out of the end screen.
                float2 stepUV = 16 * _MainTex_TexelSize.xy;
                half3 color = 0;
                [unroll] for (int y = -1; y <= 1; ++y)
                [unroll] for (int x = -1; x <= 1; ++x)
                {
                    float2 pos = uv + float2(x, y) * stepUV;
                    half weight = (2 - abs(x)) * (2 - abs(y));
                    color += weight * tex2Dlod(_MainTex, float4(pos, 0, 4)).rgb;
                }
                return fixed4(color * (0.42 / 16), input.alpha);
            }
            ENDCG
        }
    }
}
