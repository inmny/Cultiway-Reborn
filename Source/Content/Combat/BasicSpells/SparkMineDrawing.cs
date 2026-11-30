using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SparkMineCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>鸣珠的悬光、地圈和余电，独立于结算与施放路线。</summary>
internal sealed partial class SparkMineDrawing : IDisposable
{
    /// <summary>每格十二像素，空中电珠沿用固定大小的画布。</summary>
    private const int Density = 12, CanvasSize = 36;

    /// <summary>放电的主闪结束后，只留断开的冷色短痕。</summary>
    private const float FlashFor = .052f;

    /// <summary>电珠与贴地电纹的暗边、本色、亮面和亮芯。</summary>
    private const string Ink = "#171D43", Blue = "#3154AC", Cyan = "#67CEFA",
        Pale = "#AFEFFF", White = "#F4FDFF";

    /// <summary>空中电珠画布的像素中心。</summary>
    private static readonly Vector2 Origin = Vector2.one * (CanvasSize * .5f);

    /// <summary>地面画布按实际电圈留边后的尺寸与像素中心。</summary>
    private int groundSize;
    private Vector2 groundOrigin;

    /// <summary>人物脚下的投影及电纹，以及人物前方的离地电珠。</summary>
    private PixelWorldCanvas ground, air;

    /// <summary>同一次施放的散开方向保持连续。</summary>
    private readonly int Seed;
    private readonly float pulseRadius;
    private readonly SpellAppearance appearance;
    private float time, age;
    private float DischargeDrawingTime => appearance.Target > 1f ? .34f : FadeFor;

    /// <summary>把实际地面和离地珠心交给分开的画层。</summary>
    internal SparkMineDrawing(Transform root, int seed, float radius, SpellAppearance appearance)
    {
        Seed = unchecked(seed * 127);
        pulseRadius = radius;
        this.appearance = appearance;
        groundSize = 2 * (CeilToInt(pulseRadius * Density) + 3);
        groundOrigin = Vector2.one * (groundSize * .5f);
        ground = new PixelWorldCanvas(root, "鸣珠 · 地面", RenderSortingLayerNames.Objects_4, -108,
            groundSize, groundSize, Density);
        if (appearance.Target > 1f)
            CreateGrandDrawing(root);
        else
            air = new PixelWorldCanvas(root, "鸣珠 · 电珠", RenderSortingLayerNames.EffectsTop_5, 1,
                CanvasSize, CanvasSize, Density);
    }

    /// <summary>在不改变地图落点的情况下轻浮并收紧珠心。</summary>
    /// <param name="charge">聚电进度。</param>
    internal static float HoverHeight(float charge) => .88f + .10f * Sin(charge * PI) - .04f * charge;

