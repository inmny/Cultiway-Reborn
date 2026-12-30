Shader "Cultiway/WorldEffects"
{
    Properties { [HideInInspector] _FormAtlas ("Form atlas", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "DisableBatching" = "True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "WorldEffects.cginc"
            ENDCG
        }
    }
}
