using Cultiway.Content.Components;
using Cultiway.Core.Libraries;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.CultivationInk;

namespace Cultiway.Content.Visuals;

/// <summary>突破者身边只留收束、点印和散开的星火。主形由常驻和地点各自承接。</summary>
internal static class BreakthroughDrawing
{
    /// <summary>各体系复用同一笔法。脚下按境界收印，头顶用本体系的纹样回应。</summary>
    internal static void Draw(MapSpriteEffects ground, WorldEffectBatch drawing, Vector2 foot, float scale, BaseCultisysAsset system,
        in CultivationBreakthroughCue cue, float t, long owner, float rise)
    {
        float fade = Rise(t, 0, .12f) * (1 - Rise(t, .62f, 1));
        if (fade <= 0) return;
        var profile = CultivationVisualProfile.For(system);
        var style = BreakthroughVisualManager.Instance.GetXianDefinition(system, cue.Level);
        int tier = CultivationVisualProfile.Tier(system, cue.Level);
        float span = Mathf.Clamp((style?.Radius ?? (3.2f + .57f * tier)) * scale, .8f, 2.1f);
        float gather = Rise(t, 0, .28f), split = Rise(t, .27f, .85f);
        var color = WithAlpha(style?.PrimaryColor ?? profile.Primary, fade);
        var light = WithAlpha(style?.SecondaryColor ?? profile.Highlight, fade);
        ground.Stamp(RealmSeal(tier), foot, span * (1.22f - .63f * gather + .24f * split),
            WithAlpha(color, fade * .56f));
        var pivot = new Vector3(foot.x, foot.y - rise, rise);
        float height = scale * 6 + .49f + .53f * gather + split;
        var crown = pivot + Vector3.forward * height;
        drawing.Stamp(profile.Emblem, crown, .34f + .4f * Mathf.Sin(t * Mathf.PI), light, owner);
        float turn = PixelMotion.Noise(cue.Seed, 0) * 6.28f + t * 4;
        for (int i = 0; i < 3; i++)
        {
            float angle = turn + i * 2.094395f;
            Vector2 spark = Orbit(angle, span * (.72f - .58f * gather + .63f * split), .54f);
            float lift = (gather - split * .37f) * height;
            drawing.Stamp(Star, pivot + (Vector3)spark + Vector3.forward * lift, .32f, i == 1 ? light : color, owner, angle * Mathf.Rad2Deg);
        }
    }

    /// <summary>把局部时段映射到平滑的零到一。</summary>
    internal static float Rise(float time, float start, float end) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

    /// <summary>只替换本次落笔的透明度。</summary>
    internal static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
}
