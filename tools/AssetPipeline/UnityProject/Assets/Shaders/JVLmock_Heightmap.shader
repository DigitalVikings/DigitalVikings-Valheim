Shader "JVLmock_Heightmap"
{
    Properties
    {
        _MainTex ("Terrain Albedo", 2D) = "white" {}
        _BumpMap ("Terrain Normal", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic Smoothness", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
