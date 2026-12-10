
Shader "House/GhostGalaxy"
{
    Properties
    {
        _DeepColor   ("Night sky",      Color) = (0.002, 0.004, 0.025, 1)
        _MidColor    ("Ghost blue",     Color) = (0.015, 0.055, 0.26, 1)
        _NebulaA     ("Nebula indigo",  Color) = (0.07, 0.09, 0.32, 1)
        _NebulaB     ("Nebula teal",    Color) = (0.03, 0.18, 0.38, 1)
        _StarColor   ("Star colour",    Color) = (0.90, 0.94, 1.00, 1)
        _RimColor    ("Rim glow",       Color) = (0.10, 0.20, 0.50, 1)
        _Scale       ("Cloud scale",    Float) = 0.9
        _Depth       ("Parallax depth", Float) = 0.55
        _Speed       ("Drift speed",    Float) = 0.05
        _StarAmount  ("Star amount",    Range(0, 1)) = 0.8
        _Brightness  ("Brightness",     Float) = 1.0
        _RimPower    ("Rim power",      Float) = 2.5
        _Seed        ("Seed (per ghost)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _DeepColor, _MidColor, _NebulaA, _NebulaB, _StarColor, _RimColor;
            float _Scale, _Depth, _Speed, _StarAmount, _Brightness, _RimPower, _Seed;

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

            float3 hash33(float3 p)
            {
                return float3(hash13(p), hash13(p + 17.1), hash13(p + 41.7));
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
                for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.03 + 11.7; a *= 0.5; }
                return s;
            }

            float stars(float3 p, float density, float size)
            {
                float3 q = p * density;
                float3 cell = floor(q);
                float3 f = frac(q);
                float3 h = hash33(cell);
                float d = length(f - (0.2 + 0.6 * h));
                float present = step(0.55, hash13(cell + 7.3));
                float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.5 + h.x * 3.0) + h.y * 6.2831);
                return smoothstep(size, 0.0, d) * present * twinkle;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 vdir = normalize(i.oview);
                float3 n = normalize(i.onormal);
                float t = _Time.y * _Speed;
                float3 seed = float3(_Seed * 13.1, _Seed * 7.7, _Seed * 3.3);

                float3 pFar  = (i.opos - vdir * _Depth * 3.0) * _Scale + seed;
                float3 pMid  = (i.opos - vdir * _Depth * 1.8) * _Scale + seed;
                float3 pNear = (i.opos - vdir * _Depth * 0.8) * _Scale + seed;

                float farCloud  = fbm(pFar  * 0.9 + float3(t, 0, -t * 0.6));
                float midCloud  = fbm(pMid  * 1.3 + float3(-t * 1.4, t, 0));
                float nearCloud = fbm(pNear * 1.9 + float3(0, -t * 1.8, t));

                float3 col = lerp(_DeepColor.rgb, _MidColor.rgb, smoothstep(0.25, 0.75, farCloud));
                col = lerp(col, _NebulaA.rgb, smoothstep(0.50, 0.85, midCloud) * 0.5);
                col = lerp(col, _NebulaB.rgb, smoothstep(0.60, 0.90, nearCloud) * 0.4);

                float band = 1.0 - saturate(abs(dot(normalize(pMid + 0.001), float3(0.35, 0.8, 0.45))) * 3.2);
                col += _NebulaB.rgb * band * band * smoothstep(0.35, 0.9, midCloud) * 0.15;

                float s = stars(pFar, 9.0, 0.14) * 0.8 + stars(pMid, 6.0, 0.17) + stars(pNear, 3.5, 0.2) * 1.3;
                col += _StarColor.rgb * s * _StarAmount * 2.2;

                float rim = pow(1.0 - saturate(abs(dot(n, vdir))), _RimPower);
                col += _RimColor.rgb * rim * 0.5;

                return fixed4(col * _Brightness, 1);
            }
            ENDCG
        }
    }
}
