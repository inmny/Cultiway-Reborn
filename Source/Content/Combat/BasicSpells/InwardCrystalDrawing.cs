using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using Shard = Cultiway.Content.Combat.BasicSpells.InwardCrystalCast.Shard;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>四块压低的晶片各有自己的原版物件深度，亮棱翻过实色晶面后在触点崩开。</summary>
internal sealed class InwardCrystalDrawing : IDisposable
{
    /// <summary>每格像素、单片画布宽高和触脚断纹的时长。</summary>
    private const int Density = 16, Size = 40, ShadowSize = 72;
    private const float CrackFor = .115f;

    /// <summary>暗缘、背光、两个本色面和反光棱。</summary>
    private const string Rim = "#262330", Shadow = "#251f2e", Gleam = "#dbd5e6";
    private static readonly string[] Violet = ["#403747", "#685b77", "#a398b1", "#c0b4cd"];
    private static readonly string[] Slate = ["#303e48", "#4e6272", "#8295a5", "#b1bfcd"];

    /// <summary>贴地阴影与各自跟着晶片脚位的实体画布。</summary>
    private readonly PixelWorldCanvas shadow;
    private readonly PixelWorldCanvas[] solids;
    private readonly Shard[] pieces;
    private Vector2 centre;
    private readonly int seed;
    /// <summary>巨相生长曲线，以及可容纳晶脊和碎屑的画布宽高。</summary>
    private readonly SpellAppearance appearance;
    private readonly int solidSize;

    /// <summary>短促的破口从实际触脚处开始，随原有移动的晶面延伸。</summary>
    private readonly List<Crack> cracks = new();

    /// <summary>记录一处真的贴中过脚的断纹。</summary>
    /// <param name="piece">发生接触的晶片。</param>
    /// <param name="point">实际触点平面与高度。</param>
    /// <param name="offset">实际触点相对当时晶片中心的地面偏移。</param>
    /// <param name="at">实际触脚时刻。</param>
    private readonly struct Crack(Shard piece, Vector3 point, Vector2 offset, float at)
    {
        /// <summary>这一道裂纹对应的晶片、位置与时间。</summary>
        internal readonly Shard Piece = piece;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Offset = offset;
        internal readonly float At = at;
    }

    /// <summary>每片使用与原版人物相同的物件画层、排序值和材质。</summary>
    /// <param name="root">本次施放所属的世界画层根。</param>
    /// <param name="centre">锁定的压碎中心。</param>
    /// <param name="pieces">四块晶片的实时状态。</param>
    /// <param name="seed">为本次碎屑固定的种子。</param>
    /// <param name="appearance">巨相的尺寸与生长时间。</param>
    internal InwardCrystalDrawing(Transform root, Vector2 centre, Shard[] pieces, int seed, SpellAppearance appearance)
    {
        this.pieces = pieces;
        this.seed = seed;
        this.appearance = appearance;
        solidSize = appearance.Target > 1f ? 288 : Size;
        shadow = new PixelWorldCanvas(root, "合晶 · 晶片短影", RenderSortingLayerNames.Objects_4, -108,
            ShadowSize, ShadowSize, Density);
        Place(centre);
        solids = new PixelWorldCanvas[pieces.Length];
        for (int index = 0; index < solids.Length; index++)
            solids[index] = new PixelWorldCanvas(root, "合晶 · 晶片 " + (index + 1),
                RenderSortingLayerNames.Objects_4, 0, solidSize, solidSize, Density, LibraryMaterials.instance.mat_world_object);
    }

    internal void Place(Vector2 point)
    {
        centre = point;
        shadow.Place(centre, false);
    }

    /// <summary>从真实触脚的位置开启一道短破口。</summary>
    /// <param name="piece">贴到脚的晶片。</param>
    /// <param name="point">实际触点。</param>
    /// <param name="offset">触点相对晶片中心的偏移。</param>
    /// <param name="at">实际触脚时刻。</param>
    internal void AddCrack(Shard piece, Vector3 point, Vector2 offset, float at) =>
        cracks.Add(new Crack(piece, point, offset, at));

    /// <summary>先画贴地阴影，再按每片自己的脚位提交完整晶面或真实挡点上的碎屑。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    internal void Draw(float elapsed)
    {
        shadow.Clear();
        cracks.RemoveAll(crack => elapsed - crack.At >= CrackFor);
        for (int index = 0; index < pieces.Length; index++)
        {
            Shard piece = pieces[index];
            PixelWorldCanvas canvas = solids[index];
            canvas.Clear();
            string[] palette = index % 2 == 0 ? Violet : Slate;
            if (appearance.Target > 1f)
                DrawGrandShard(canvas, piece, palette, index, elapsed);
            else if (piece.BrokenAt < 0f)
                DrawPiece(canvas, piece, palette, index, elapsed);
            else
                DrawBreak(canvas, piece, palette, index, elapsed - piece.BrokenAt);
            canvas.Publish();
        }
        shadow.Publish();
    }

