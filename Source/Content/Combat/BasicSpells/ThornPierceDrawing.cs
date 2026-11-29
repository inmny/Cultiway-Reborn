using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版人物脚边画出裂皮、针状木芯和折断后分离的木屑。</summary>
internal sealed class ThornPierceDrawing : IDisposable
{
    /// <summary>分辨率按原版人物附近的地块配置。</summary>
    private const int DefaultSize = 88;
    private const float Density = 14f;

    /// <summary>从深树皮、苔色皮边到新露出的暖白木芯。</summary>
    private const string Ink = "#33241e", Bark = "#65432d", Rind = "#8c633d", Moss = "#736943",
        Wood = "#c79451", Core = "#e1b773", Fresh = "#ffe2a2";

    /// <summary>画在原版人物身后的单张临时画布，以及与实际枝身相同的朝向。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Vector2 forward, across;
    private readonly int seed, size;

    /// <summary>实际木楔长度、枝身和接触面的半宽。</summary>
    private readonly float reach, bodyWidth, pointWidth;

    /// <summary>画布中心、实际脚点和接触处短促弹出的木屑。</summary>
    private Vector2 centre;
    private Vector3 foot;
    private readonly List<(Vector3 Point, float At)> touches = new(3);

    /// <summary>准备贴地的画层，人物由原版完整绘制。</summary>
    /// <param name="parent">当前原版施放场景。</param>
    /// <param name="forward">实际伸枝方向。</param>
    /// <param name="across">实际枝身的横轴。</param>
    /// <param name="seed">本次施放固定的纹路种子。</param>
    /// <param name="reach">枝尖可伸出的最大距离。</param>
    /// <param name="bodyWidth">供原版地形裁切的枝身半宽。</param>
    /// <param name="pointWidth">实际接触面的半宽。</param>
    internal ThornPierceDrawing(Transform parent, Vector2 forward, Vector2 across, int seed,
        float reach, float bodyWidth, float pointWidth)
    {
        this.forward = forward;
        this.across = across;
        this.seed = seed;
        this.reach = reach;
        this.bodyWidth = bodyWidth;
        this.pointWidth = pointWidth;
        size = Mathf.Max(DefaultSize, Mathf.CeilToInt((reach + 1.5f) * Density));
        canvas = new PixelWorldCanvas(parent, "穿枝 · 木芯与碎末", RenderSortingLayerNames.Objects_4, -92,
            size, size, Density);
    }

    /// <summary>用确认的触面放置一簇短促碎皮。</summary>
    /// <param name="point">命中或挡面实际接触点。</param>
    /// <param name="at">接触的施放时间。</param>
    internal void Touch(Vector3 point, float at) => touches.Add((point, at));

    /// <summary>先铺阴影和木枝，再画真实接触反馈或折裂余屑。</summary>
    /// <param name="origin">真正出手的原版脚位。</param>
    /// <param name="front">真正到达的枝尖距离。</param>
    /// <param name="time">本次施放已经过的秒数。</param>
    /// <param name="broken">自折断起算的时间，尚未折断时为负值。</param>
    /// <param name="blocked">是否实际碰到挡面。</param>
    internal void Draw(Vector3 origin, float front, float time, float broken, bool blocked)
    {
        foot = origin;
        centre = (Vector2)foot + forward * (reach * .5f);
        canvas.Place(centre, false);
        canvas.Clear();
        if (broken >= 0f)
            DrawBreak(front, broken, blocked);
        else if (front <= ThornPierceCast.RootAt + .035f)
        {
            if (!blocked) DrawSplit(Mathf.Clamp01(time / ThornPierceCast.Windup));
        }
        else
        {
            float root = ThornPierceCast.RootAt;
            canvas.Bar(At(root, 0f, 0f), At(front, 0f, 0f), 2.1f, Ink, .39f);
            DrawBranch(root, front, 0f, 0f, 1f, !blocked, false);
            Barb(front, root + .64f, -.24f, .22f);
            Barb(front, root + 1.39f, .25f, .29f);
            Barb(front, root + 2.42f, -.23f, .19f);
        }

        foreach (var touch in touches)
            DrawTouch(touch.Point, time - touch.At);
        canvas.Publish();
    }

