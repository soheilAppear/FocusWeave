Shader "Hidden/GazeDepthAwareFoveatedBlur"
{
    Properties
    {
        _MainTex ("MainTex", 2D) = "white" {} // Source image
        _BlurTex ("BlurTex", 2D) = "white" {} // Mipmapped blur image
    }

    SubShader
    {
        Cull Off            // Fullscreen quad
        ZWrite Off          // Do not write depth
        ZTest Always        // Always pass

        Pass
        {
            CGPROGRAM
            #pragma vertex vert          // Stereo-aware fullscreen vertex
            #pragma fragment frag        // Fragment shader
            #pragma target 3.5           // Texture arrays for instanced stereo and Quest multiview
            #pragma multi_compile_instancing
            #pragma multi_compile __ CHROMABLUR_ON

            #include "UnityCG.cginc"     // Unity helpers

            struct appdata
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 eyeUV : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Color and depth must address the same eye. These become texture
            // arrays in multiview/instanced stereo and 2D samplers in multipass.
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_MainTex);
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_BlurTex);
            float4 _MainTex_TexelSize;   // Source texel size for direct blur
            float4 _BlurTex_TexelSize;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture); // Camera depth texture

            float4 _GazeUV;              // xy = left/mono gaze UV, zw = right gaze UV

            float _FocusMeters;          // Focus plane distance
            float _FoveaInnerDeg;        // Inner fovea angle
            float _FoveaOuterDeg;        // Outer fovea angle

            float _DefocusAtMaxBlurDiopters; // Normalize defocus into 0..1
            float _BlurStrength;             // Global strength multiplier
            float _Engage01;                 // 0..1 ramp

            float _TanHalfFovX;          // tan(FOVx/2)
            float _TanHalfFovY;          // tan(FOVy/2)

            float _MaxMip;               // Maximum mip to sample

            float _BasePeripheryBlur;    // Base blur
            float _DepthBlurWeight;      // Depth defocus contribution
            float _UseDirectBlur;        // 1 = use direct multi-tap blur
            float _DirectBlurRadiusPixels;// Direct blur radius

            float _DebugGazeDot;         // Debug dot opacity
            float _DotRadiusUV;          // Dot radius in UV

            // Chromatic aberration uniforms (Thibos LCA model)
            float _ChromaticOffsetR;     // Per-channel dioptric offset: R (default -0.4 D)
            float _ChromaticOffsetG;     // Per-channel dioptric offset: G (default  0.0 D)
            float _ChromaticOffsetB;     // Per-channel dioptric offset: B (default +1.0 D)
            float _ChromaticBlurStrength;// Scales diopters -> mip level (default 1.0)
            float _MaxChromaticMip;      // Upper mip clamp (default 6)
            float _ChromaticFovealWeight;// Chromatic blur scale at foveal centre (default 0.5)

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.eyeUV = v.texcoord;
                // Blit supplies UVs for the source. A resolved MSAA source can
                // be upside down relative to viewport coordinates and depth.
            #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0)
                    o.eyeUV.y = 1.0 - o.eyeUV.y;
            #endif
                return o;
            }

            float2 StereoTextureUV(float2 eyeUV)
            {
            #if defined(UNITY_SINGLE_PASS_STEREO)
                return UnityStereoTransformScreenSpaceTex(eyeUV);
            #else
                return eyeUV;
            #endif
            }

            float2 EyeTexelSize()
            {
                float2 texel = abs(_MainTex_TexelSize.xy);
            #if defined(UNITY_SINGLE_PASS_STEREO)
                texel /= unity_StereoScaleOffset[unity_StereoEyeIndex].xy;
            #endif
                return texel;
            }

            float2 ClampEyeUV(float2 eyeUV)
            {
                // Clamp taps to pixel centers without stretching the source edges
                // when switching between the sharp blit and the effect.
                float2 inset = 0.5 * EyeTexelSize();
                return clamp(eyeUV, inset, 1.0 - inset);
            }

            float2 CurrentEyeGazeUV()
            {
            #if defined(UNITY_SINGLE_PASS_STEREO) || defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                return (unity_StereoEyeIndex == 0) ? _GazeUV.xy : _GazeUV.zw;
            #else
                return _GazeUV.xy;
            #endif
            }

            fixed4 SampleSharp(float2 uv)
            {
                return UNITY_SAMPLE_SCREENSPACE_TEXTURE(_MainTex, StereoTextureUV(ClampEyeUV(uv)));
            }

            fixed4 SampleBlurMip(float2 texUV, float lod)
            {
            #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                return UNITY_SAMPLE_TEX2DARRAY_LOD(_BlurTex, float3(texUV, unity_StereoEyeIndex), lod);
            #else
                #if defined(UNITY_SINGLE_PASS_STEREO)
                    // Keep the trilinear footprint inside this eye on packed targets.
                    float4 eye = unity_StereoScaleOffset[unity_StereoEyeIndex];
                    float inset = min(0.5 * eye.x, _BlurTex_TexelSize.x * exp2(lod));
                    texUV.x = clamp(texUV.x, eye.z + inset, eye.z + eye.x - inset);
                #endif
                return tex2Dlod(_BlurTex, float4(texUV, 0, lod));
            #endif
            }

            // A single coarse mip shows a stair-step pattern on diagonal lights.
            // Use four symmetric taps from a slightly finer level to keep those
            // edges smooth as the gaze moves across the hallway.
            fixed4 SampleMonochromeMip(float2 uv, float lod)
            {
                float level = max(0.0, lod - 0.5);
                float2 offset = 0.5 * abs(_BlurTex_TexelSize.xy) * exp2(level);
                float2 a = offset * float2(1.0,  0.5);
                float2 b = offset * float2(0.5, -1.0);
                return 0.25 * (SampleBlurMip(uv + a, level) + SampleBlurMip(uv - a, level)
                             + SampleBlurMip(uv + b, level) + SampleBlurMip(uv - b, level));
            }

            fixed4 SampleDirectBlur(float2 uv, float blur01, fixed4 center)
            {
                float radius = max(1.0, _DirectBlurRadiusPixels) * saturate(blur01);
                float2 px = EyeTexelSize() * radius;

                fixed4 c = center * 0.18;
                c += SampleSharp(uv + float2( px.x, 0.0)) * 0.10;
                c += SampleSharp(uv + float2(-px.x, 0.0)) * 0.10;
                c += SampleSharp(uv + float2(0.0,  px.y)) * 0.10;
                c += SampleSharp(uv + float2(0.0, -px.y)) * 0.10;
                c += SampleSharp(uv + float2( px.x,  px.y)) * 0.08;
                c += SampleSharp(uv + float2(-px.x,  px.y)) * 0.08;
                c += SampleSharp(uv + float2( px.x, -px.y)) * 0.08;
                c += SampleSharp(uv + float2(-px.x, -px.y)) * 0.08;

                float2 px2 = px * 1.85;
                c += SampleSharp(uv + float2( px2.x, 0.0)) * 0.05;
                c += SampleSharp(uv + float2(-px2.x, 0.0)) * 0.05;

                return c;
            }

            // Convert angular eccentricity from gaze center
            float EccentricityDeg(float2 uv, float2 gazeUV)
            {
                float2 d = (uv - gazeUV) * 2.0;                   // Map viewport to [-1..1]
                float2 t = float2(d.x * _TanHalfFovX, d.y * _TanHalfFovY); // Scale by tan(FOV/2)
                float ang = atan(length(t));                       // Angular distance
                return degrees(ang);                               // Return degrees
            }

            // Convert depth texture to linear eye depth
            float LinearEyeDepthMeters(float2 uv)
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv); // Sample depth
                return max(1e-4, LinearEyeDepth(raw));                     // Linearize
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.eyeUV;
                float2 texUV = StereoTextureUV(ClampEyeUV(uv)); // Depth and downsampled color
                float2 gazeUV = CurrentEyeGazeUV(); // Gaze center for current eye

                fixed4 sharpCol = SampleSharp(i.uv);
                fixed4 outCol = sharpCol;              // Default output is sharp

                // Only do blur if engaged
                if (_Engage01 > 0.0001)
                {
                    float eccDeg = EccentricityDeg(uv, gazeUV); // Angular eccentricity

                    // Fovea mask based on angular eccentricity (smoothstep-like)
                    float t = saturate((eccDeg - _FoveaInnerDeg) / max(1e-5, (_FoveaOuterDeg - _FoveaInnerDeg)));
                    float foveaMask = t * t * (3.0 - 2.0 * t); // Smoothstep curve

                    // Depth-based defocus
                    float z  = LinearEyeDepthMeters(texUV);    // Depth at pixel
                    float zf = max(1e-4, _FocusMeters);         // Focus depth

                    float defocusDiopters = abs((1.0 / z) - (1.0 / zf)); // Diopters difference
                    float defocusN = saturate(defocusDiopters / max(1e-5, _DefocusAtMaxBlurDiopters)); // Normalize

                    float blurFactor = saturate(_BasePeripheryBlur + _DepthBlurWeight * defocusN); // Combine periphery + depth

                    // Keep the original fully engaged kernel throughout a fade.
                    // Scaling its offsets with time swept the taps across carpet
                    // and rail edges, making individual pixels brighten and then
                    // darken even with a perfectly still eye. Only mix opacity varies.
                    float kernel = saturate(foveaMask * blurFactor * _BlurStrength);
                    float blend = kernel * saturate(_Engage01);

                    if (blend > 0.0001)
                    {
                        fixed4 blurCol;

                        if (_UseDirectBlur > 0.5)
                        {
                            // Default Monochrome path and no-mip resource fallback.
                            blurCol = SampleDirectBlur(i.uv, kernel, sharpCol);
                        }
                        else
                        {
#if CHROMABLUR_ON
                            // Signed defocus in diopters (+ = pixel nearer than focus plane)
                            float D_defocus = (1.0 / z) - (1.0 / zf);

                            // Per-channel effective defocus: Thibos reduced chromatic eye model
                            float D_R = D_defocus + _ChromaticOffsetR;
                            float D_G = D_defocus + _ChromaticOffsetG;
                            float D_B = D_defocus + _ChromaticOffsetB;

                            // Reduce chromatic blur at foveal centre so foveated sharpness is preserved
                            float fovealScale = lerp(_ChromaticFovealWeight, 1.0, foveaMask);

                            // Map |defocus| * strength to mip level, clamped
                            float mipR = clamp(abs(D_R) * _ChromaticBlurStrength * fovealScale, 0.0, _MaxChromaticMip);
                            float mipG = clamp(abs(D_G) * _ChromaticBlurStrength * fovealScale, 0.0, _MaxChromaticMip);
                            float mipB = clamp(abs(D_B) * _ChromaticBlurStrength * fovealScale, 0.0, _MaxChromaticMip);

                            // Three samples of the same mipped blur RT at per-channel mip levels
                            fixed4 sampleR = SampleBlurMip(texUV, mipR);
                            fixed4 sampleG = SampleBlurMip(texUV, mipG);
                            fixed4 sampleB = SampleBlurMip(texUV, mipB);

                            blurCol = fixed4(sampleR.r, sampleG.g, sampleB.b, 1.0);
#else
                            float lod = kernel * _MaxMip;
                            blurCol = SampleMonochromeMip(texUV, lod);
#endif
                        }
                        // The compositor uses source alpha for passthrough coverage.
                        // Blurring it would make coverage pulse as focus changes.
                        outCol.rgb = lerp(sharpCol.rgb, blurCol.rgb, blend);
                    }
                }

                // Debug dot
                if (_DebugGazeDot > 0.0)
                {
                    float r = length(uv - gazeUV);
                    float edge = max(fwidth(r), 1e-6);
                    float coverage = 1.0 - smoothstep(_DotRadiusUV - edge, _DotRadiusUV + edge, r);
                    outCol.rgb = lerp(outCol.rgb, float3(1, 0, 0), coverage * saturate(_DebugGazeDot));
                }

                return outCol; // Output pixel
            }

            ENDCG
        }
    }
}
