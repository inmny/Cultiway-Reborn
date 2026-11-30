using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ClearBlightCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用一片有暗边和明暗两面的白绿叶表现净疫。</summary>
internal sealed partial class ClearBlightDrawing : IDisposable
{
    /// <summary>让叶片像素接近原版人物的大小。</summary>
    private const int CanvasSize = 32;
    private const float Density = 12f;

    /// <summary>同一片叶翻过肩时从人物后方切到前方。</summary>
    private PixelWorldCanvas backLeaf, frontLeaf;
    private readonly SpellAppearance appearance;
    private Vector3 launch, leaf;
    private Vector2 direction, facing;
    private float poseAt;
    private bool released, cleared;

    /// <summary>为前后遮挡分别建立小画布，人物继续使用原版整身贴图。</summary>
    internal ClearBlightDrawing(Transform root, SpellAppearance appearance = default)
    {
        this.appearance = appearance;
        if (appearance.Target > 1f)
        {
            CreateGrandDrawing(root);
            return;
        }
        backLeaf = new PixelWorldCanvas(root, "净疫 · 叶背", RenderSortingLayerNames.EffectsBack_3, 1,
            CanvasSize, CanvasSize, Density);
        frontLeaf = new PixelWorldCanvas(root, "净疫 · 叶面", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    public void Dispose()
    {
        backLeaf?.Dispose();
        frontLeaf?.Dispose();
        grandGround?.Dispose();
        grandAir?.Dispose();
    }

    /// <summary>依次画出成形、送叶、翻面和合叶，只在擦过肩前后露出白绿正面。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    internal void Draw(Vector3 launch, Vector3 leaf, Vector2 direction, Vector2 facing, float pose, float age,
        float settleFor, bool released, bool cleared)
    {
        this.launch = launch;
        this.leaf = leaf;
        this.direction = direction;
        this.facing = facing;
        this.released = released;
        this.cleared = cleared;
        poseAt = pose;
        float settle = Mathf.Clamp01(age / settleFor);
        if (appearance.Target > 1f)
        {
            DrawGrand(settle);
            return;
        }
        float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, ReleaseAt, poseAt));
        float turn = Mathf.InverseLerp(TurnAt, ContactAt, poseAt);
        float roll = Mathf.Cos(Mathf.PI * turn);
        Vector2 center = (Vector2)leaf + Vector2.up * leaf.z;
        if (cleared) center += facing * (.34f * settle) + Vector2.up * (.19f * settle);

        float aimAngle = Mathf.Atan2(direction.y * .48f + .22f, direction.x) * Mathf.Rad2Deg;
        float flight = Mathf.InverseLerp(ReleaseAt, TurnAt, poseAt);
        float angle = (turn > 0f
            ? Mathf.LerpAngle(90f, facing.x > 0f ? -18f : -162f, turn)
            : Mathf.LerpAngle(aimAngle, 90f, flight * flight)) * Mathf.Deg2Rad;
        Vector2 axis = new(Mathf.Cos(angle), Mathf.Sin(angle));
        float length = Mathf.Lerp(1.5f, 7.8f, gather) * Mathf.Lerp(1f, .24f, settle);
        float width = Mathf.Lerp(.9f, 3.7f, gather) * Mathf.Lerp(.38f, 1f, Mathf.Abs(roll)) *
                      Mathf.Lerp(1f, .18f, settle);
        float opacity = 1f - Mathf.InverseLerp(.58f, 1f, settle);
        bool faceUp = roll < 0f;

        backLeaf.Clear();
        frontLeaf.Clear();
        var canvas = faceUp || poseAt < ReleaseAt ? frontLeaf : backLeaf;
        canvas.Place(center, false);
        PaintLeaf(canvas, axis, length, width, faceUp, opacity);
        backLeaf.Publish();
        frontLeaf.Publish();
    }

    /// <summary>画出偏向一侧的尖端、连续实色与一条较细的浅色叶脉。</summary>
    /// <param name="canvas">这一帧实际可见的图层。</param>
    /// <param name="axis">叶脉所指方向。</param>
    /// <param name="length">叶心到叶尖的像素长度。</param>
    /// <param name="width">翻面时变化的半宽。</param>
    /// <param name="faceUp">当前是否露出叶面。</param>
    /// <param name="opacity">合叶末段的可见度。</param>
    private static void PaintLeaf(PixelWorldCanvas canvas, Vector2 axis, float length, float width,
        bool faceUp, float opacity)
    {
        Vector2 center = Vector2.one * (CanvasSize * .5f);
        Vector2 side = new Vector2(-axis.y, axis.x) * (faceUp ? 1f : -1f);
        Vector2 Point(float along, float across) => center + axis * (along * length) + side * (across * width);

        canvas.Poly("#234638", opacity, Point(-.91f, -.12f), Point(-.48f, .75f), Point(.01f, 1f),
            Point(.52f, .72f), Point(1f, .04f), Point(.43f, -.59f), Point(-.05f, -.87f), Point(-.54f, -.60f));
        canvas.Poly(faceUp ? "#87c77c" : "#61a46e", opacity, Point(-.69f, -.09f), Point(-.40f, .49f),
            Point(.02f, .75f), Point(.46f, .55f), Point(.79f, .06f), Point(.28f, -.42f), Point(-.17f, -.59f));
        canvas.Poly(faceUp ? "#efffdc" : "#bade97", opacity, Point(-.56f, .10f), Point(-.23f, .51f),
            Point(.13f, .64f), Point(.78f, .09f), Point(.28f, -.07f), Point(-.15f, -.13f));
    }
}