    /// <summary>贴地的晶足承担原有扫掠，背脊沿来向层层长高，在实际碎点四散。</summary>
    /// <param name="canvas">沿用晶片实际站位排序的画布。</param>
    /// <param name="piece">实际晶片的轮廓、位置及碎点。</param>
    /// <param name="palette">晶片的明暗颜色。</param>
    /// <param name="index">用于固定晶屑形状的晶片编号。</param>
    /// <param name="elapsed">从开始施放到当前的秒数。</param>
    private void DrawGrandShard(PixelWorldCanvas canvas, Shard piece, string[] palette, int index, float elapsed)
    {
        float clock = piece.BrokenAt < 0f ? elapsed : piece.BrokenAt;
        float size = Mathf.Clamp(appearance.At(clock, appearance.Seconds), 1f, 8f);
        float form = Mathf.SmoothStep(.08f, 1f, Mathf.Clamp01(clock / .085f));
        Vector2 outward = piece.Outward, side = piece.Side;
        if (piece.BrokenAt >= 0f)
        {
            float age = Mathf.Clamp01((elapsed - piece.BrokenAt) / InwardCrystalCast.GrandFadeFor);
            if (age >= 1f) return;
            Vector2 away = piece.AwayFromBlock == Vector2.zero ? outward : piece.AwayFromBlock;
            Vector2 scatterSide = new(-away.y, away.x);
            canvas.Place(piece.BreakPoint, false);
            for (int chip = 0; chip < 11; chip++)
            {
                float grain = PixelMotion.Noise(seed, index * 11 + chip);
                Vector2 offset = away * (Mathf.Sqrt(age) * (.12f + grain * .22f) * size) +
                    scatterSide * ((chip - 5f) * .038f * size * age);
                float rise = form * size * Mathf.Sin(age * Mathf.PI) * (.12f + grain * .32f);
                Vector2 point = Pixel(offset, solidSize, piece.BreakPoint.z + rise);
                DrawChip(canvas, point, new Vector2(3f + grain * 6f, chip % 2 == 0 ? 4f : -5f) *
                    (1f - age * .62f), palette[1 + chip % 3], 1f - age * age);
            }
            return;
        }

        canvas.Place(piece.Position, false);
        var floor = new Vector2[piece.Outline.Length];
        var shadowFloor = new Vector2[floor.Length];
        for (int corner = 0; corner < floor.Length; corner++)
        {
            Vector2 local = piece.Outline[corner] * form;
            Vector2 offset = outward * local.x + side * local.y;
            floor[corner] = Pixel(offset, solidSize);
            shadowFloor[corner] = Pixel(piece.Position - centre + offset, ShadowSize);
        }
        shadow.Poly(Shadow, .67f * form, shadowFloor);
        if (elapsed < InwardCrystalCast.GrandReleaseAt)
        {
            float warning = Mathf.InverseLerp(0f, InwardCrystalCast.GrandReleaseAt, elapsed);
            Vector2 origin = piece.Position - centre;
            Vector2 near = Vector2.Lerp(origin, outward * .30f, Mathf.Lerp(.25f, 1f, warning));
            for (int edge = -1; edge <= 1; edge += 2)
            {
                Vector2 lip = side * (edge * .33f);
                Vector2 start = Pixel(origin + lip, ShadowSize);
                Vector2 end = Pixel(near + lip * .53f, ShadowSize);
                shadow.Bar(start, end, 3.2f, Rim, .94f);
                shadow.Bar(start, end, 1.6f, palette[3], .94f);
            }
        }
        canvas.Poly(Rim, 1f, floor);

        float grown = (size - 1f) * form;
        Vector2 ridgeFoot = outward * (.18f + .25f * grown);
        Vector2 peak = Pixel(ridgeFoot - side * (.18f * grown), solidSize, form * .27f + grown * .90f);
        Vector2 shoulder = Pixel(ridgeFoot + side * (.33f * grown), solidSize, form * .20f + grown * .44f);
        Vector2 heel = Pixel(ridgeFoot + outward * (.17f * grown), solidSize, form * .12f + grown * .10f);
        canvas.Poly(palette[0], 1f, floor[0], floor[1], floor[2], heel, peak);
        canvas.Poly(palette[1], 1f, floor[0], peak, shoulder, floor[5]);
        canvas.Poly(palette[2], 1f, peak, heel, floor[4], shoulder);
        canvas.Poly(palette[0], 1f, floor[4], floor[5], shoulder);
        canvas.Bar(floor[0], peak, 2.4f, palette[3], .94f);
        canvas.Bar(peak, shoulder, 1.8f, Gleam, .92f);
        for (int cleft = 1; cleft < 5; cleft++)
        {
            float layer = cleft * .19f;
            Vector2 left = Vector2.Lerp(floor[0], peak, layer);
            Vector2 bend = Vector2.Lerp(Vector2.Lerp(floor[5], shoulder, layer), left, .28f);
            canvas.Bar(left, bend, 1.75f, cleft % 2 == 0 ? Rim : palette[2], .84f * form);
        }
        foreach (Crack crack in cracks)
        {
            if (crack.Piece != piece) continue;
            float alpha = 1f - Mathf.Clamp01((elapsed - crack.At) / CrackFor);
            Vector2 contact = Pixel((Vector2)crack.Point - piece.Position, solidSize, crack.Point.z);
            Vector2 split = Vector2.Lerp(floor[0], peak, .25f);
            canvas.Bar(contact, split, 2f, Gleam, alpha);
            canvas.Bar(split, Vector2.Lerp(shoulder, peak, .51f), 1.2f, Rim, alpha);
        }
    }

