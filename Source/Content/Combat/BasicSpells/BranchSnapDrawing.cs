using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BranchSnapCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把同一次扫掠画作实色短枝，翻动时逐节露出木皮、暗底和冷亮破口。</summary>
internal sealed class BranchSnapDrawing : IDisposable
{
    /// <summary>以原版人物和树的像素粒度绘制短枝。</summary>
    private const int Size = 88, Density = 13;

    /// <summary>暗下侧、树皮、实木侧面、冷色新断面与接触亮点。</summary>
    private const string Under = "#252d27", Bark = "#585035", Face = "#997550", Grain = "#c49b65",
        Cut = "#8abcb0", Edge = "#d7f4dc";

    /// <summary>世界根点，以及脚下暗影、原版人物身后和脚边触点的画层。</summary>
    private Vector2 root;
    private readonly PixelWorldCanvas shade, wood, touch;

    /// <summary>将画层连到本次原版施放，保持原版树和人物的绘制。</summary>
    /// <param name="parent">本次施放托管的父节点。</param>
    /// <param name="root">原版树根坐标。</param>
    internal BranchSnapDrawing(Transform parent, Vector2 root)
    {
        shade = new PixelWorldCanvas(parent, "折枝 · 根侧短影", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
        wood = new PixelWorldCanvas(parent, "折枝 · 木节", RenderSortingLayerNames.Objects_4, -60, Size, Size, Density);
        touch = new PixelWorldCanvas(parent, "折枝 · 触点", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        Place(root);
    }

    internal void Place(Vector2 point)
    {
        root = point;
        shade.Place(point, false);
        wood.Place(point, false);
        touch.Place(point, false);
    }

    /// <summary>绘制当前真实枝形。收势按梢、中节、根节的次序折回并缩短。</summary>
    /// <param name="pose">当前枝形或受阻时的截短枝形。</param>
    /// <param name="at">枝形所在的施放年龄。</param>
    /// <param name="fold">收势已过时间，尚未收势为负数。</param>
    /// <param name="struck">是否已经真实触敌。</param>
    /// <param name="contact">真实触敌点。</param>
    internal void Draw(in BranchPose pose, float at, float fold, bool struck, Vector3 contact)
    {
        shade.Clear();
        wood.Clear();
        touch.Clear();

        Vector3 start = pose.Root;
        for (int segment = 1; segment <= 3; segment++)
        {
            Vector3 axis = pose.Point(segment) - pose.Point(segment - 1);
            float delay = (3 - segment) * .056f;
            float curl = Ease(fold, delay, delay + .18f);
            Vector3 end = start + axis * (1f - curl);
            end.z += axis.magnitude * .27f * Mathf.Sin(curl * Mathf.PI);
            float turnAt = segment switch { 1 => .21f, 2 => .255f, _ => .292f };
            float turn = Ease(at, turnAt, turnAt + .105f);
            float roll = turn - .88f * curl;
            DrawSection(segment, start, end, roll, Mathf.Max(turn * (1f - turn) * 4f, curl * (1f - curl) * 2f));
            start = end;
        }

        if (struck && fold is >= 0f and < .095f)
        {
            Vector2 pixel = Pixel(contact, true);
            float light = 1f - fold / .095f;
            touch.Poly(Cut, light, pixel + new Vector2(-3f, 0f), pixel + new Vector2(0f, -2f),
                pixel + new Vector2(3f, 1f), pixel + new Vector2(-1f, 2f));
            touch.Box(pixel.x - 1f, pixel.y - 1f, 2f, 1f, Edge, light);
        }

        shade.Publish();
        wood.Publish();
        touch.Publish();
    }

    /// <summary>用折角撑出实色皮面和暗底，破口只在正在翻的节头露亮。</summary>
    /// <param name="segment">由根到梢的节号。</param>
    /// <param name="start">本节内端。</param>
    /// <param name="end">本节外端。</param>
    /// <param name="roll">节面转向程度。</param>
    /// <param name="rim">当前露出断面的程度。</param>
    private void DrawSection(int segment, Vector3 start, Vector3 end, float roll, float rim)
    {
        float length = (end - start).magnitude;
        if (length < .045f) return;
        float width = BranchPose.HalfWidth(segment, length) * Density;
        Vector2 near = Pixel(start, true), far = Pixel(end, true);
        Vector2 axis = (far - near).normalized;
        if (axis.sqrMagnitude < .01f) axis = Vector2.right;
        Vector2 side = new(-axis.y, axis.x);
        if (side.y < 0f) side = -side;

        shade.Bar(Pixel(start, false), Pixel(end, false), width * .72f, Under, .32f);
        Vector2 shoulder = near + side * width;
        Vector2 heel = near - side * (width * .75f);
        Vector2 neck = Vector2.Lerp(near, far, .77f) + side * (width * .79f);
        Vector2 crown = Vector2.Lerp(near, far, .64f) - side * (width * .82f);
        Vector2 point = far + side * (segment == 3 ? -.35f : .55f);
        Vector2 foldStart = near + side * Mathf.Lerp(-width * .18f, width * .37f, roll);
        Vector2 foldEnd = Vector2.Lerp(crown, neck, Mathf.Lerp(.42f, .78f, roll));

        wood.Poly(Under, 1f, heel, crown, point, neck, shoulder);
        wood.Poly(Bark, 1f, heel, crown, point, foldEnd, foldStart);
        Vector2 upper = Vector2.Lerp(heel, crown, .27f) - side * (.16f * width);
        Vector2 grain = Vector2.Lerp(crown, point, .29f) + side * (.23f * width);
        wood.Poly(Face, 1f, upper, crown, grain, foldEnd, foldStart);
        if (length > .23f)
            wood.Bar(Vector2.Lerp(upper, crown, .44f), grain, .42f, Grain, .92f);
        if (segment > 1 && length > .16f)
        {
            Vector2 breakEnd = near + axis * Mathf.Min(length * Density * .32f, width * 1.5f);
            wood.Poly(Cut, .54f + rim * .46f, heel, breakEnd - side * .45f, foldStart, shoulder);
            if (rim > .26f) wood.Bar(heel, breakEnd - side * .45f, .52f, Edge, rim);
        }
    }

    /// <summary>用真实世界的平面与原版高度偏移取得画布像素。</summary>
    /// <param name="point">当前世界点。</param>
    /// <param name="raised">是否画在它的实际高度。</param>
    private Vector2 Pixel(Vector3 point, bool raised) =>
        new(Size * .5f + (point.x - root.x) * Density,
            Size * .5f - (point.y - root.y + (raised ? point.z : 0f)) * Density);

    /// <summary>随本次施放回收所有画层。</summary>
    public void Dispose()
    {
        shade.Dispose();
        wood.Dispose();
        touch.Dispose();
    }
}
