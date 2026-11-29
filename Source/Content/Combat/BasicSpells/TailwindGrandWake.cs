using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>顺风巨相从真正接风的人脚下翻出长尾，分开绘制贴地扫痕和抬升的风带。</summary>
internal sealed partial class TailwindCast
{
    /// <summary>风脊完全散开和收尽所需的世界秒数。</summary>
    private const float GrandWakeTime = 1.64f;

    /// <summary>两层共用的画布尺寸和每格像素数。</summary>
    private const int GrandSize = 480, GrandDensity = 8;

    /// <summary>暗蓝风槽、风脊受光面和飞散的薄片。</summary>
    private const string GroundShadow = "#304F4C", GroundGleam = "#BEE8CB", CrestLight = "#FFF4BD";

    /// <summary>贴地扫痕和高处翻卷，以及确认疾行时固定的脚点与来向。</summary>
    private PixelWorldCanvas grandGround, grandWake;
    private Vector2 grandOrigin, grandForward;
    private bool grandFixed;

    /// <summary>准备前后两层；没有真正递出疾行时两层均不显示。</summary>
    private void CreateGrandWake()
    {
        grandGround = Own(new PixelWorldCanvas(Root, "顺风 · 地上风槽", RenderSortingLayerNames.Objects_4, -70,
            GrandSize, GrandSize, GrandDensity));
        grandWake = Own(new PixelWorldCanvas(Root, "顺风 · 升卷风脊", RenderSortingLayerNames.EffectsTop_5, 2,
            GrandSize, GrandSize, GrandDensity));
    }

