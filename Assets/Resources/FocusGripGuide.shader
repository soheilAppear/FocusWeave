Shader "Hidden/FocusWeave/GripGuide"
{
    Properties { _MainTex ("Font atlas", 2D) = "white" {} }
    SubShader
    {
        Cull Off
        ZTest Always
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Interpolators
            {
                float4 vertex : SV_POSITION;
                float4 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;

            Interpolators vert(Input input)
            {
                Interpolators output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Interpolators, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                    output.color.rgb = GammaToLinearSpace(output.color.rgb);
                #endif
                return output;
            }

            fixed4 frag(Interpolators input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                fixed4 color = input.color;
                if (input.uv.z > 0)
                {
                    float radius = min(19.0, min(input.uv.z, input.uv.w));
                    float2 edge = abs(input.uv.xy) - input.uv.zw + radius;
                    float d = length(max(edge, 0.0)) - radius;
                    color.a *= saturate(0.5 - d / max(fwidth(d), 0.001));
                }
                else
                    color.a *= tex2D(_MainTex, input.uv.xy).a;
                return color;
            }
            ENDCG
        }
    }
}
