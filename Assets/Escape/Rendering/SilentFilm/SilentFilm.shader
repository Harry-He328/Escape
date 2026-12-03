// 默片（卓别林时代）胶片后处理。
// 正色片影调 + 强反差 + 棕褐调色/片基染色（保留部分原色，非纯黑白）
// + 按放映帧率跳变的颗粒、亮度闪烁、片门晃动、暗角、划痕、灰尘。
Shader "Hidden/Escape/SilentFilm"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "SilentFilm"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _SF_Params0;   // x intensity, y desaturation, z orthochromatic, w contrast
            float4 _SF_Params1;   // x grain, y flicker, z vignette, w gate weave
            float4 _SF_Params2;   // x scratches, y dust, z film frame index, w black lift
            float4 _SF_Params3;   // x key color protection, y saturation threshold, z key saturation boost
            float4 _SF_ShadowTone;
            float4 _SF_HighlightTone;
            float4 _SF_Tint;

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // 纵向划痕：每 ~6 帧换一批位置，期间轻微漂移，沿 y 方向断续。
            float Scratches(float2 uv, float frame, float amount, out float polarity)
            {
                polarity = 0;
                float result = 0;
                float block = floor(frame / 6.0);
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    float seed = block * 3.17 + i * 19.3;
                    if (Hash11(seed) > amount * 0.9) continue;

                    float x = Hash11(seed + 1.7) + (Hash11(frame + i * 7.1) - 0.5) * 0.004;
                    float w = lerp(0.0006, 0.0022, Hash11(seed + 4.2));
                    float ln = 1.0 - smoothstep(0.0, w, abs(uv.x - x));
                    float breakup = step(0.25, Hash12(float2(floor(uv.y * 14.0 + Hash11(seed) * 50.0), seed)));
                    float fade = 0.55 + 0.45 * sin(uv.y * 9.0 + seed * 3.0);
                    float s = ln * breakup * fade;
                    if (s > result)
                    {
                        result = s;
                        polarity = Hash11(seed + 9.9) > 0.5 ? 1 : -1; // 白=乳剂划伤，黑=片基划伤
                    }
                }
                return result;
            }

            // 灰尘：网格内每帧随机出现小黑点/白点。
            float Dust(float2 uv, float aspect, float frame, float amount, out float polarity)
            {
                polarity = 0;
                float2 grid = float2(26.0 * aspect, 26.0);
                float2 p = uv * grid;
                float2 cell = floor(p);
                float2 f = frac(p);
                float2 seed = cell + frame * float2(17.13, 31.71);

                if (amount <= 0 || Hash12(seed) > amount * 0.045) return 0;

                float2 center = 0.25 + Hash22(seed + 3.3) * 0.5;
                float r = lerp(0.04, 0.2, Hash12(seed + 7.7));
                float2 d = (f - center) * float2(1.0, lerp(0.6, 1.4, Hash12(seed + 1.1)));
                polarity = Hash12(seed + 5.5) > 0.3 ? -1 : 1; // 多数为黑点
                return 1.0 - smoothstep(r * 0.5, r, length(d));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float intensity = _SF_Params0.x;
                float desat     = _SF_Params0.y;
                float ortho     = _SF_Params0.z;
                float contrast  = _SF_Params0.w;
                float grainAmt  = _SF_Params1.x;
                float flickAmt  = _SF_Params1.y;
                float vigAmt    = _SF_Params1.z;
                float weaveAmt  = _SF_Params1.w;
                float scratchAmt= _SF_Params2.x;
                float dustAmt   = _SF_Params2.y;
                float frame     = _SF_Params2.z;
                float lift      = _SF_Params2.w;
                float keyAmt       = _SF_Params3.x;
                float keyThreshold = _SF_Params3.y;
                float keySat       = _SF_Params3.z;

                float2 uv = input.texcoord;
                float2 screenSize = _ScreenSize.xy;
                float aspect = screenSize.x / max(screenSize.y, 1.0);

                // 片门晃动：每帧轻微平移，纵向更明显
                float2 weave = (float2(Hash11(frame * 1.31 + 0.5), Hash11(frame * 2.17 + 0.9)) - 0.5)
                               * float2(0.0012, 0.0035) * weaveAmt;
                float3 srcLinear = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float3 linearCol = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + weave, 0).rgb;

                // 在感知(gamma)空间里做调色
                float3 c = LinearToSRGB(saturate(linearCol));

                // 正色片：对红不敏感、对蓝敏感
                float lumStd   = dot(c, float3(0.2126, 0.7152, 0.0722));
                float lumOrtho = dot(c, float3(0.05, 0.55, 0.40));
                float lum = lerp(lumStd, lumOrtho, ortho);

                // 放映亮度闪烁（整体 + 轻微的上下不均）
                float flick = (Hash11(frame * 7.77) - 0.5) * 0.22 * flickAmt;
                flick += (Hash11(frame * 3.33) - 0.5) * 0.06 * flickAmt * (uv.y - 0.5);

                // 强反差 S 曲线
                float lc = saturate((lum - 0.5) * contrast + 0.5);
                lc = lerp(lc, smoothstep(0.0, 1.0, lc), 0.5);
                lc = saturate(lc * (1.0 + flick));

                // 调色(toning)：暗部棕褐、亮部奶油白。只取色相，亮度归一化，避免整体被压暗
                const float3 kLumW = float3(0.2126, 0.7152, 0.0722);
                float3 tone = lerp(_SF_ShadowTone.rgb, _SF_HighlightTone.rgb, smoothstep(0.0, 1.0, lc));
                tone /= max(dot(tone, kLumW), 1e-3);
                float3 mono = lc * tone;

                // 残留原色：原色相对自身灰度的色差，按新影调亮度缩放后叠回单色底上
                float3 chroma = (c - lumStd) * min(lc / max(lumStd, 0.05), 2.0);
                float3 col = mono + chroma * (1.0 - desat);

                // 染色(tinting)
                col *= _SF_Tint.rgb;

                // 关键色保护：高饱和像素（玩法相关的红/蓝/绿等）保留原色，不调色、不做正色片压暗，可再提饱和
                float maxC = max(c.r, max(c.g, c.b));
                float minC = min(c.r, min(c.g, c.b));
                float sat = (maxC - minC) / max(maxC, 1e-3);
                float protect = smoothstep(keyThreshold, keyThreshold + 0.2, sat)
                              * smoothstep(0.03, 0.12, maxC)   // 近黑处饱和度不可靠，不保护
                              * keyAmt;
                float3 keyCol = saturate(lumStd + (c - lumStd) * keySat) * (1.0 + flick);
                col = lerp(col, keyCol, protect);

                // 提起黑位（带暗部色）
                col = lift * _SF_ShadowTone.rgb + col * (1.0 - lift);

                // 颗粒：随放映帧跳变，中间调最明显
                float2 grainPx = floor(uv * screenSize / 1.5);
                float g = Hash12(grainPx + frame * float2(37.1, 11.7)) - 0.5;
                g += Hash12(grainPx * 0.5 + frame * float2(5.3, 23.9)) - 0.5;
                float mid = 0.35 + 0.65 * saturate(4.0 * lc * (1.0 - lc));
                col += g * 0.16 * grainAmt * mid;

                // 划痕与灰尘
                float pol;
                float s = Scratches(uv, frame, scratchAmt, pol);
                col = lerp(col, pol > 0 ? _SF_HighlightTone.rgb : _SF_ShadowTone.rgb * 0.15, s * 0.6);
                float dPol;
                float d = Dust(uv, aspect, frame, dustAmt, dPol);
                col = lerp(col, dPol > 0 ? _SF_HighlightTone.rgb : float3(0.02, 0.015, 0.01), d * 0.85);

                // 暗角 + 中心光斑（放映机光源）
                float2 v = (uv - 0.5) * float2(aspect / 1.333, 1.0);
                float r = length(v);
                float vig = 1.0 - vigAmt * smoothstep(0.3, 0.85, r);
                vig *= 1.0 + 0.06 * vigAmt * (1.0 - smoothstep(0.0, 0.5, r));
                vig *= 1.0 - (Hash11(frame * 5.1) * 0.08 * flickAmt) * smoothstep(0.4, 0.9, r);
                col *= vig;

                float3 result = SRGBToLinear(saturate(col));
                result = lerp(srcLinear, result, intensity);
                return half4(result, 1.0);
            }
            ENDHLSL
        }
    }
}