    /// <summary>用相同的地面轮廓画底面，再让起伏的晶面绕长棱微翻，逐步压低。</summary>
    /// <param name="canvas">这块独立排序的晶片画布。</param>
    /// <param name="piece">实际轮廓、位置和朝向。</param>
    /// <param name="palette">这块晶片的深浅颜色。</param>
    /// <param name="index">晶片在四方向中的编号。</param>
    /// <param name="elapsed">本次施放时刻。</param>
    private void DrawPiece(PixelWorldCanvas canvas, Shard piece, string[] palette, int index, float elapsed)
    {
        float form = Mathf.SmoothStep(0f, 1f, elapsed / .088f);
        float gather = Mathf.InverseLerp(.048f, InwardCrystalCast.ReleaseAt + .06f, elapsed);
        float close = Mathf.InverseLerp(InwardCrystalCast.ReleaseAt + .06f, InwardCrystalCast.CrushAt, elapsed);
        float roll = Mathf.Lerp(index % 2 == 0 ? -.16f : .11f, index % 2 == 0 ? .17f : -.15f, gather);
        float rise = Mathf.Lerp(.29f, .15f, close * close);
        float scale = Mathf.Lerp(.30f, 1f, form);
        canvas.Place(piece.Position, false);

        int count = piece.Outline.Length;
        var floor = new Vector2[count];
        var hull = new Vector2[count];
        var top = new Vector2[count];
        for (int corner = 0; corner < count; corner++)
        {
            Vector2 local = piece.Outline[corner] * scale;
            Vector2 offset = piece.Outward * local.x + piece.Side * local.y;
            float edgeHeight = rise * (corner == 0 || corner == 3 ? .35f : .69f) + local.y * roll;
            floor[corner] = Pixel(offset, Size);
            hull[corner] = Pixel((piece.Position - centre) + offset * .99f, ShadowSize);
            top[corner] = Pixel(offset * .83f, Size, edgeHeight * scale);
        }
        shadow.Poly(Shadow, .33f * form, hull);
        canvas.Poly(Rim, 1f, floor);
        for (int corner = 0; corner < count; corner++)
        {
            int next = (corner + 1) % count;
            canvas.Poly(corner is 0 or 4 ? Rim : palette[0], 1f,
                floor[corner], floor[next], top[next], top[corner]);
        }

        canvas.Poly(palette[1], 1f, top);
        Vector2 ridge = Pixel((piece.Outward * .038f + piece.Side * (.035f + roll * .3f)) * scale, Size, rise * scale);
        canvas.Poly(gather > .46f ? palette[2] : palette[1], 1f, top[0], top[1], top[2], ridge);
        canvas.Poly(gather > .60f ? palette[0] : palette[2], 1f, ridge, top[3], top[4], top[5]);
        canvas.Poly(palette[2], 1f, top[2], top[3], ridge);
        canvas.Bar(ridge, top[gather > .50f ? 1 : 5], .50f, palette[3], .54f + .46f * gather);
        if (gather is > .57f and < .88f)
            canvas.Bar(Vector2.Lerp(ridge, top[0], .13f), Vector2.Lerp(ridge, top[0], .61f), .45f, Gleam);

        foreach (Crack crack in cracks)
        {
            if (crack.Piece != piece) continue;
            float age = Mathf.Clamp01((elapsed - crack.At) / CrackFor);
            Vector2 start = Pixel((Vector2)crack.Point - piece.Position, Size, crack.Point.z);
            Vector2 cut = Vector2.Lerp(Pixel(crack.Offset * .83f, Size, rise * .6f), ridge, .21f);
            Vector2 branch = Vector2.Lerp(cut, ridge, .55f);
            Vector2 rake = new Vector2(piece.Side.x, -piece.Side.y) * 1.05f;
            canvas.Bar(cut, branch + rake, .57f, Rim, 1f - age * .48f);
            canvas.Bar(branch + rake, ridge, .45f, Rim, 1f - age * .48f);
            DrawChip(canvas, start + new Vector2(piece.Outward.x, -piece.Outward.y - .36f) * (1f + age * 2f),
                new Vector2(.9f, -.55f), palette[3], 1f - age);
        }
    }