    /// <summary>用两片低矮裂皮交代枝根，短亮纹只留在裂口中。</summary>
    /// <param name="load">裂口张开的程度。</param>
    private void DrawSplit(float load)
    {
        float root = ThornPierceCast.RootAt;
        float open = .065f + .08f * load;
        float edge = root + .1f + .21f * load;
        canvas.Disc(At(root, 0f, 0f), 2.1f, 1.1f, Ink, .42f * load);
        canvas.Poly(Ink, load, At(root, 0f), At(root, -open), At(edge, -open), At(edge - .065f, -.025f));
        canvas.Poly(Bark, load, At(root + .025f, .03f), At(root + .07f, open),
            At(edge - .035f, open * .85f), At(edge, .032f));
        canvas.Bar(At(root + .065f, 0f), At(edge - .025f, 0f), .55f, Core, load);
    }

    /// <summary>用深皮轮廓包住偏亮的木面，枝尖窄而根部厚。断面和撞钝的端部保留可见厚度。</summary>
    /// <param name="start">这一节木枝的起点。</param>
    /// <param name="end">这一节木枝的末点。</param>
    /// <param name="drift">折断后横移的距离。</param>
    /// <param name="lift">折断后离开原枝芯的高度。</param>
    /// <param name="opacity">木枝的可见程度。</param>
    /// <param name="pointed">末端是否仍是完整尖端。</param>
    /// <param name="split">是否已露出新折断面。</param>
    private void DrawBranch(float start, float end, float drift, float lift, float opacity, bool pointed, bool split)
    {
        float length = end - start;
        if (length <= .035f) return;
        float flare = Mathf.InverseLerp(ThornPierceCast.HalfWidth, ThornPierceCast.WedgeHalfWidth, bodyWidth);
        float width = Mathf.Lerp(Mathf.Min(ThornPierceCast.HalfWidth, .12f + length * .20f), bodyWidth, flare);
        float taper = Mathf.Max(.52f, 1f - .55f / length);
        float nose = Mathf.Lerp(pointed ? .025f : .44f, pointWidth / bodyWidth, flare);
        Vector2 Grain(float along, float side) =>
            At(start + along * length, drift + side * width, ThornPierceCast.Lift + lift);

        canvas.Poly(Ink, opacity, Grain(0f, -.48f), Grain(.12f, -1f), Grain(.38f, -.79f),
            Grain(taper, -.69f), Grain(.98f, -nose), Grain(1f, nose * Mathf.Lerp(.50f, 1f, flare)), Grain(taper, .56f),
            Grain(.27f, .84f), Grain(.07f, .65f), Grain(0f, .31f));
        canvas.Poly(Bark, opacity, Grain(.04f, -.37f), Grain(.13f, -.79f), Grain(.34f, -.54f),
            Grain(taper, -.46f), Grain(.96f, -.03f), Grain(taper, .37f), Grain(.26f, .62f), Grain(.06f, .45f));
        canvas.Poly(Rind, opacity, Grain(.14f, -.50f), Grain(.26f, -.40f), Grain(.39f, -.56f),
            Grain(taper, -.38f), Grain(.98f, .02f), Grain(.42f, .08f), Grain(.29f, .27f), Grain(.23f, -.03f));
        canvas.Poly(Moss, opacity, Grain(.09f, .32f), Grain(.22f, .52f), Grain(.32f, .35f), Grain(.48f, .43f),
            Grain(.40f, .22f), Grain(.19f, .17f));
        canvas.Poly(Wood, opacity, Grain(.28f, -.09f), Grain(.40f, -.27f), Grain(.57f, -.04f),
            Grain(taper, -.22f), Grain(.98f, .015f), Grain(.66f, .21f), Grain(.52f, .11f), Grain(.39f, .24f));
        canvas.Poly(Core, opacity, Grain(.49f, .035f), Grain(.66f, -.08f), Grain(.74f, -.23f),
            Grain(.98f, .011f), Grain(.79f, .12f), Grain(.68f, .08f));
        if (pointed)
            canvas.Bar(Grain(.82f, -.06f), Grain(.995f, .007f), .53f, Fresh, opacity);
        if (split || !pointed)
            canvas.Poly(Core, opacity, Grain(.88f, -.25f), Grain(.98f, -nose), Grain(1f, nose * Mathf.Lerp(.50f, 1f, flare)),
                Grain(.94f, .28f), Grain(.95f, .02f), Grain(.87f, -.10f));
    }

    /// <summary>在枝皮上长出一枚向后的短刺。长短和方向各异，出现时仍在实际的窄线内。</summary>
    /// <param name="front">枝尖的实际距离。</param>
    /// <param name="at">短刺连到枝皮的位置。</param>
    /// <param name="side">短刺朝哪一侧以及伸出的距离。</param>
    /// <param name="length">短刺后掠的距离。</param>
    private void Barb(float front, float at, float side, float length)
    {
        float open = Mathf.Clamp01((front - at) / .24f);
        if (open <= 0f) return;
        float sign = Mathf.Sign(side);
        Vector2 root = At(at, sign * .095f);
        Vector2 crest = At(at - .07f, sign * .15f);
        Vector2 tip = At(at - length * open, Mathf.Lerp(sign * .13f, side, open));
        canvas.Poly(Ink, 1f, root, crest, tip, At(at - length - .03f, sign * .11f));
        canvas.Poly(Moss, open, root, Vector2.Lerp(crest, tip, .42f), tip,
            At(at - length * .73f, sign * .14f));
    }

