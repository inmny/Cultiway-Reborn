// 与平面画层共用所有笔法。实色、半透明和纯发光以同一份网格和片元覆盖范围参与合成。
Shader "Cultiway/WorldDepth"
{
    Properties { [HideInInspector] _FormAtlas ("Form atlas", 2D) = "black" {} }
    SubShader
    {
        Cull Off
        ZTest LEqual
        CGINCLUDE
        #include "WorldEffects.cginc"
        #include "FormTransparency.cginc"

        float4 Solid(EffectPixel input) : SV_Target
        {
            float4 color = Fragment(input);
            clip(color.a - .998);
            return color;
        }

        FormTransparentOutput Veil(EffectPixel input)
        {
            float4 color = Fragment(input);
            if (color.a < .001 || color.a >= .998) discard;
            return formTransparent(color, input.position.z);
        }

        float4 Glow(EffectPixel input) : SV_Target
        {
            Shape shape = _EffectsShapes[input.shape];
            if (((uint)shape.detail.w & 31u) != 24u || shape.anchor.w <= .5) discard;
            return Fragment(input);
        }
        ENDCG
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Solid
            ENDCG
        }
        Pass
        {
            ZWrite Off
            Blend 0 One One
            Blend 1 Zero OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Veil
            ENDCG
        }
        Pass
        {
            ZWrite Off
            Blend One One
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Glow
            ENDCG
        }
    }
    Fallback Off
}
