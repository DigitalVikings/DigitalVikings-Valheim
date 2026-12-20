Shader "JVLmock_Vegetation"
{
    Properties
    {
        _MainTex ("Albedo (RGB) Alpha", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.45
        _Glossiness ("Smoothness", Range(0,1)) = 0.15
        _Height ("Sway Height", Float) = 6.0
        _UV2Height ("Use UV2 as Height", Float) = 1.0
        _SwayFrequency ("Sway Frequency", Float) = 1.5
        _SwayDistance ("Sway Distance", Float) = 0.25
        _RippleDistance ("Ripple Distance", Float) = 0.08
        _RippleDeadzoneMin ("Ripple Deadzone Min", Float) = 0.6
        _RippleDeadzoneMax ("Ripple Deadzone Max", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
