using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using Cultiway.Const;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>法相跟随本人的动作，但朝向锁在整阵的出手方向。</summary>
    internal void AppendFigures(List<SpatialVisualMeshInstance> output)
    {
        foreach (var group in groups)
        {
            if (group.FigureHeight <= 0 || world.Caster?.data == null) continue;
            ActorProjection.Append(output, ActorProjection.Read(world.Caster), PortraitCentre(group.Centre), group.FigureHeight,
                group.FigureTint, "source:figure", world.Caster.id, world.WorldAbility, world.Id, world.Caster,
                group.FigureFacesRight);
        }
    }

    /// <summary>裂隙、符片和浮石共用的顶点缓冲。</summary>
    private static readonly Vector2[] facet = new Vector2[4];

    /// <summary>按整阵画主体，只让正在准备和刚确认的出口局部发亮。</summary>
    private void DrawSource(PixelWorldCanvas c, Func<Vector3, Vector2> project, float unit, Group g,
        float now, float rise, float fade)
    {
        float age = (g.End < 0f ? now : g.End) - g.Begins;
        float a = rise * (1f - fade);
        float pulse = g.Pulse < 0f ? 0f : Clamp01(1f - (now - g.Pulse) * 4.6f);
        Ink ink = g.Colors;
        bool vertical = g.Source.Delivery is SpellDelivery.Drop or SpellDelivery.Overhead;
        switch (g.Source.Kind)
        {
            case SpellSourceKind.Array:
                Vector2 centre = vertical ? g.Body.center : project(g.Centre);
                float size = (vertical ? 2.2f * unit + g.Body.width * .52f : 2.8f * unit) * (g.Source.Expanded ? 1.35f : 1f);
                size *= .34f + .66f * rise;
                Vector3 foot = vertical ? (Vector3)g.Foot + Vector3.forward * g.Source.Height : g.Centre;
                world.Visuals.Shade.Shadow(foot, size / unit, size / unit * (vertical ? .62f : .22f), a * .61f);
                Seal(c, centre, size, vertical ? .41f : .88f, age, a, ink, pulse);
                break;
            case SpellSourceKind.Gate when g.Gates != null:
                for (int i = 0; i < g.Gates.Length; i++)
                {
                    world.Visuals.Shade.Shadow(g.Gates[i], .88f, .26f, a);
                    Rift(c, project(g.Gates[i]), unit, age, a, ink, false, i);
                }
                break;
            case SpellSourceKind.Core:
                Vector3 point = CorePosition(g, age);
                Vector2 core = project(point);
                world.Visuals.Shade.Shadow(point, rise, .55f * rise, a);
                for (int j = 7; j > 0; j--)
                {
                    Vector2 tail = project(CorePosition(g, Max(0f, age - j * .046f)));
                    float width = unit * (1f - j * .11f);
                    c.Disc(tail, width, width, ink.Face, .23f * a);
                    c.Bar(tail, project(CorePosition(g, Max(0f, age - (j - 1) * .046f))),
                        width * .17f, ink.Wisp, a * .6f);
                }
                Pearl(c, core, unit * (1.16f + pulse * .25f) * rise, age, a, ink);
                break;
            case SpellSourceKind.Avatar:
                Figure(g, age, a, pulse);
                break;
        }

        foreach (Beat beat in g.Beats)
        foreach (Outlet outlet in beat.Ports)
        {
            if (!outlet.Prepared) continue;
            float since = now - outlet.End;
            float after = outlet.Released ? Clamp01(1f - since / .34f) : 0f;
            if (outlet.End >= 0f && after <= 0f) continue;
            Vector2 p = project(outlet.Point);
            float live = outlet.End < 0f ? SmoothStep(0f, 1f, (now - outlet.Opened) * 4f) : after;
            if (g.MovingGateScale > 0f && !outlet.Vertical)
            {
                world.Visuals.Shade.Shadow(outlet.Point, .88f * g.MovingGateScale, .26f * g.MovingGateScale, a * live);
                Rift(c, p, unit * g.MovingGateScale, age, live * a, ink, false, outlet.Slot);
            }
            else if (g.Source.Kind == SpellSourceKind.Gate && outlet.Vertical)
            {
                world.Visuals.Shade.Shadow(outlet.Point, .88f, .53f, a * live);
                Rift(c, p, unit, age, live * a, ink, true, outlet.Slot);
            }
            if (g.Source.Kind == SpellSourceKind.Vein)
                Fault(c, p, unit, live * a, ink, outlet.Slot, after, since);
            float flash = Max(after, outlet.End < 0f ? outlet.Near * .46f : 0f);
            if (flash <= 0f) continue;
            c.Disc(p, unit * .76f * flash, unit * .68f * flash, ink.Ridge, a * .68f);
            c.Disc(p, unit * .37f * flash, unit * .37f * flash, ink.Flash, a);
            c.Bar(p - Vector2.right * unit * flash, p + Vector2.right * unit * flash, .75f, ink.Wisp, a * flash);
        }
    }

    /// <summary>沿椭圆取样，屏幕坐标向下为正。</summary>
    private static Vector2 Radial(float angle, float ratio = 1f) => new(Cos(angle), Sin(angle) * ratio);

    /// <summary>双尖切面。</summary>
    private static void Shard(PixelWorldCanvas c, Vector2 p, Vector2 arm, Vector2 cross, string color, float opacity)
    {
        facet[0] = p + arm;
        facet[1] = p + cross;
        facet[2] = p - arm;
        facet[3] = p - cross * .65f;
        c.Poly(color, opacity, facet);
    }

    /// <summary>临时阵图和常驻阵眼共用的八方铜盘。外沿固定，内层花瓣随供能旋转。</summary>
    private static void Seal(PixelWorldCanvas c, Vector2 p, float r, float ratio, float t, float a, Ink ink, float pulse)
    {
        const string bronze = "#a96836", gold = "#f3c568";
        float h = r * ratio;
        c.Disc(p, r * 1.11f, h * 1.11f, ink.Belly, a * .24f);
        c.Disc(p, r, h, "#221e32", a);
        c.Disc(p, r * .94f, h * .94f, bronze, a);
        c.Disc(p, r * .89f, h * .89f, ink.Deep, a);
        c.Disc(p, r * .63f, h * .63f, ink.Face, a);
        c.Disc(p, r * .58f, h * .58f, ink.Deep, a);
        float pen = Max(.55f, r * .024f);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * PI / 4;
            Vector2 axis = Radial(angle, ratio) * r;
            Vector2 tangent = Radial(angle + PI / 2, ratio) * r;
            // 三道阴阳爻各占一方。斜视时按投影缩短，远处不挤成一整圈。
            if (h > 12)
            {
                for (int row = 0; row < 3; row++)
                {
                    Vector2 mid = p + axis * (.7f + .075f * row);
                    Vector2 end = tangent * (.145f + .015f * row);
                    string tint = row == 1 ? ink.Wisp : gold;
                    if ((i & (1 << row)) == 0) c.Bar(mid - end, mid + end, pen, tint, a);
                    else
                    {
                        c.Bar(mid - end, mid - end * .26f, pen, tint, a);
                        c.Bar(mid + end * .26f, mid + end, pen, tint, a);
                    }
                }
            }
            Vector2 spoke = Radial(angle + PI / 8, ratio) * r;
            Vector2 rim = p + spoke * .94f;
            Shard(c, rim, spoke * .19f, tangent * .105f, bronze, a);
            Shard(c, rim, spoke * .135f, tangent * .07f, gold, a);
            Shard(c, rim, spoke * .084f, tangent * .041f, ink.Face, a);
            Vector2 v = Radial(angle + t * .32f, ratio) * r;
            Vector2 w = Radial(angle + t * .32f + PI / 2, ratio) * r;
            Vector2 bud = p + v * .34f;
            Shard(c, bud, v * .24f, w * .14f, ink.Face, a);
            Shard(c, bud + v * .06f, v * .17f, w * .073f, ink.Wisp, a * (.6f + pulse * .4f));
            c.Disc(rim, pen, pen, ink.Flash, a * pulse);
        }
        c.Disc(p, r * .24f, h * .24f, gold, a);
        c.Disc(p, r * .20f, h * .20f, ink.Deep, a);
        Crystal(c, p, r * (.16f + .04f * pulse), ratio, ink, a);
    }

    /// <summary>阵心、旗首和供能节点采用同样的晶面与迎光边。</summary>
    private static void Crystal(PixelWorldCanvas c, Vector2 p, float r, float ratio, Ink ink, float a)
    {
        Vector2 axis = Vector2.down * (r * ratio);
        Vector2 edge = Vector2.right * r * .68f;
        Shard(c, p, axis, edge, ink.Face, a);
        Shard(c, p - edge * .16f, axis * .81f, edge * .58f, ink.Ridge, a);
        Shard(c, p + axis * .2f, axis * .56f, edge * .27f, ink.Flash, a);
    }

    /// <summary>裂隙由两道不对称的碎面撕开，保留暗色纵深。</summary>
    private void Rift(PixelWorldCanvas c, Vector2 p, float u, float t, float a, Ink ink, bool overhead, int slot)
    {
        Vector2 axis = overhead ? Vector2.right : new Vector2((slot % 2 == 0 ? .27f : -.32f), 1f);
        Vector2 across = Vector2.Perpendicular(axis);
        Vector2 span = axis * (u * 2.08f);
        Vector2 width = across * (u * (.25f + .56f * a));
        Shard(c, p, span * 1.22f, width * 1.39f, ink.Deep, a);
        Shard(c, p, span * 1.28f, width * 1.74f, ink.Face, a * .32f);
        Shard(c, p, span * 1.11f, width * 1.23f, ink.Ridge, a);
        Shard(c, p, span, width, "#21142f", a);
        for (int j = 0; j < 3; j++)
        {
            Vector2 v = p + axis * u * (.17f * Sin(t * 2f + j));
            Shard(c, v, span * (.81f - j * .21f), width * (.67f - j * .16f),
                j == 1 ? ink.Belly : ink.Face, a * (.27f + .12f * Cos(t * 6f + j)));
        }
        for (int i = 0; i < 14; i++)
        {
            float h = i / 7f - .95f;
            float wave = Sin(t * 4f + i * 8.1f);
            float sign = i % 2 == 0 ? 1f : -1f;
            Vector2 edge = p + span * h + width * sign * (1.43f - Abs(h) + wave * .18f);
            Shard(c, edge, span * (.13f + .084f * wave), width * .145f, i % 3 == 0 ? ink.Flash : ink.Face, a);
            c.Disc(p + span * h * .71f + width * wave * .25f, .8f, .96f, ink.Wisp, a);
        }
    }

    /// <summary>地面暗岩先分开，熔亮的内缝和冲起的碎片随真实出手回落。</summary>
    private void Fault(PixelWorldCanvas c, Vector2 p, float u, float a, Ink ink, int slot, float kick, float age)
    {
        c.Disc(p, 1.68f * u, .49f * u, ink.Deep, a * .82f);
        for (int i = 0; i < 9; i++)
        {
            Vector2 ray = Radial(i * 2.4f + slot, .44f);
            Vector2 elbow = p + ray * u * .89f;
            Vector2 tip = elbow + (ray + Vector2.right * Sin(i * 7f)) * u * .82f;
            c.Bar(p, elbow, 2.4f, "#392531", a);
            c.Bar(elbow, tip, 1.34f, "#442736", a);
            c.Bar(p, elbow, 1.12f, ink.Ridge, a);
            c.Bar(elbow, tip, .52f, ink.Face, a);
            Vector2 lift = Vector2.down * u * (a * .37f + kick * Max(0f, age) * 22f) * (.74f + .35f * Sin(i));
            Vector2 rock = elbow + lift + ray * u * kick * Max(0f, age) * 5f;
            Shard(c, rock, new Vector2(1f, 3.5f), new Vector2(3.2f, -.62f), "#483035", a);
            c.Bar(rock - Vector2.up * 2f, rock + Vector2.right * 2f, .89f, ink.Face, a);
        }
        Shard(c, p, Vector2.right * u * 1.36f, Vector2.up * u * .26f, ink.Wisp, a);
        Shard(c, p, Vector2.up * u * (a + kick), Vector2.right * u * .36f, ink.Ridge, a);
    }

    /// <summary>灵核有连续偏移的内焰、亮面与两道倾斜的卫星轨迹。</summary>
    private void Pearl(PixelWorldCanvas c, Vector2 p, float r, float t, float a, Ink ink)
    {
        c.Disc(p, r * 1.38f, r * 1.38f, ink.Face, a * .26f);
        c.Disc(p, r, r, ink.Deep, a);
        c.Disc(p - Vector2.up * .12f * r, .85f * r, .82f * r, ink.Face, a);
        c.Disc(p, .64f * r, .64f * r, ink.Ridge, a);
        Shard(c, p, Vector2.up * r * .86f, Vector2.right * r * .52f, ink.Flash, a);
        for (int i = 0; i < 32; i++)
        {
            float angle = t * 3.6f + i * PI / 16f;
            Vector2 v = Radial(angle, .42f);
            Vector2 w = Radial(angle + PI / 16f, .42f);
            float slope = i < 16 ? .52f : -.52f;
            v.y += slope * v.x;
            w.y += slope * w.x;
            c.Bar(p + v * r * 1.55f, p + w * r * 1.55f, .86f, ink.Wisp, a);
            if (i % 8 == 0) c.Disc(p + v * r * 1.55f, 1.9f, 1.9f, ink.Flash, a);
        }
    }

    /// <summary>人物原帧用原版一比一的高度投影。把它压到法衣已经投影的胸前，不能再高出一截。</summary>
    private static Vector3 PortraitCentre(Vector3 centre) =>
        new(centre.x, centre.y, centre.z * WorldSpellBrush.HeightProjection);

    /// <summary>原身在心口结成小像。法衣和施法的手用本阵真实的掌心、身高、前伸方向和出手时刻。</summary>
    private void Figure(Group g, float age, float alpha, float pulse)
    {
        Vector3 centre = g.Centre;
        float size = (g.Source.Expanded ? 1.35f : 1f) * (.69f + alpha * .31f);
        Vector3 palm = Palm(g, age);
        var pose = new InkPose(InkPose.Project(centre), g.Aim.Forward, Vector2.Perpendicular(g.Aim.Forward),
            age, pulse, size, g.FigureFacesRight ? 1 : -1, actionAge: g.Pulse < 0 ? -1 : age - (g.Pulse - g.Begins),
            ground: centre.y, working: alpha, section: InkPose.Project(palm) - InkPose.Project(centre));
        if (!world.Visuals.Paint(Brushwork.Incarnation, pose, g.Colors.Pigment, size * 5.4f)) return;
        world.Visuals.Shade.Shadow(centre, size * 1.94f, size * .72f, alpha * .78f);
        float height = size * 1.29f;
        if (world.Local != null)
            world.Models.Figure(PortraitCentre(centre), height, g.FigureFacesRight, g.Colors.Flash, alpha);
        else
        {
            g.FigureHeight = height;
            ColorUtility.TryParseHtmlString(g.Colors.Flash, out g.FigureTint);
            g.FigureTint.a = alpha;
        }
    }
}
