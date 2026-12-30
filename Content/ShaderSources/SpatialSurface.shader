Shader "Cultiway/SpatialSurface"
{
    Properties { _WorldTime ("World Time", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "SpatialSurface.cginc"
            ENDCG
        }
    }
    Fallback Off
}
