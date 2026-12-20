Shader "EscapeFromDWM/Screen"
{
    Properties
    {
        _MainTex ("Screen Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Brightness ("Brightness", Range(0.0, 3.0)) = 1.0
        _Alpha ("Opacity", Range(0.0, 1.0)) = 1.0
        _Gamma ("Gamma", Range(0.2, 3.0)) = 1.0
        _UseDepthTest ("Use Scene Depth", Float) = 1.0
        _DepthBias ("Depth Bias (m)", Float) = 0.05
        _FlipDepthY ("Flip Depth UV Y", Float) = 0.0
        _CropRect ("Crop Rect (L,B,R,T)", Vector) = (0, 0, 1, 1)
        _CullMode ("Cull Mode (0=Off, 2=Back)", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Cull [_CullMode]
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex    : SV_POSITION;
                float2 uv        : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 _Color;
            float _Brightness;
            float _Alpha;
            float _Gamma;
            float _UseDepthTest;
            float _DepthBias;
            float _FlipDepthY;
            float4 _CropRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.screenPos = ComputeScreenPos(o.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_UseDepthTest > 0.5)
                {
                    float2 screenUV = i.screenPos.xy / i.screenPos.w;
                    if (_FlipDepthY > 0.5)
                    {
                        screenUV.y = 1.0 - screenUV.y;
                    }

                    float rawSceneDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, saturate(screenUV));
                    float sceneEyeDepth = LinearEyeDepth(rawSceneDepth);
                    float fragEyeDepth = i.screenPos.w;

                    if (fragEyeDepth > sceneEyeDepth + _DepthBias)
                    {
                        discard;
                    }
                }

                float2 croppedUV = lerp(_CropRect.xy, _CropRect.zw, i.uv);
                fixed4 tex = tex2D(_MainTex, croppedUV);

                float3 rgb = pow(max(tex.rgb, 0.0), _Gamma) * _Color.rgb * _Brightness;
                float alpha = saturate(_Alpha * _Color.a);

                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}