    /// <summary>聚电时分画预警与悬球，真正放电之后才画接地电纹。</summary>
    internal void Draw(Vector3 point, float time, float age, float width = 1f, float height = 1f)
    {
        this.time = time;
        this.age = age;
        Vector2 centre = point;
        ground.Place(centre, false);
        ground.SetWorldScale(width);
        air.SetWorldScale(width, height);
        if (appearance.Target > 1f)
        {
            air.Place(centre + Vector2.up * (point.z + GrandLift), false);
            DrawGrand();
            return;
        }

        ground.Clear();
        air.Clear();
        if (age < 0f)
        {
            float charge = Clamp01(time / ChargeFor);
            DrawRim(charge, false);
            ground.Disc(groundOrigin, 5.5f, 2.4f, Ink, Lerp(.42f, .66f, charge));
            ground.Disc(groundOrigin, 3.5f, 1.35f, Ink, .53f);
            air.Place(centre + Vector2.up * (point.z + HoverHeight(charge)), false);
            DrawOrb(charge);
        }
        else
        {
            air.Place(centre + Vector2.up * HoverHeight(1f), false);
            if (age < FadeFor) DrawDischarge(age);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>以实际伤害半径画分段边缘。聚电时只用压低的颜色标记范围。</summary>
    /// <param name="progress">当前阶段的进度。</param>
    /// <param name="flashing">是否已经接地放电。</param>
    private void DrawRim(float progress, bool flashing)
    {
        float radius = pulseRadius * Density;
        float phase = PixelMotion.Noise(Seed, 1);
        ground.SpellInk(PixelSpellInk.SparkRim,
            new Rect(groundOrigin - Vector2.one * radius, Vector2.one * (radius * 2f)),
            new Vector4(groundOrigin.x, groundOrigin.y, radius, phase),
            new Vector4(progress, flashing ? 1f : 0f, groundSize));
    }

    /// <summary>用暗缘托住偏心亮块，周围的细火花分批收进珠心。</summary>
    /// <param name="charge">聚电进度。</param>
    private void DrawOrb(float charge)
    {
        float turn = charge * (6f + 6f * charge);
        float radius = Lerp(3.9f, 5.4f, charge) + .47f * Sin(turn);
        for (int index = 0; index < 7; index++)
        {
            float step = Repeat(charge * (1f + .65f * charge) + index / 7f, 1f);
            float angle = index * (2f * PI / 7f) + .35f * Sin(turn + index);
            Vector2 direction = new(Cos(angle), .72f * Sin(angle));
            Vector2 outer = Origin + direction * (radius + Lerp(5.2f, 1.1f, step));
            Vector2 inner = outer - direction * (1.15f + 1.75f * step);
            air.Bar(outer, inner, .56f, index % 3 == 0 ? Pale : Cyan, Sin(step * PI) * .84f);
        }

        air.SpellInk(PixelSpellInk.SparkOrb, new Rect(Origin - Vector2.one * 7f, Vector2.one * 14f),
                new Vector4(Origin.x, Origin.y, radius, turn), new Vector4(charge, CanvasSize));
    }

    /// <summary>圈缘和叉纹在同一拍亮起，退场时依次折断为更少、更短的光屑。</summary>
    /// <param name="age">从实际放电起经过的世界秒数。</param>
    private void DrawDischarge(float age)
    {
        float flash = Clamp01(age / FlashFor);
        if (age < FlashFor) DrawRim(flash, true);

        float radius = pulseRadius * Density;
        float turn = PixelMotion.Noise(Seed, 2) * PI;
        for (int index = 0; index < 8; index++)
        {
            float choice = PixelMotion.Noise(Seed, index + 10);
            float lifetime = Lerp(.062f, FadeFor, choice);
            if (age >= lifetime) continue;

            float angle = turn + (index + (choice - .5f) * .47f) * (PI / 4f);
            Vector2 outward = new(Cos(angle), Sin(angle)), side = new(-outward.y, outward.x);
            Vector2 fork = groundOrigin + outward * (radius * .52f) + side * ((index % 2 == 0 ? 1f : -1f) * 1.9f);
            Vector2 tip = groundOrigin + outward * (radius * Lerp(.76f, .94f, choice));
            if (age < FlashFor)
            {
                Vector2 root = groundOrigin + outward * 1.45f - side * 1.2f;
                ground.Bar(root, fork, 1.25f, Ink, Lerp(.92f, .54f, flash));
                ground.Bar(root, fork, Lerp(.74f, .47f, flash), choice > .32f ? White : Cyan, 1f - flash * .4f);
                ground.Bar(fork, tip, .72f, Cyan, 1f - flash * .6f);
                if (choice > .48f)
                    ground.Bar(fork, Vector2.Lerp(fork, tip, .59f) + side * 2.1f, .55f, Pale, 1f - flash * .65f);
            }
            else
            {
                float fade = InverseLerp(FlashFor, lifetime, age);
                Vector2 spot = Vector2.Lerp(fork, tip, .42f + .25f * fade);
                ground.Bar(spot, spot + outward * Lerp(2.45f, .85f, fade), .55f, Cyan, (1f - fade) * .68f);
            }
        }

        if (age >= FlashFor) return;
        ground.Disc(groundOrigin, Lerp(4.4f, 2.4f, flash), Lerp(3.3f, 1.6f, flash), Blue, 1f - flash * .35f);
        ground.Disc(groundOrigin + new Vector2(-.7f, -.35f), Lerp(2.9f, 1.15f, flash),
            Lerp(2.2f, .85f, flash), White, 1f - flash * .51f);
        air.Disc(Origin, Lerp(2.6f, .8f, flash), Lerp(2.4f, .7f, flash), Pale, 1f - flash);
    }

    /// <summary>释放独立的空中珠体和地面电圈画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