    /// <summary>挡面崩裂朝空的一侧落屑。中心压碎时，小断面从同一个压点贴地缩落。</summary>
    /// <param name="canvas">这块晶片独立的实体画布。</param>
    /// <param name="piece">已经记录的真实碎点和来向。</param>
    /// <param name="palette">断面与碎屑沿用的晶色。</param>
    /// <param name="index">决定本片碎屑形状的编号。</param>
    /// <param name="age">距离实际碎裂经过的秒数。</param>
    private void DrawBreak(PixelWorldCanvas canvas, Shard piece, string[] palette, int index, float age)
    {
        float fade = Mathf.InverseLerp(0f, InwardCrystalCast.FadeFor, age);
        if (fade >= 1f) return;
        bool blocked = piece.AwayFromBlock != Vector2.zero;
        Vector2 origin = (Vector2)piece.BreakPoint;
        Vector2 away = blocked ? piece.AwayFromBlock : piece.Outward;
        Vector2 side = new(-away.y, away.x);
        canvas.Place(blocked ? origin + away * .025f : piece.Position, false);
        Vector2 anchor = blocked ? -away * .025f : origin - piece.Position;

        float pinch = 1f - Mathf.Clamp01(age / .073f);
        if (pinch > 0f)
        {
            Vector2 lip = Pixel(anchor + away * (.10f + .13f * pinch), Size, piece.BreakPoint.z + .07f * pinch);
            Vector2 touch = Pixel(anchor, Size, piece.BreakPoint.z + .05f);
            Vector2 edge = new(side.x, -side.y);
            canvas.Poly(Rim, pinch, touch, lip - edge * 2.8f * pinch, lip + new Vector2(0f, -2f),
                lip + edge * 1.9f * pinch);
            canvas.Poly(palette[2], pinch, touch, lip + edge * 1.25f * pinch, lip + new Vector2(0f, -1.8f));
            if (pinch > .48f) canvas.Box(touch.x, touch.y, 2f, 1f, Gleam, pinch);
        }

        for (int chip = 0; chip < 4; chip++)
        {
            float random = PixelMotion.Noise(seed, index * 11 + chip);
            float slide = (blocked ? .11f : .075f) + random * .17f;
            Vector2 offset = away * (slide * Mathf.Sqrt(fade) + (blocked ? .065f : .025f))
                + side * ((chip - 1.5f) * .065f * (.56f + fade));
            float height = piece.BreakPoint.z * (1f - fade) + Mathf.Sin(fade * Mathf.PI) * (.10f + random * .12f);
            Vector2 point = Pixel(anchor + offset, Size, height);
            var edge = new Vector2(1.3f + random * 1.2f, ((chip & 1) == 0 ? -.9f : 1.1f)) * (1f - fade * .55f);
            DrawChip(canvas, point, edge, palette[chip % 2 + 1], 1f - fade * fade);
        }
    }

    /// <summary>一颗不对称的两色晶屑。</summary>
    /// <param name="canvas">承接晶屑的画布。</param>
    /// <param name="point">晶屑像素中心。</param>
    /// <param name="edge">长边的像素方向。</param>
    /// <param name="color">断面本色。</param>
    /// <param name="alpha">落屑当前透明度。</param>
    private static void DrawChip(PixelWorldCanvas canvas, Vector2 point, Vector2 edge, string color, float alpha)
    {
        var lower = new Vector2(-edge.y, edge.x) * .58f;
        canvas.Poly(Rim, alpha, point - edge, point + lower, point + edge, point - lower * .8f);
        canvas.Poly(color, alpha, point - edge * .69f, point - lower * .80f, point + edge);
    }

    /// <summary>地图的向上和离地高度都往屏幕上方投影。</summary>
    /// <param name="offset">相对画布脚点的实际地图偏移。</param>
    /// <param name="size">当前画布的像素宽高。</param>
    /// <param name="height">离该脚点的高度。</param>
    private static Vector2 Pixel(Vector2 offset, int size, float height = 0f) =>
        new(size * .5f + offset.x * Density, size * .5f - (offset.y + height) * Density);

    /// <summary>施放退出时归还本次的透明图层。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        foreach (PixelWorldCanvas canvas in solids) canvas.Dispose();
    }
}
