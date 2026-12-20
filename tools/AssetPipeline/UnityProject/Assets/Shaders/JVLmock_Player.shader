Shader "JVLmock_Player"
{
    Properties
    {
        _MainTex ("Skin Albedo", 2D) = "white" {}
        _SkinColor ("Skin Color", Color) = (1,1,1,1)
        _SkinBumpMap ("Skin Normal", 2D) = "bump" {}
        _ChestTex ("Chest Albedo", 2D) = "white" {}
        _ChestBumpMap ("Chest Normal", 2D) = "bump" {}
        _ChestMetal ("Chest Metal", 2D) = "black" {}
        _LegsTex ("Legs Albedo", 2D) = "white" {}
        _LegsBumpMap ("Legs Normal", 2D) = "bump" {}
        _LegsMetal ("Legs Metal", 2D) = "black" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _MetalGlossiness ("Metal Smoothness", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass { CGPROGRAM #pragma vertex vert #pragma fragment frag float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);} fixed4 frag():SV_Target{return 1;} ENDCG }
    }
}
