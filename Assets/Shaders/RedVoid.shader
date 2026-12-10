
Shader "House/RedVoid"
{
    Properties
    {
        _VoidColor ("Void (almost black)", Color) = (0.015, 0.0, 0.01, 1)
        _RedColor  ("Void red",            Color) = (1.0, 0.03, 0.02, 1)
        _Intensity ("Glow intensity",      Float) = 2.5
        _Scale     ("Swirl scale",         Float) = 2.2
        _Speed     ("Swirl speed",         Float) = 0.5
        _RimPower  ("Rim power",           Float) = 2.0
        _Seed      ("Seed (per ghost)",    Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _VoidColor, _RedColor;
            float _Intensity, _Scale, _Speed, _RimPower, _Seed;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 opos : TEXCOORD0;
                float3 oview : TEXCOORD1;
                float3 onormal : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.opos = v.vertex.xyz;
                o.oview = ObjSpaceViewDir(v.vertex);
                o.onormal = v.normal;
                return o;
            }

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash13(i),                    n100 = hash13(i + float3(1, 0, 0));
                float n010 = hash13(i + float3(0, 1, 0)),  n110 = hash13(i + float3(1, 1, 0));
                float n001 = hash13(i + float3(0, 0, 1)),  n101 = hash13(i + float3(1, 0, 1));
                float n011 = hash13(i + float3(0, 1, 1)),  n111 = hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            float fbm(float3 p)
            {
                float a = 0.5, s = 0.0;
                for (int k = 0; k < 3; k++) { s += a * vnoise(p); p = p * 2.1 + 5.3; a *= 0.5; }
                return s;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 vdir = normalize(i.oview);
                float3 n = normalize(i.onormal);
                float t = _Time.y * _Speed;
                float3 seed = float3(_Seed * 5.3, _Seed * 2.9, _Seed * 8.1);

                float3 p = (i.opos - vdir * 0.25) * _Scale + seed;
                float3 warp = float3(fbm(p + float3(0, t, 0)), fbm(p + float3(5.2, 0, t)), fbm(p + float3(0, 9.1, -t)));
                float swirl = fbm(p + warp * 1.6 + float3(t, -t, 0));

                float tendrils = smoothstep(0.45, 0.85, swirl);
                float3 col = lerp(_VoidColor.rgb, _RedColor.rgb * 0.35, tendrils);

                float rim = pow(1.0 - saturate(abs(dot(n, vdir))), _RimPower);
                float pulse = 0.85 + 0.15 * sin(_Time.y * 2.2 + _Seed * 6.0);
                col += _RedColor.rgb * rim * _Intensity * pulse;

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
