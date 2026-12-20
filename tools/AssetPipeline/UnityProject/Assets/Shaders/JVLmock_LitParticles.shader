Shader "JVLmock_LitParticles"
{
    Properties
    {
        _MainTex ("Particle Texture", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Color ("Tint Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission Color", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
