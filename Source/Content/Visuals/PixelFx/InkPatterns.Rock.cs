using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>不等宽的岩石顶点，局部剖面随岩块一起翻转。</summary>
    private static readonly Vector3[] Hull =
    [
        new(-.51f, .80f, .04f), new(.57f, .79f, -.06f), new(-.49f, -.85f, -.04f), new(.54f, -.75f, .08f),
        new(.04f, -.55f, .83f), new(-.06f, .49f, .89f), new(-.03f, -.53f, -.81f), new(.05f, .51f, -.77f),
        new(.82f, .03f, -.49f), new(.87f, -.05f, .51f), new(-.80f, -.07f, -.52f), new(-.88f, .04f, .45f)
    ];

    /// <summary>按朝外顺序组成岩块的各片石面。</summary>
    private static readonly int[] Triangles =
    [
        0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
        1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
        4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
    ];

    /// <summary>绕实际横轴翻动凸岩。先找着地点，再按世界光向区分岩层，最后在受光面嵌入断纹。</summary>
    /// <param name="l">本次独占的笔画。</param>
    /// <param name="p">中心与半径已投影，厚度方向给出地面来向，进度是滚过的弧度。</param>
    /// <param name="ink">石面由暗到亮的色阶。</param>
    internal static void Tumble(InkLines l, in InkPose p, in Pigment ink) =>
        StoneShell(l,p,ink,1,true,false,0);

    /// <summary>滚石以最低点支地，离体陨铁以飞行中心旋转。熔纹在同一处矿脉上升温，随石面翻到背后。</summary>
    internal static unsafe void StoneShell(InkLines l,in InkPose p,in Pigment ink,float alpha,bool grounded,
        bool behind,float heat)
    {
        if(alpha<=.01f)return;
        // 顶点仅在本次取样存在。沿行进方向和高度组成的平面旋转，横向保持不动。
        Vector3* turned = stackalloc Vector3[Hull.Length];
        Vector2* points = stackalloc Vector2[Hull.Length];
        Vector3 direction = p.Extrusion;
        float roll = Abs(p.Phase), sine = Sin(roll), cosine = Cos(roll), low = 0;
        for (int i = 0; i < Hull.Length; i++)
        {
            Vector3 v = Hull[i];
            float along = Vector3.Dot(direction, v);
            v += direction * (along * (cosine - 1) + v.z * sine);
            v.z = v.z * cosine - along * sine;
            turned[i] = v;
            low = Min(low, v.z);
        }
        float radius = p.X.magnitude;
        for (int i = 0; i < Hull.Length; i++)
        {
            Vector3 v = turned[i];
            if(grounded)v.z -= low + 1;
            points[i] = p.At + InkPose.Project(v) * radius;
        }

        // 每个面使用同一组局部坐标，裂纹和剖面不会在滚动时滑过石壳。
        for (int i = 0; i < Triangles.Length; i += 3)
        {
            int a = Triangles[i], b = Triangles[i + 1], c = Triangles[i + 2];
            Vector2 u = points[a], v = points[b], w = points[c];
            float area = Vector2.Dot(Vector2.Perpendicular(v - u), w - u);
            if (area <= 0) continue;
            Vector3 normal = Vector3.Cross(turned[b] - turned[a], turned[c] - turned[a]).normalized;
            float light = Vector3.Dot(normal, RockGrain.Light);
            string face = light > .78f ? ink.Fleck : light > .39f ? ink.Lit :
                light > -.04f ? ink.Mid : light > -.46f ? ink.Base : ink.Edge;
            l.Part((turned[a].y + turned[b].y + turned[c].y) * radius / 3);
            l.Face(u, v, w, face, alpha,behind);
            if (area < .013f) continue;
            if (RockGrain.Vein(Hull[a], Hull[b], Hull[c], u, v, w, -.14f, out var start, out var end))
            {
                l.Line(start, end, .12f * radius, ink.Edge, .89f*alpha,behind);
                l.Line(start + Vector2.up * (.055f * radius), end + Vector2.up * (.055f * radius),
                    .069f * radius, ink.Core, (.45f + light * .24f)*alpha,behind);
                if(heat>.01f)
                {
                    var joint=Vector2.Lerp(start,end,.37f+Noise(p.Seed,i+14)*.27f);
                    var fork=Vector2.Lerp(joint,w,.34f);
                    l.Line(start,joint,.11f*radius,"#fb5425",alpha*heat,behind);
                    l.Line(joint,end,.065f*radius,"#fff6b7",alpha*heat,behind);
                    l.Line(joint,fork,.053f*radius,"#ffbb48",alpha*heat,behind);
                    if(l.Detail>.35f)l.Spot(joint,radius*.086f,"#ffdc79",alpha*heat,behind,.63f);
                }
            }
            if (l.Detail < .27f || area < .07f) continue;
            float key = Noise(p.Seed, i);
            var chip = Vector2.Lerp(u, w, .18f + .33f * key);
            l.Face(chip, Vector2.Lerp(chip, v, .32f), Vector2.Lerp(chip, u, .58f), ink.Base, .54f*alpha,behind);
            if (light > .21f) l.Line(u, Vector2.Lerp(u, v, .43f), .079f, ink.Core, light * .67f*alpha,behind);
            if(!grounded&&area>.23f)
            {
                // 短裂纹和风化处使用石面的局部比例，转身时与石壳一起移动。
                var top=Vector2.Lerp(v,w,.41f+.21f*key);
                var cut=Vector2.Lerp(top,u,.32f);
                l.Line(u,v,.063f,ink.Edge,.69f*alpha,behind);
                l.Line(top,cut,.067f,ink.Base,.79f*alpha,behind);
                l.Line(cut,Vector2.Lerp(cut,v,.21f),.055f,ink.Edge,.81f*alpha,behind);
                if(area>.58f)
                {
                    var speck=Vector2.Lerp(cut,v,.53f);
                    l.Spot(speck,.057f*radius,ink.Edge,alpha*.64f,behind,.69f);
                    l.Spot(speck+Vector2.up*.064f*radius,.032f*radius,ink.Lit,alpha*.73f,behind);
                }
            }
        }
    }

    /// <summary>从受力点抛出有厚度的碎块。重块先落，落地后反弹一小段再回暗。</summary>
    /// <param name="l">本次独占的笔画。</param>
    /// <param name="p">地面触点、受力方向和起始高度投影。</param>
    /// <param name="ink">碎块材质。</param>
    internal static void Rubble(InkLines l, in InkPose p, in Pigment ink)
    {
        float growth = Expansion(p.Scale), fade = Saturate((1 - p.Phase) * 3.2f);
        int count = 5 + (int)(l.Detail * (5 + 16 * growth));
        Vector2 side = Vector2.Perpendicular(p.X.normalized);
        l.Spot(p.At, (.32f + p.Phase) * (1 + growth), ink.Mid, .5f * fade, true, .46f);
        for (int i = 0; i < count; i++)
        {
            float pace = Noise(p.Seed, i), bias = Noise(p.Seed + 17, i) - .5f;
            float t = p.Time - .04f * pace;
            if (t < 0) continue;
            bool heavy = i % 3 == 0;
            float up = (heavy ? 1.3f : 2.2f) + pace * (1 + growth);
            float height = p.Y.y * (.35f + .53f * pace) + .08f;
            const float gravity = 19f;
            float landing = (up + Sqrt(up * up + 2 * gravity * height)) / gravity;
            float air = Min(t, landing), hop = Clamp(t - landing, 0, .14f);
            float lift = Max(0, height + (up - gravity * .5f * air) * air) + 9.5f * hop * (.14f - hop);
            Vector2 velocity = p.X * (.42f + pace * 2.52f) + side * (bias * 4.9f);
            Vector2 floor = p.At + velocity * ((air + .37f * hop) * (1 + growth));
            float r = (heavy ? .21f : .1f) * (1 + growth) * (.74f + pace * .45f);
            Vector2 at = floor + Vector2.up * lift;
            Vector2 x = Ray(6.28f * bias + (air + hop) * (pace - .5f) * 23) * r;
            Vector2 y = Vector2.Perpendicular(x) * .72f;
            l.Spot(floor, r, ink.Edge, .48f * fade, true, .45f);
            l.Face(at - x, at + x, at - y, ink.Base, fade);
            l.Face(at - x, at + x, at + y, ink.Lit, fade);
            if (heavy) l.Line(at + y, at - x, .078f, ink.Core, fade);
        }
    }
}
