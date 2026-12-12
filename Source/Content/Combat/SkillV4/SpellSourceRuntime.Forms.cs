using System;
using Cultiway.Const;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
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
                Seal(c, centre, size * (.34f + .66f * rise), vertical ? .41f : .88f, age, a, ink, pulse);
                break;
            case SpellSourceKind.Gate when g.Gates != null:
                for (int i = 0; i < g.Gates.Length; i++)
                    Rift(c, project(g.Gates[i]), unit, age, a, ink, false, i);
                break;
            case SpellSourceKind.Core:
                Vector2 core = project(CorePosition(g, age));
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
                Figure(c, project, g, unit, age, a, pulse);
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
            if (g.Source.Kind == SpellSourceKind.Gate && vertical)
                Rift(c, p, unit, age, live * a, ink, vertical, outlet.Slot);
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

    /// <summary>内层星纹和外层刻度反向转动，发力时沿着六个阵眼透光。</summary>
    private static void Seal(PixelWorldCanvas c, Vector2 p, float r, float ratio, float t, float a, Ink ink, float pulse)
    {
        c.Disc(p, r, r * ratio, ink.Deep, a * .79f);
        c.Disc(p, r * .84f, r * ratio * .84f, ink.Belly, a * .89f);
        c.Disc(p, r * .56f, r * ratio * .56f, ink.Deep, a * .67f);
        for (int i = 0; i < 48; i++)
        {
            float angle = i * PI / 24f - t * .48f;
            Vector2 v = Radial(angle, ratio) * r;
            Vector2 w = Radial(angle + PI / 24f, ratio) * r;
            c.Bar(p + v, p + w, 1.08f, ink.Ridge, a);
            c.Bar(p + v * .75f, p + w * .75f, .64f, ink.Wisp, a);
            if (i % 4 != 0) c.Bar(p + v * .85f, p + v * .94f, .64f, ink.Ridge, a * .84f);
            else Shard(c, p + v * .94f, v * .17f, (w - v) * .53f, ink.Flash, a);
        }
        for (int i = 0; i < 6; i++)
        {
            float angle = t * .78f + i * PI / 3f;
            Vector2 v = Radial(angle, ratio) * r * .71f;
            Vector2 w = Radial(angle + PI * 2f / 3f, ratio) * r * .71f;
            c.Bar(p + v, p + w, .9f, ink.Ridge, a);
            c.Bar(p + v * .81f, p + w * .81f, .57f, ink.Flash, a * .8f);
            c.Disc(p + v, r * .085f, r * ratio * .085f, ink.Face, a);
            c.Disc(p + v, r * .044f, r * ratio * .044f, ink.Flash, a);
        }
        c.Disc(p, r * (.14f + pulse * .13f), r * ratio * (.14f + pulse * .13f), ink.Ridge, a);
        Shard(c, p, Vector2.up * r * .29f * ratio, Vector2.right * r * .11f, ink.Flash, a);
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

    /// <summary>放大本人的原版整身帧，光轮、前臂和掌心在同一个投影坐标系中展开。</summary>
    private void Figure(PixelWorldCanvas c, Func<Vector3, Vector2> project, Group g, float unit, float t, float a, float pulse)
    {
        Vector3 centre = g.Centre;
        float figureHeight = (g.Source.Expanded ? 1.35f : 1f) * (4.2f + a * 1.8f);
        if (world.Local != null)
        {
            world.Models.Figure(centre, figureHeight, g.FigureFacesRight, g.Colors.Wisp, a);
        }
        else
        {
            var frames = world.Caster.animation_container?.idle?.frames;
            if (frames == null || frames.Length == 0) return;
            if (g.Figure == null)
            {
                var node = new GameObject("法相");
                node.transform.SetParent(world.VisualRoot, false);
                g.Figure = node.AddComponent<SpriteRenderer>();
                g.Figure.sortingLayerName = RenderSortingLayerNames.EffectsTop_5;
                g.Figure.sortingOrder = 8;
                var actor = world.Caster;
                Sprite sprite = frames[0];
                // 角色可能尚未进入原版可见列表。按本人的头型和肤色取整帧，避免读到未填充的头部缓存。
                if (actor.hasColoredSprite() && actor.kingdom != null)
                    sprite = DynamicActorSpriteCreatorUI.getUnitSpriteForUI(actor, sprite) ?? sprite;
                g.Figure.sprite = sprite;
                g.Figure.flipX = g.FigureFacesRight;
            }
            var renderer = g.Figure;
            float scale = figureHeight / Max(.01f, renderer.sprite.bounds.size.y);
            renderer.transform.localScale = Vector3.one * scale;
            // SpriteRenderer 围绕原图支点翻转，非居中帧的偏移也要同步镜像。
            Vector3 offset = renderer.sprite.bounds.center;
            if (renderer.flipX) offset.x = -offset.x;
            renderer.transform.localPosition = new Vector3(centre.x, centre.y + centre.z * WorldSpellBrush.HeightProjection, 0f) - offset * scale;
            ColorUtility.TryParseHtmlString(g.Colors.Wisp, out Color color);
            color.a = a * .93f;
            renderer.color = color;
        }
        Vector2 p = project(centre);
        Vector2 head = p - Vector2.up * unit * 1.28f;
        float halo = (g.Source.Expanded ? 3.4f : 2.68f) * unit;
        for (int i = 0; i < 32; i++)
        {
            float angle = t * .29f + i * PI / 16f;
            Vector2 ray = Radial(angle);
            c.Bar(head + ray * halo, head + Radial(angle + PI / 16f) * halo, 1.1f, g.Colors.Ridge, a * .8f);
            Shard(c, head + ray * halo * 1.07f, ray * halo * (i % 4 == 0 ? .34f : .12f),
                Vector2.Perpendicular(ray) * 2f, i % 4 == 0 ? g.Colors.Wisp : g.Colors.Face, a * .88f);
        }
        // 冠冕和浮肩沿人物的显化比例展开，头部中央保留原版脸部。
        float span = figureHeight * unit / 6f;
        Ink ink = g.Colors;
        Vector2 brow = p - Vector2.up * span * 1.51f;
        c.Bar(brow - Vector2.right * span * .94f, brow + Vector2.right * span * .94f, .12f * span, ink.Deep, a);
        c.Bar(brow - Vector2.right * span * .86f, brow + Vector2.right * span * .86f, .056f * span, ink.Wisp, a);
        for (int i = -2; i <= 2; i++)
        {
            float height = (1.08f - .18f * Abs(i) + .07f * Sin(t * 4f + i)) * span;
            Vector2 arm = new Vector2(i * .09f * span, -height * .58f);
            Vector2 crown = brow + Vector2.right * (i * span * .38f) + arm * .74f;
            Shard(c, crown, arm, Vector2.right * span * .37f, ink.Deep, a);
            Shard(c, crown, arm * .89f, Vector2.right * span * .26f, ink.Ridge, a);
            Shard(c, crown, arm * .65f, Vector2.right * span * .13f, ink.Wisp, a);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            for (int j = 0; j < 3; j++)
            {
                Vector2 tip = new Vector2(side * (.81f - .12f * j), -.28f) * span;
                Vector2 plate = p + new Vector2(side * 1.44f, .17f + .35f * j) * span;
                Shard(c, plate, tip, Vector2.up * .36f * span, ink.Deep, a);
                Shard(c, plate, tip * .92f, Vector2.up * .22f * span, ink.Face, a);
                c.Bar(plate - Vector2.up * span * .19f, plate + tip, 1.24f, ink.Wisp, a);
            }
        }
        Vector2 palm = project(Palm(g, t));
        c.Bar(p + Vector2.up * unit * .31f, palm, .31f * unit, g.Colors.Face, a * .78f);
        c.Bar(p, palm, .11f * unit, g.Colors.Ridge, a);
        Pearl(c, palm, unit * (.54f + .18f * pulse), t, a, g.Colors);
    }
}
