Shader "JVLmock_WeaponGlow"
{
    Properties
    {
        _MainTex ("Main Texture", 2D) = "white" {}
        _CurlTex ("Curl Noise", 2D) = "gray" {}
        _Color ("Glow Color", Color) = (1,1,1,1)
        _ScrollSpeed ("Scroll Speed", Float) = 1.0
        _CurlStrength ("Curl Strength", Float) = 0.1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
