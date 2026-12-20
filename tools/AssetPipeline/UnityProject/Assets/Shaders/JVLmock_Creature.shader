Shader "JVLmock_Creature"
{
    Properties
    {
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic", 2D) = "black" {}
        _Metallic ("Metallic", Range(0,1)) = 0.0
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _EmissionMap ("Emission", 2D) = "black" {}
        _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _StyleTex ("Style Texture", 2D) = "white" {}
        _Hue ("Hue", Range(-0.5,0.5)) = 0.0
        _Saturation ("Saturation", Range(-1,1)) = 0.0
        _Value ("Value", Range(-1,1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