    /// <summary>从实际触点挑出两侧碎皮，短亮芯随接触快速退去。</summary>
    /// <param name="point">真实接触面。</param>
    /// <param name="age">从该接触起算的时间。</param>
    private void DrawTouch(Vector3 point, float age)
    {
        const float life = .115f;
        if (age < 0f || age >= life) return;
        float u = age / life;
        Vector2 at = Project(point);
        Vector2 dir = new(forward.x, -forward.y);
        Vector2 side = new(across.x, -across.y);
        canvas.Bar(at - dir * (2.4f + u * 2f), at + dir * .65f, .7f, Fresh, 1f - u);
        for (int index = 0; index < 3; index++)
        {
            Vector2 chip = at - dir * (u * (index + 1) * 1.7f) + side * (index - 1) * (1f + u * 3.7f);
            canvas.Box(chip.x, chip.y, index == 1 ? 2 : 1, 1, index == 1 ? Core : Bark, 1f - u);
        }
    }

    /// <summary>从枝身实际断处打开缺口，两截退出后只剩少量落下去的木屑。</summary>
    /// <param name="front">真正停住的枝尖位置。</param>
    /// <param name="age">从枝身开始折断起算的时间。</param>
    /// <param name="blocked">撞墙时木屑偏向来路。</param>
    private void DrawBreak(float front, float age, bool blocked)
    {
        float root = ThornPierceCast.RootAt;
        float cut = Mathf.Lerp(root, front, .60f), length = front - root;
        float split = Mathf.Clamp01(age / .085f);
        float opacity = 1f - Mathf.InverseLerp(.027f, .13f, age);
        float gap = (.025f + .08f * split) * Mathf.Min(1f, length);
        if (opacity > 0f && length > .07f)
        {
            DrawBranch(root, cut - gap - split * length * .21f, 0f, -.065f * split, opacity, false, true);
            DrawBranch(cut + gap - (blocked ? .14f : .03f) * split, front - .15f * split,
                .17f * split, .09f * split, opacity, !blocked, false);
            canvas.Bar(At(cut - gap, -.11f), At(cut + gap, .08f), .59f, Fresh,
                1f - Mathf.Clamp01(age / .047f));
        }

        for (int index = 0; index < 10; index++)
        {
            float grain = PixelMotion.Noise(seed, index * 3);
            float drift = PixelMotion.Noise(seed, index * 3 + 1) * 2f - 1f;
            float since = age - (index % 3) * .012f;
            float life = .11f + grain * .103f;
            if (since < 0f || since >= life) continue;
            float weight = since / life;
            float along = (index < 6 ? cut : Mathf.Lerp(cut, front, grain)) +
                (blocked ? -1f : drift) * since * (.8f + 1.5f * grain);
            along = Mathf.Clamp(along, root, blocked ? front : front + .33f);
            float lift = Mathf.Max(0f, .14f + since * (2.5f + grain) - since * since * 15f);
            Vector2 chip = At(along, drift * (.05f + since * 2.3f), lift);
            canvas.Box(chip.x, chip.y, index < 3 && weight < .55f ? 2 : 1, 1,
                weight < .26f && index < 4 ? Core : index % 2 == 0 ? Bark : Rind, 1f - weight);
        }
    }

    /// <summary>从枝身自己的坐标换到原版世界，再换成画布像素。</summary>
    /// <param name="along">距脚点的轴向距离。</param>
    /// <param name="side">距枝芯的横向距离。</param>
    /// <param name="height">相对脚底的高度。</param>
    private Vector2 At(float along, float side, float height = ThornPierceCast.Lift) =>
        Project(foot + (Vector3)(forward * along + across * side) + Vector3.forward * height);

    /// <summary>贴地高度按原版俯视的上移量显示。</summary>
    /// <param name="point">相对真实地面计高的世界点。</param>
    private Vector2 Project(Vector3 point) =>
        new(size * .5f + (point.x - centre.x) * Density, size * .5f - (point.y + point.z - centre.y) * Density);

    /// <summary>施放结束时归还临时画层。</summary>
    public void Dispose() => canvas.Dispose();
}
