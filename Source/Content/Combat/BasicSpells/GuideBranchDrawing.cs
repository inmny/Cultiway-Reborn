using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用枝材的厚薄、地面短影和停步擦痕表现一次搭枝短拉。</summary>
internal sealed class GuideBranchDrawing : IDisposable
{
    /// <summary>画布的每格像素、边长与枝身采样数。</summary>
    private const int Density = 14, Size = 112, Segments = 14;

    /// <summary>从湿暗树皮、绿褐过渡到木芯与新断面的实色。</summary>
    private const string Bark = "#292d21", Wet = "#4c5035", Sapwood = "#926c43", Grain = "#c49961",
        Cut = "#f0d19a", Shoot = "#85905b";

    /// <summary>地面影与脚点、人物背后的木枝、身侧前景的小接触面。</summary>
    private readonly PixelWorldCanvas ground, wood, contact;

    /// <summary>在本帧实际世界位置取样的弧形枝身。</summary>
    private readonly Vector3[] curve = new Vector3[Segments + 1];
    private Vector2 centre;

    /// <summary>建立三张跟随同一次施放的透明画层。</summary>
    /// <param name="root">施放所属的画层根。</param>
    internal GuideBranchDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "引枝 · 贴地", RenderSortingLayerNames.EffectsBack_3, 0, Size, Size, Density);
        wood = new PixelWorldCanvas(root, "引枝 · 木枝", RenderSortingLayerNames.Objects_4, -60, Size, Size, Density);
        contact = new PixelWorldCanvas(root, "引枝 · 搭点", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>以低弧撑起枝身，受力时压低，松枝后从实际停点折回。</summary>
    /// <param name="hand">原人物身前的挂点。</param>
    /// <param name="tip">实际枝梢或已经确认的收枝起点。</param>
    /// <param name="forward">从施术者朝目标的方向。</param>
    /// <param name="age">施放已经经过的世界秒数。</param>
    /// <param name="contactAge">搭到身侧后的世界秒数，负值表示尚未搭到。</param>
    /// <param name="recover">松枝进度，负值表示仍在搭枝或拉动。</param>
    /// <param name="stop">确认的真实停步脚点。</param>
    /// <param name="settled">是否已确认脚点。</param>
    /// <param name="blocked">实际拉程是否因挡面缩短。</param>
    internal void Draw(Vector3 hand, Vector3 tip, Vector2 forward, float age, float contactAge, float recover,
        Vector2 stop, bool settled, bool blocked)
    {
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .96f, recover));
        float opacity = Mathf.Lerp(.68f, 1f, Mathf.Clamp01(age / .09f)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.69f, .98f, recover)));
        float weight = contactAge < 0f ? 0f : Mathf.SmoothStep(0f, 1f, contactAge / .07f);
        Vector2 side = new(-forward.y, forward.x);
        if (side.y > 0f) side = -side;
        Vector3 head = Vector3.Lerp(tip, hand, fold) + (Vector3)(side * (.28f * Mathf.Sin(fold * Mathf.PI)));
        if (blocked && settled) head.z += .12f * Mathf.Sin(fold * Mathf.PI);
        centre = ((Vector2)hand + (Vector2)head) * .5f;
        Open(ground);
        Open(wood);
        Open(contact);

        float span = ((Vector2)(head - hand)).magnitude;
        float arch = Mathf.Min(.41f, span * .26f) * Mathf.Lerp(1f, .49f, weight);
        for (int index = 0; index <= Segments; index++)
        {
            float along = index / (float)Segments;
            float bend = 4f * along * (1f - along);
            curve[index] = Vector3.Lerp(hand, head, along) +
                (Vector3)(side * (arch * .66f * bend)) + Vector3.forward * (arch * bend);
        }

        PaintWood(span, opacity);
        if (contactAge >= 0f && !settled && recover < 0f)
            PaintTouch(tip, forward, contactAge);
        if (settled)
            PaintStop(stop, forward, recover, blocked);

        ground.Publish();
        wood.Publish();
        contact.Publish();
    }

    /// <summary>先垫湿暗外缘，再用偏上的木芯、节疤和斜开的枝杈表现横截面。</summary>
    /// <param name="span">这一帧枝条在地面的长度。</param>
    /// <param name="opacity">起枝或收枝时实际可见的程度。</param>
    private void PaintWood(float span, float opacity)
    {
        float width = Mathf.Lerp(.62f, 1f, Mathf.Clamp01(span / 1.7f));
        for (int index = 1; index <= Segments; index++)
        {
            Vector3 previous = curve[index - 1], current = curve[index];
            float along = index / (float)Segments;
            float half = width * (Mathf.Lerp(2.65f, .75f, along) + (index is 5 or 10 ? .37f : 0f));
            Vector2 start = Raised(previous), end = Raised(current);
            ground.Bar(Pixel(previous), Pixel(current), half * .58f, Bark,
                opacity * Mathf.Lerp(.38f, .18f, Mathf.Clamp01(current.z)));
            wood.Bar(start, end, half, Bark, opacity);
            wood.Disc(end, half, half, Bark, opacity);
        }
        if (span > .64f) PaintFork(8, .9f * width, opacity);
        if (span > 1.28f) PaintFork(4, -.54f * width, opacity);

        for (int index = 1; index <= Segments; index++)
        {
            float along = index / (float)Segments;
            Vector2 start = Raised(curve[index - 1]), end = Raised(curve[index]);
            float half = Mathf.Lerp(1.86f, .53f, along) * width;
            wood.Bar(start, end, half, Wet, opacity);
            Vector2 lip = Vector2.down * (.54f * width);
            wood.Bar(start + lip, end + lip, half * .61f, index is 5 or 10 ? Wet : Sapwood, opacity);
            if (index is 2 or 3 or 6 or 7 or 11 or 12 or 14)
                wood.Bar(start + lip * 1.55f, end + lip * 1.55f, Mathf.Max(.39f, half * .34f),
                    span < .36f || index == Segments ? Cut : Grain, opacity);
        }
    }

    /// <summary>从枝身节疤向斜后伸出短杈，保留浅色木芯和湿暗下缘。</summary>
    /// <param name="index">短杈所在的枝节。</param>
    /// <param name="bend">短杈偏向和尺度。</param>
    /// <param name="opacity">枝身的可见程度。</param>
    private void PaintFork(int index, float bend, float opacity)
    {
        Vector2 root = Raised(curve[index]);
        Vector2 axis = (Raised(curve[index + 1]) - Raised(curve[index - 1])).normalized;
        Vector2 side = new(-axis.y, axis.x);
        Vector2 elbow = root + axis * 2.3f + side * (2.6f * bend);
        Vector2 end = elbow + axis * 3.1f + side * (2f * bend);
        wood.Poly(Bark, opacity, root - axis * 1.5f, elbow - axis * 1.1f, end, elbow + axis * 1.55f,
            root + axis * 2.4f);
        wood.Bar(elbow, end, .55f, Shoot, opacity);
        wood.Bar(root, elbow, .72f, Sapwood, opacity);
    }

    /// <summary>只在真实枝尖下压一块短影，并在身侧露出一小段切面。</summary>
    /// <param name="point">枝条已经搭到的身侧位置。</param>
    /// <param name="forward">搭向人物的方向。</param>
    /// <param name="age">触身后的世界秒数。</param>
    private void PaintTouch(Vector3 point, Vector2 forward, float age)
    {
        Vector2 toe = Pixel(point), cut = Raised(point), axis = new(forward.x, -forward.y);
        float press = 1f - Mathf.Clamp01(age / .15f);
        ground.Disc(toe, 3f + press, 1.65f, Bark, .53f);
        ground.Bar(toe - axis * 3.2f, toe + axis, .68f, Grain, .61f + .33f * press);
        contact.Bar(cut - axis * 2.8f, cut + axis * .45f, 1.35f, Bark);
        contact.Bar(cut - axis * 2.1f + Vector2.down * .30f, cut + axis * .25f, .64f,
            press > .35f ? Cut : Grain);
    }

    /// <summary>在真实止步处画两道短擦痕，提前受阻时形成较短的钝横边。</summary>
    /// <param name="stop">实际停步脚点。</param>
    /// <param name="forward">从施术者到人物的方向。</param>
    /// <param name="recovery">从确认止点起的松枝进度。</param>
    /// <param name="blocked">是否被挡面提前截停。</param>
    private void PaintStop(Vector2 stop, Vector2 forward, float recovery, bool blocked)
    {
        Vector2 at = Pixel(stop);
        Vector2 axis = new(-forward.x, forward.y), side = new(-axis.y, axis.x);
        float fade = 1f - Mathf.Clamp01(recovery);
        float length = blocked ? 3.9f : 5.5f;
        for (int lane = -1; lane <= 1; lane += 2)
        {
            Vector2 end = at + side * (3.25f * lane);
            Vector2 tail = end - axis * (length * (.65f + .35f * fade));
            ground.Bar(tail, end, 1.35f, Bark, fade);
            ground.Bar(Vector2.Lerp(tail, end, .36f), end, .65f, blocked ? Sapwood : Grain, fade);
            if (blocked) ground.Bar(end - side, end + side, .68f, Cut, fade * fade);
        }
    }

    /// <summary>对齐实际世界位置，再清空这张画层。</summary>
    /// <param name="canvas">本帧要更新的画层。</param>
    private void Open(PixelWorldCanvas canvas)
    {
        canvas.Place(centre, false);
        canvas.Clear();
    }

    /// <summary>把地面世界位置转换成向下编号的像素位置。</summary>
    /// <param name="point">实际地图位置。</param>
    private Vector2 Pixel(Vector2 point) =>
        new(Size * .5f + (point.x - centre.x) * Density, Size * .5f + (centre.y - point.y) * Density);

    /// <summary>在画面中按枝体实际高度抬起，地面影仍留在脚下。</summary>
    /// <param name="point">带有高度的枝身位置。</param>
    private Vector2 Raised(Vector3 point) => Pixel((Vector2)point + Vector2.up * point.z);

    /// <summary>施放结束、异常中断或换世界时释放全部画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        wood.Dispose();
        contact.Dispose();
    }
}
