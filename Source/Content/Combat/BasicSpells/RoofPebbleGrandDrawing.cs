using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用宽地影、空中的层叠断岩和真实触点外散的碎岩表现檐砾巨相。</summary>
internal sealed class RoofPebbleGrandDrawing : IDisposable
{
    /// <summary>巨相碎岩在接触后走完落地和退散的时间。</summary>
    internal const float Scatter = .76f;
    /// <summary>固定像素密度。画布还留出碎岩抛高和不同地表高度的空间。</summary>
    private const int Size = 1472, Density = 16;
    private const float MaxScale = 55f;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);
    private const string Deep = "#392C28", Basalt = "#594339", Rust = "#886451",
        Shale = "#B5896E", Pale = "#E4BC92", Mica = "#F7D9AC";

    private readonly PixelWorldCanvas ground, air;
    private readonly int seed;
    private readonly SpellAppearance appearance;

    /// <summary>地上的页岩影和空中的岩身分别使用原版遮挡层。</summary>
    /// <param name="root">本次施放持有的画层根。</param>
    /// <param name="seed">同一颗石头的固定外观种子。</param>
    /// <param name="appearance">外观生长的目标倍率和时间。</param>
    internal RoofPebbleGrandDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "檐砾巨相 · 页岩垂影", RenderSortingLayerNames.EffectsBack_3, -4, Size, Size, Density);
        air = new PixelWorldCanvas(root, "檐砾巨相 · 飞檐断岩", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>从实际石心上长出页岩翼。飞高时展开，朝屋面折落时先向内收肩。</summary>
    /// <param name="centre">当前岩心及其真实高度。</param>
    /// <param name="floor">岩心垂足的地面高度。</param>
    /// <param name="direction">从人物指向原屋的方向。</param>
    /// <param name="travel">岩心飞行的实际比例。</param>
    /// <param name="elapsed">起手后的世界秒数。</param>
    /// <param name="form">起手或失去原屋时的可见程度。</param>
    internal void Flight(Vector3 centre, float floor, Vector2 direction, float travel, float elapsed, float form)
    {
        float height = centre.z - floor;
        Open(centre, Project(centre, floor));
        if (form > 0f)
        {
            float size = SizeAt(elapsed) * Mathf.Lerp(.36f, 1f, form);
            float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, travel));
            Vector2 track = ToPixels(direction).normalized;
            Vector2 cross = new(-track.y, track.x);
            DrawShadow(track, cross, size, height, form);

            float facing = direction.x < 0f ? -1f : 1f;
            float turn = .10f + .31f * Mathf.Sin(travel * 6f) + .86f * fold;
            Vector2 along = new Vector2(facing * Mathf.Cos(turn), Mathf.Sin(turn)) * size;
            Vector2 up = new Vector2(along.y * facing, -along.x * facing) * (.74f + .25f * Mathf.Sin(travel * Mathf.PI));
            Vector2 rock = Middle + up * (.31f + .36f * fold);
            DrawRidge(rock, along * (1f - .45f * fold), up * (1f - .23f * fold), travel, form);

            for (int index = 0; index < 5; index++)
            {
                float spin = index * 1.53f + travel * 5f;
                Vector2 at = rock + along * (Mathf.Cos(spin) * (1.28f - .30f * fold)) + up * (Mathf.Sin(spin) * .80f);
                DrawChip(at, along * (.13f + .09f * PixelMotion.Noise(seed, index)), up * .13f, form * .87f);
            }
        }
        Publish();
    }

    /// <summary>从实际触点折出贴面双翼和下坠碎片。挡面处沿挡面散开。</summary>
    /// <param name="contact">屋檐、挡面或人物的真实首触点。</param>
    /// <param name="normal">实际接触面的朝外方向。</param>
    /// <param name="direction">石头的来向。</param>
    /// <param name="at">接触发生的世界秒数。</param>
    /// <param name="age">接触后的世界秒数。</param>
    /// <param name="roof">是否击中所选屋顶。</param>
    /// <param name="floor">读取每个碎片脚下的实际地面高度。</param>
    internal void Breaking(Vector3 contact, Vector3 normal, Vector2 direction, float at, float age, bool roof,
        Func<Vector2, float> floor)
    {
        Vector2 screen = Project(contact, floor(contact));
        Open(contact, screen);
        float size = SizeAt(at) / Density;
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.26f, Scatter, age));
        Vector2 side = roof ? Vector2.right : new Vector2(-normal.y, normal.x).normalized;
        if (side == Vector2.zero) side = new Vector2(-direction.y, direction.x);
        Vector2 outward = roof ? Vector2.down : ((Vector2)normal).normalized;
        DrawLandingShelf(side, outward, size, age, fade);
        for (int index = 0; index < 18; index++)
        {
            float time = age - index % 4 * .018f;
            if (time < 0f) continue;
            float choice = PixelMotion.Noise(seed, 12 + index * 3);
            float sign = index % 2 == 0 ? 1f : -1f;
            float spread = 1f - Mathf.Exp(-5.5f * time);
            Vector2 offset = (side * (sign * Mathf.Lerp(.44f, 1.90f, choice)) +
                outward * Mathf.Lerp(.08f, .65f, PixelMotion.Noise(seed, 13 + index * 3))) * (spread * size);
            Vector3 chip = contact + (Vector3)offset;
            float height = floor(chip);
            float rise = Mathf.Lerp(.58f, 1.85f, PixelMotion.Noise(seed, 14 + index * 3));
            chip.z = Mathf.Max(height, contact.z + size * time * (rise * 4f - 12f * time));
            Vector2 position = Middle + ToPixels(Project(chip, height) - screen);
            Vector2 foot = Middle + ToPixels(offset);
            float width = Mathf.Lerp(.07f, .27f, choice) * size * Density * (1f - .58f * spread);
            Vector2 axis = new(Mathf.Cos(choice * 5f + time * 9f), Mathf.Sin(choice * 5f + time * 9f));
            Vector2 cross = new(-axis.y, axis.x);
            ground.Disc(foot, width, width * .32f, Deep, fade * .36f);
            DrawChip(position, axis * width, cross * (width * .68f), fade);
        }
        Publish();
    }

    /// <summary>触点下方的页岩沿两翼短促铺开，再从尖端向内退尽。</summary>
    private void DrawLandingShelf(Vector2 side, Vector2 outward, float size, float age, float fade)
    {
        Vector2 across = ToPixels(side * size);
        Vector2 forward = ToPixels(outward * size);
        float opening = Mathf.SmoothStep(.10f, 1f, Mathf.InverseLerp(0f, .25f, age));
        opening *= Mathf.SmoothStep(1f, .34f, Mathf.InverseLerp(.36f, Scatter, age));
        for (int index = 0; index < 2; index++)
        {
            Vector2 span = across * ((index == 0 ? -1f : 1f) * opening);
            Vector2 root = Middle;
            Vector2 toe = root + span * 1.47f + forward * .25f;
            Vector2 shoulder = root + span * .58f - forward * .28f;
            Vector2 lower = root + span * .78f + forward * .43f;
            ground.Poly(Deep, fade * .73f, root - forward * .06f, shoulder, toe, lower, root + forward * .13f);
            ground.Poly(Shale, fade * .64f, root, shoulder + forward * .10f, toe - span * .18f,
                lower - forward * .17f, root + forward * .06f);
        }
    }

    /// <summary>分面向后连成岩脊。薄亮层夹在实色断面内，随整块岩石翻面。</summary>
    private void DrawRidge(Vector2 at, Vector2 along, Vector2 up, float travel, float alpha)
    {
        Vector2 back = at - along * 1.21f - up * .12f;
        Vector2 heel = at - along * .75f - up * .71f;
        Vector2 belly = at + along * .26f - up * .75f;
        Vector2 tip = at + along * 1.05f - up * .24f;
        Vector2 brow = at + along * .72f + up * .59f;
        Vector2 crown = at + along * .16f + up * 1.08f;
        Vector2 spur = at - along * .51f + up * .76f;
        Vector2 seam = at + along * (.04f + travel * .14f) + up * .17f;
        Vector2 shoulder = at - along * .51f + up * .19f;
        air.Poly(Deep, alpha, back, heel, belly, tip, brow, crown, spur);
        air.Poly(Shale, alpha, back, shoulder, spur, crown, seam);
        air.Poly(Pale, alpha, crown, brow, tip, seam);
        air.Poly(Rust, alpha, back, seam, tip, belly, heel);
        air.Poly(Basalt, alpha, back, heel, belly, tip - along * .15f, at + up * -.32f);
        for (int index = 0; index < 4; index++)
        {
            float layer = index * .22f;
            Vector2 start = Vector2.Lerp(shoulder, spur, layer) - along * (.27f + layer * .09f);
            Vector2 joint = Vector2.Lerp(seam, crown, layer);
            Vector2 end = Vector2.Lerp(tip, brow, .29f + layer * .81f);
            air.Poly(index == 2 ? Mica : index == 1 ? Basalt : Shale, alpha,
                start, joint + up * .045f, end, joint - up * .055f, start - up * .08f);
        }
        for (int index = 0; index < 8; index++)
        {
            float part = (index + .75f) / 9f;
            float grain = PixelMotion.Noise(seed, 82 + index);
            Vector2 start = Vector2.Lerp(back, tip, part) - up * (.15f + grain * .16f);
            Vector2 lower = start - up * (.13f + grain * .19f) + along * .065f;
            air.Poly(index % 3 == 0 ? Pale : Basalt, alpha, start, lower, lower + along * .05f, start + along * .04f);
        }
    }

    /// <summary>岩翼展开时其真实垂足呈横宽、前尖、背后有断层的投影。</summary>
    private void DrawShadow(Vector2 forward, Vector2 side, float size, float height, float alpha)
    {
        Vector2 depth = forward * (size * .67f);
        Vector2 width = side * (size * (.80f + .28f * Mathf.Clamp01(height / 3f)));
        float dim = alpha * Mathf.Lerp(.72f, .48f, Mathf.Clamp01(height / 4f));
        ground.Poly(Deep, dim, Middle + depth * 1.18f, Middle + depth * .34f + width * .77f,
            Middle - depth * .82f + width, Middle - depth * 1.28f + width * .16f,
            Middle - depth * .82f - width * .87f, Middle + depth * .43f - width * .71f);
        ground.Poly(Basalt, dim, Middle + depth, Middle - depth * .17f + width * .63f,
            Middle - depth - width * .13f, Middle - depth * .04f - width * .45f);
    }

    /// <summary>一枚棱角碎岩有深色侧壁、受光面和短断口。</summary>
    private void DrawChip(Vector2 at, Vector2 along, Vector2 across, float alpha)
    {
        Vector2 heel = at - along + across * .17f;
        Vector2 crown = at - across;
        Vector2 tip = at + along + across * .14f;
        air.Poly(Deep, alpha, heel, crown, tip, at + across * .77f);
        air.Poly(Shale, alpha, heel, crown, tip, at + across * .14f);
        air.Bar(crown + across * .14f, tip - along * .25f, .63f, Pale, alpha);
    }

    /// <summary>限制画稿的最大尺寸，使断岩和碎片留在固定画布内。</summary>
    private float SizeAt(float elapsed) => RoofPebbleCast.Radius * Density *
        Mathf.Min(MaxScale, appearance.At(elapsed, appearance.Seconds));

    /// <summary>分别贴到真实垂足和空中投影，清掉上一帧的笔画。</summary>
    private void Open(Vector2 foot, Vector2 screen)
    {
        ground.Place(foot, false);
        air.Place(screen, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>将物件离地高度转为原版画面向上的位移。</summary>
    private static Vector2 Project(Vector3 world, float floor) => new(world.x, world.y + world.z - floor);

    /// <summary>将地图中的偏移转为向下为正的画布坐标。</summary>
    private static Vector2 ToPixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>将地面和空中两层一起交给当前游戏画面。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>收回本颗檐砾的两层画布。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
