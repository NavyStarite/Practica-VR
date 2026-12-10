
Shader "House/MirrorSurface"
{
    Properties
    {
        _ReflectionTex ("Reflection (set by PlanarMirror)", 2D) = "black" {}
        _LeftTex ("Left eye reflection (VR, set by PlanarMirror)", 2D) = "black" {}
        _RightTex ("Right eye reflection (VR, set by PlanarMirror)", 2D) = "black" {}
        _StereoMirror ("Use the per-eye textures (set by PlanarMirror)", Float) = 0
        _FlipV ("Flip vertically (set by PlanarMirror)", Float) = 0
        _Tint ("Tint", Color) = (0.93, 0.97, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _ReflectionTex;
            sampler2D _LeftTex;
            sampler2D _RightTex;
            float _StereoMirror;
            float _FlipV;
            fixed4 _Tint;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                if (_FlipV > 0.5) uv.y = 1.0 - uv.y;

                fixed4 col;
                if (_StereoMirror > 0.5)
                {
                    #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                        col = (unity_StereoEyeIndex == 0) ? tex2D(_LeftTex, uv) : tex2D(_RightTex, uv);
                    #else
                        col = tex2D(_LeftTex, uv);
                    #endif
                }
                else
                {
                    col = tex2D(_ReflectionTex, uv);
                }
                return col * _Tint;
            }
            ENDCG
        }
    }
}
