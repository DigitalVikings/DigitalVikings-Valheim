Shader "JVLmock_Grass"
{
    Properties
    {
        _MainTex ("Albedo (RGB) Alpha", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Color ("Top Color", Color) = (1,1,1,1)
        _BaseColor ("Base Color", Color) = (0.6,0.55,0.4,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        _Height ("Wind Height", Float) = 0.6
        _PushDistance ("Player Push Distance", Float) = 0.6
        _PushScale ("Player Push Scale", Float) = 0.5
        _SwayFrequency ("Sway Frequency", Float) = 1.8
        _SwayDistance ("Sway Distance", Float) = 0.15
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