    /// <summary>由脚点沿来向翻出两道风翼，各片风褶随后分离回落。</summary>
    /// <param name="after">疾行确认后经过的世界秒数。</param>
    private void DrawGrandWake(float after)
    {
        if (!grandFixed)
        {
            grandFixed = true;
            grandOrigin = recipient.current_position;
            grandForward = recipient == Source ? Vector2.zero : (grandOrigin - (Vector2)Source.current_position).normalized;
            if (grandForward == Vector2.zero)
                grandForward = time - stepAt < StepMemory ? stepDirection : Vector2.right * windFacing;
            grandGround.Place(grandOrigin, false);
            grandWake.Place(grandOrigin, false);
            Report("顺风风脊翻开", grandOrigin, time, grandForward, recipient.id, kind: EffectEventKind.Active);
        }

        grandGround.Clear();
        grandWake.Clear();
        float span = appearance.At(after, appearance.Seconds);
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.95f, GrandWakeTime, after));
        DrawGrandWing(after, span, fade, -1f);
        DrawGrandWing(after, span, fade, 1f);
        grandGround.Publish();
        grandWake.Publish();
    }

    /// <summary>暗纹停在地面，两翼的峰从不同高度翻下，短片沿各自的来路拆开。</summary>
    /// <param name="after">疾行确认后经过的世界秒数。</param>
    /// <param name="span">当前生长倍率。</param>
    /// <param name="fade">当前余势的可见比例。</param>
    /// <param name="wing">脚点左翼或右翼。</param>
    private void DrawGrandWing(float after, float span, float fade, float wing)
    {
        Vector2 side = new(-grandForward.y, grandForward.x);
        Vector2 start = Vector2.one * (GrandSize * .5f);
        Vector2 At(float along, float across, float height = 0f)
        {
            Vector2 ground = grandForward * along + side * (across * wing);
            return start + new Vector2(ground.x, -ground.y - height) * GrandDensity;
        }

        float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .24f, after));
        float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.10f, .63f, after));
        float extent = Mathf.Min(2.35f * span, 17.5f) * Mathf.Lerp(.22f, 1f, open);
        float width = extent * (wing < 0f ? .57f : .68f);
        float crest = Mathf.Min(1.05f * span, 8.3f) * open;
        float fall = Mathf.InverseLerp(.78f, GrandWakeTime, after);
        float flare = extent * .91f * gather;
        grandGround.Poly(GroundShadow, fade * .73f, At(flare, width * .14f), At(extent * .10f, width * .08f),
            At(-extent * .46f, width * .40f), At(-extent, width), At(-extent * .77f, width * .48f),
            At(-extent * .35f, width * .13f), At(extent * .08f, -.10f));
        grandGround.Poly(GroundGleam, fade * .65f, At(flare, width * .14f), At(extent * .10f, width * .12f),
            At(-extent * .37f, width * .34f), At(-extent * .83f, width * .75f),
            At(-extent * .45f, width * .28f), At(extent * .03f, width * .09f));

        for (int ripple = 0; ripple < 5; ripple++)
        {
            float distance = (.13f + ripple * .14f) * extent;
            float arc = (.14f + ripple * .13f) * width;
            float pulse = Mathf.InverseLerp(.14f, .31f, after - ripple * .06f);
            grandGround.Bar(At(-distance, arc), At(-distance - extent * .10f, arc + width * .11f),
                1.4f + pulse * 1.2f, GroundGleam, fade * pulse * .68f);
        }

        // 接风后的前梢沿受术方向压过草场，再把高处褶子折回脚点。
        float roll = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.27f, .69f, after));
        if (roll > 0f)
        {
            float run = flare * roll;
            float rise = crest * roll * (1f - .82f * fall);
            float sideDrift = width * (.21f + .18f * roll);
            float strength = fade * roll;
            Vector2 root = At(-extent * .12f, width * .12f, rise * .16f);
            Vector2 crown = At(run * .65f, sideDrift, rise * .85f);
            Vector2 outlet = At(run, width * .14f, rise * .27f);
            Ribbon(grandWake, root, crown, outlet, Mathf.Lerp(2.4f, 13f, roll) * (1f - .64f * fall),
                strength, 1f - fall);
            grandWake.Bar(Vector2.Lerp(crown, outlet, .53f), Vector2.Lerp(crown, outlet, .88f),
                2.6f, CrestLight, strength * (1f - fall));

            Vector2 lowRoot = At(run * .43f, sideDrift * .54f, rise * .25f);
            Vector2 lowFold = At(run * .79f, sideDrift * 1.22f, rise * .53f);
            Vector2 lowTip = At(run * 1.04f, sideDrift * .83f, rise * .08f);
            Ribbon(grandWake, lowRoot, lowFold, lowTip, 6.5f * (1f - .68f * fall),
                strength * .82f, 1f - fall);
        }

        for (int fold = 0; fold < 4; fold++)
        {
            float age = after - fold * .065f - (wing > 0f ? .045f : 0f);
            if (age <= 0f) continue;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .44f));
            float travel = (.38f + .16f * fold) * extent * progress;
            float sweep = (.29f + .18f * fold) * width * progress;
            float lift = crest * (.76f + .11f * fold) * progress * (1f - .82f * fall);
            float shade = fade * progress * (1f - fold * .10f);
            Vector2 tail = At(-travel - extent * .27f, sweep + width * .26f, lift * .17f);
            Vector2 bend = At(-travel * .75f, sweep, lift);
            Vector2 tip = At(flare * .68f - travel * .17f, sweep * .26f, lift * .32f);
            Ribbon(grandWake, tail, bend, tip, Mathf.Lerp(2.4f, 15f - fold * 1.4f, open) * (1f - .68f * fall),
                shade, 1f - fall);
            grandWake.Bar(Vector2.Lerp(tail, bend, .66f), Vector2.Lerp(bend, tip, .51f),
                2.6f, CrestLight, shade * (1f - fall) * .82f);
            if (fold > 0 && age > .36f)
            {
                Vector2 fragment = At(-travel - extent * (.25f + .12f * fall), sweep + width * .31f, lift * .40f);
                Vector2 chip = At(-travel - extent * .18f, sweep + width * .28f, lift * .48f);
                grandWake.Bar(fragment, chip, 2.2f, CrestLight, shade * fall);
            }
        }
    }
}
