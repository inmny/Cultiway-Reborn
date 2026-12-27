using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content;

internal sealed partial class Concord
{
    /// <summary>每个可见活动只占一幅画。远景和未聚焦世界保留逻辑，不分配图层。</summary>
    private PixelWorldCanvas Art;
    internal static void Draw()
    {
        foreach (var plan in live) plan.Paint();
    }

    /// <summary>连线接到本人脚下。每次供能让亮芯向阵心行进，外围缺口表示尚未完成的部分。</summary>
    private void Paint()
    {
        if (finished || !Present(leader) || (space == null ? !leader.is_visible || !MapBox.isRenderGameplay() :
            ModClass.I.SubWorldManager.FocusedInstanceId != space.InstanceId))
        {
            Art?.Hide();
            return;
        }
        var root = space == null ? PixelWorldCast.WorldEffectRoot(World.world) :
            ModClass.I.SubWorldManager.EffectOrigin(space.InstanceId);
        var ink = Art ??= new PixelWorldCanvas(root, "合阵", RenderSortingLayerNames.EffectsTop_5, 1, 288, 288, 12);
        ink.Place(anchor, false);
        ink.Clear();
        bool gold = model == null;
        string deep = gold ? "#803F20" : "#302875", edge = gold ? "#FFB545" : "#6EDBFF", core = gold ? "#FFF6B8" : "#E1FFFB";
        Vector2 Pin(Actor a)
        {
            Vector2 v = Foot(a) - anchor;
            return new Vector2(144 + 12 * v.x, 144 - 12 * v.y);
        }
        float t = (float)Now;
        var hub = Pin(leader);
        int n = 0;
        foreach (var member in team)
        {
            if (!Present(member)) continue;
            Vector2 end = Pin(member);
            if (member != leader)
            {
                var offset = (end - hub).normalized * 9;
                var left = gold && n > 0 && Present(team[n - 1]) ? Pin(team[n - 1]) : hub;
                ink.Bar(left + offset, end - offset, 1.15f, deep, .8f);
                ink.Bar(left + offset, end - offset, .56f, edge, .9f);
                Vector2 wave = Vector2.Lerp(end - offset, left + offset, Repeat(t * 1.56f + n * .16f, 1));
                ink.Disc(wave, 1.8f, 1.45f, core, .98f);
            }
            float r = member == leader ? 15 + beat : 10;
            for (int j = 0; j < 36; j++)
            {
                float phase = j * PI / 18 + (gold ? .26f : .75f) * t;
                Vector2 U(float at, float radius) => new(Cos(at) * radius, Sin(at) * radius * .54f);
                Vector2 point = end + U(phase, r);
                ink.Bar(point, end + U(phase + .18f, r), 1.2f, deep, .85f);
                if (j % 6 < 5) ink.Bar(point, end + U(phase + .17f, r), .71f, j % 6 == 0 ? core : edge);
                if (j % 6 == 0)
                {
                    ink.Triangle(point + U(phase + PI * .5f, 2), point - U(phase + PI * .5f, 2), end + U(phase, r + 4), core, .96f);
                    float lift = Repeat(t * 16 + j + n * 3, 18);
                    ink.Disc(point - Vector2.up * lift, .84f, 1.36f, edge, 1 - lift / 19);
                }
            }
            n++;
        }
        ink.Publish();
    }
}
