// 保留原模型的表面笔法。纯色面、流动表面和发光面都读取当前相机的实体深度。
Shader "Cultiway/SpatialDepth"
{
    Properties { _WorldTime ("World Time", Float) = 0 }
    SubShader
    {
        Cull Off
        ZTest LEqual
        CGINCLUDE
        #include "SpatialSurface.cginc"
        #include "FormTransparency.cginc"
        float4 body(v2f i) { return i.surface.w < .5 ? i.color : frag(i); }
        float4 solid(v2f i):SV_Target
        {
            float4 c = body(i);
            clip(c.a - .998);
            return c;
        }
        FormTransparentOutput veil(v2f i)
        {
            float4 c = body(i);
            if (c.a < .001 || c.a >= .998) discard;
            c.rgb *= c.a;
            return formTransparent(c, i.vertex.z);
        }
        float4 glow(v2f i):SV_Target { return i.color; }
        ENDCG
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment solid
            ENDCG
        }
        Pass
        {
            ZWrite Off
            Blend 0 One One
            Blend 1 Zero OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment veil
            ENDCG
        }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha One
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment glow
            ENDCG
        }
    }
    Fallback Off
}
