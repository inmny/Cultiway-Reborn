using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpiritGuardCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SpiritGuardDrawing
{
    /// <summary>巨相画布的像素密度及边长。</summary>
    private const int GrandDensity = 8, GrandSize = 160;

    /// <summary>罡城以人物脚点为根，后半墙与前半墙分层。</summary>
    private PixelWorldCanvas grandBack, grandFront;

    /// <summary>将远墙放到人物身后，近墙压在脚前。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        grandBack = new PixelWorldCanvas(root, "护身罡 · 远墙", RenderSortingLayerNames.Objects_4, -63,
            GrandSize, GrandSize, GrandDensity);
        grandFront = new PixelWorldCanvas(root, "护身罡 · 近墙", RenderSortingLayerNames.EffectsTop_5, 0,
            GrandSize, GrandSize, GrandDensity);
    }

    /// <summary>从脚下铺出地基、折面与冠缘。受击波从实际来向穿过墙片。</summary>
    /// <param name="age">从施放起经过的世界秒数。</param>
    private void DrawGrand(float age)
    {
        Vector2 centre = (Vector2)picture.Foot + Vector2.up * picture.Foot.z;
        grandBack.Place(centre, false);
        grandFront.Place(centre, false);
        grandBack.Clear();
        grandFront.Clear();

        float growthAge = picture.BrokenAt >= 0f ? picture.BrokenAt : age;
        float expansion = Mathf.Clamp(grandAppearance.At(growthAge, grandAppearance.Seconds), 1f, 10f);
        // 罡甲只替穿戴者受击。巨相沿本人的肩背分层，不能把旁人也画在庇护里。
        float growth = Mathf.Sqrt(expansion - 1);
        float radius = (1.03f + .64f * growth) * GrandDensity;
        float height = (1.24f + .53f * growth) * GrandDensity;
        float closing = Mathf.InverseLerp(Duration, Duration + SettleTime, age);
        float rise = Mathf.SmoothStep(.1f, 1f, Mathf.Clamp01(growthAge / .32f));
        float breaking = picture.BrokenAt < 0f ? 0f : Mathf.Clamp01((age - picture.BrokenAt) / ShatterTime);
        float charge = Mathf.Clamp01(picture.Remaining / picture.Capacity);
        float fade = (1f - breaking) * (1f - closing) * Mathf.InverseLerp(1f, 2f, expansion);
        int panels = picture.Frontal ? 6 : 15;
        float sweep = picture.Frontal ? 2f * FrontHalfAngle : 2f * Mathf.PI;
        float start = picture.Frontal ? (picture.Facing.x > 0f ? 0f : Mathf.PI) - FrontHalfAngle : 0f;
        for (int index = 0; index < panels; index++)
        {
            float angle = start + (index + .5f) * sweep / panels;
            float span = .5f * sweep / panels * Mathf.Lerp(.81f, .29f, breaking);
            float side = Mathf.Sin(angle);
            Vector2 normal = new(Mathf.Cos(angle), side);
            PixelWorldCanvas layer = side > 0f ? grandFront : grandBack;
            float ray = 0f;
            foreach (GuardHit hit in hits)
            {
                float travel = Mathf.Clamp01((age - hit.Time) / HitTime);
                float distance = 1f - Vector2.Dot(hit.Outward, new Vector2(normal.x, -normal.y));
                ray = Mathf.Max(ray, (1f - travel) * (1f - Mathf.Clamp01(4f * Mathf.Abs(distance - 1.6f * travel))));
            }
            float seat = radius * (1f - .28f * closing) * (1f + .33f * breaking);
            float tall = height * rise * (.83f + .17f * Mathf.Cos(age * 6.39f + angle * 3)) * (1f - .86f * closing) * (1f - .28f * breaking) *
                (index % 2 == 0 ? 1f : .80f) * (side > 0f ? .68f : 1f);
            Vector2 drift = normal * (breaking * radius * .15f) + Vector2.down * (height * .24f * breaking);
            Vector2 left = GrandPoint(angle - span, seat) + drift;
            Vector2 right = GrandPoint(angle + span, seat) + drift;
            Vector2 shoulderLeft = GrandPoint(angle - span * .74f, seat * .86f) + drift - Vector2.up * tall * .70f;
            Vector2 shoulderRight = GrandPoint(angle + span * .74f, seat * .86f) + drift - Vector2.up * tall * .70f;
            Vector2 crest = GrandPoint(angle, seat * .72f) + drift - Vector2.up * tall;
            Vector2 inner = GrandPoint(angle, seat * .76f) + drift;

            layer.Bind(WorldPlane.Upright(picture.Foot.y - side * seat / GrandDensity), 12);
            layer.Poly(Dark, fade * .48f, left, right, inner);
            layer.Poly(Face, fade * Mathf.Lerp(.16f + .22f * charge, .69f, ray),
                left, shoulderLeft, crest, shoulderRight, right);
            layer.Poly(BackFace, fade * (.33f + .34f * ray), left, shoulderLeft, crest, inner);
            float line = Mathf.Lerp(.48f, .93f, rise);
            layer.Bar(left, right, line, Rim, fade * .9f);
            layer.Bar(left, shoulderLeft, line, Rim, fade * .83f);
            layer.Bar(shoulderLeft, crest, line, Edge, fade * (.69f + .26f * ray));
            layer.Bar(crest, shoulderRight, line, Edge, fade * (.49f + .48f * ray));
            layer.Bar(Vector2.Lerp(left, shoulderLeft, .55f), Vector2.Lerp(right, shoulderRight, .55f),
                line * .62f, ray > .23f ? FlashEdge : Rim, fade * (.50f + .5f * ray));
        }
        grandBack.Publish();
        grandFront.Publish();
    }

    /// <summary>把接地圆环的采样点投影到巨相画布。</summary>
    /// <param name="angle">围绕施术者的角度。</param>
    /// <param name="radius">以像素量出的半径。</param>
    private static Vector2 GrandPoint(float angle, float radius) => new(GrandSize / 2f + Mathf.Cos(angle) * radius,
        GrandSize / 2f + Mathf.Sin(angle) * radius);
}
