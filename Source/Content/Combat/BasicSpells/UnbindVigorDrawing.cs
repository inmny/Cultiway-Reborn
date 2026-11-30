using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.UnbindVigorCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>绘制由烟金暖色压紧、再从真实肩侧翻出红边的扁折条。</summary>
internal sealed partial class UnbindVigorDrawing(Transform root) : IDisposable
{
    /// <summary>按接近原版人物的粒度铺像素，留出短火根的余量。</summary>
    private const int Density = 20, Extent = 72;

    /// <summary>烟暗边、暗火根、翻面红、实色金和贴身浅暖色。</summary>
    private const string Soot = "#583335", Coal = "#9A433A", Red = "#D35940", Ember = "#E7854D",
        Ochre = "#CE9160", Gold = "#F2C38A", Warm = "#FFE1AC";

    /// <summary>独立于原版人物整身图的透明特效层。</summary>
    private readonly PixelWorldCanvas canvas = new(root, "展劲 · 暖火折条",
        RenderSortingLayerNames.EffectsTop_5, 1, Extent, Extent, Density);

    /// <summary>用送片前沿或实际胸肩放置画布，再绘制当前阶段。</summary>
    internal void Draw(Vector3 tip, in StripPose pose, Vector2 incoming, float gather, float travel, float press,
        float settle, bool cleared, bool restored, float scale)
    {
        Vector2 center = Project(press < 0f ? tip : pose.Chest);
        center = new Vector2(Round(center.x * Density), Round(center.y * Density)) / Density;
        canvas.Place(center, false);
        canvas.Clear();

        float size = Clamp(pose.Height, .65f, 1.75f) * Density;
        float age = Max(0f, settle);
        float visibility = settle < 0f || cleared ? 1f : 1f - SmoothStep(0f, 1f, age / EmptyTime);
        if (press < 0f)
            DrawFlight(OnCanvas(tip, center), size, visibility, gather, travel, incoming, pose.Outward);
        else
            DrawFold(OnCanvas(pose.Chest, center), OnCanvas(pose.Shoulder, center), size, visibility,
                pose, press, settle, cleared, restored);
        canvas.Publish();
        if (scale > 1f) DrawGrand(tip, pose, incoming, gather, press >= 0f, settle, cleared, scale);
        else ClearGrand();
    }

    public void Dispose()
    {
        canvas.Dispose();
        ClearGrand();
    }

    /// <summary>把原版世界的纵深与离地高度合成屏幕纵坐标。</summary>
    /// <param name="point">地图点和离地高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>在已对齐原版相机的画布上定位正在移动的实际挂点。</summary>
    /// <param name="point">实际挂点。</param>
    /// <param name="center">已经对齐像素的画布中心。</param>
    private static Vector2 OnCanvas(Vector3 point, Vector2 center)
    {
        Vector2 delta = Project(point) - center;
        return Vector2.one * (Extent * .5f) + new Vector2(delta.x, -delta.y) * Density;
    }

    /// <summary>送片先压成窄折，途中翻出一块斜金面，抵胸前收短。</summary>
    /// <param name="front">薄片前沿。</param>
    /// <param name="size">人物大小对应的像素数。</param>
    /// <param name="opacity">空收时的回暗程度。</param>
    private void DrawFlight(Vector2 front, float size, float opacity, float gather, float travel,
        Vector2 incoming, Vector2 outward)
    {
        gather = SmoothStep(0f, 1f, gather);
        float turn = Sin(travel * PI);
        float arrival = SmoothStep(0f, 1f, InverseLerp(.62f, 1f, travel));
        Vector2 along = new Vector2(incoming.x, -incoming.y * .72f).normalized;
        Vector2 towardChest = new Vector2(-outward.x, outward.y);
        along = Vector2.Lerp(along, towardChest, arrival * .8f).normalized;
        Vector2 upper = new Vector2(-along.y, along.x);
        if (upper.y > 0f) upper = -upper;
        float length = size * (Lerp(.19f, .56f, gather) + turn * .21f - arrival * .21f);
        float width = size * (Lerp(.05f, .14f, gather) + turn * .085f);
        float ink = gather * opacity;
        Vector2 heel = front - along * length;
        Vector2 seam = front - along * (length * .32f) + upper * (width * .16f);
        Vector2 lip = front - along * (length * .39f) + upper * width;
        Vector2 point = heel + along * (length * .16f) + upper * (width * .43f);
        Vector2 low = front - along * (length * .29f) - upper * (width * .43f);

        canvas.Poly(Soot, ink, front, lip, point, heel, heel + along * (length * .35f) - upper * width, low);
        canvas.Poly(Coal, ink, front, seam, point, heel + along * (length * .25f), low);
        canvas.Poly(Ochre, ink, front, lip, point, seam);
        canvas.Poly(Gold, ink, front, lip, Vector2.Lerp(lip, point, .55f), seam);
        if (travel is > .15f and < .82f)
            canvas.Box(heel.x - 1f, heel.y + 1f, 2f, 1f, Red, ink * turn);
    }

    /// <summary>贴身时把亮面压在胸肩之间，确认解除后才翻出肩外的红色背面。</summary>
    /// <param name="body">当拍胸前挂点。</param>
    /// <param name="joint">当拍受术者肩部挂点。</param>
    /// <param name="size">人物大小对应的像素数。</param>
    /// <param name="opacity">空收时的回暗程度。</param>
    /// <param name="age">结算后经过的世界秒数。</param>
    private void DrawFold(Vector2 body, Vector2 joint, float size, float opacity, in StripPose pose,
        float progress, float settle, bool cleared, bool restored)
    {
        Vector2 outward = pose.Outward;
        float side = pose.Side;
        float age = Max(0f, settle);
        Vector2 away = new(outward.x, -outward.y);
        Vector2 up = new(outward.y * side, -outward.x * side);
        float press = SmoothStep(0f, 1f, progress);
        float peel = cleared ? SmoothStep(0f, 1f, age / .17f) : 0f;
        float burn = cleared ? SmoothStep(0f, 1f, InverseLerp(.12f, PeelTime, age)) : 0f;
        float width = size * Lerp(.20f, .12f, press);
        Vector2 clasp = body - away * (size * Lerp(.12f, .14f, press));
        Vector2 crease = Vector2.Lerp(body, joint, .73f);
        Vector2 edge = joint + away * (size * Lerp(.10f, .64f, peel)) +
            up * (size * Lerp(.02f, .28f, peel));
        edge = Vector2.Lerp(edge, joint, burn * .72f);
        float chestInk = opacity * (1f - SmoothStep(0f, 1f, age / .15f));
        if (cleared || settle >= 0f) chestInk *= 1f - peel;
        canvas.Poly(Soot, chestInk, clasp + up * width * .48f, crease + up * width, joint,
            crease - up * width * .56f, clasp - up * width * .66f);
        canvas.Poly(Ochre, chestInk, clasp, crease, joint, crease - up * width * .42f, clasp - up * width * .38f);
        canvas.Poly(Gold, chestInk, clasp, clasp + up * width * .30f, crease + up * width * .72f, joint, crease);
        canvas.Bar(Vector2.Lerp(clasp, body, .35f), crease + up * width * .29f, .7f, Warm, chestInk * .92f);

        float outerInk = cleared ? 1f - burn : opacity;
        float full = width * (1f + 1.24f * peel) * (1f - .80f * burn);
        Vector2 ridge = Vector2.Lerp(joint, edge, .55f) + up * full * .36f;
        Vector2 notch = Vector2.Lerp(joint, edge, .71f) - up * full * .30f;
        canvas.Poly(Soot, outerInk, crease, joint + up * full * .69f, edge,
            notch, joint - up * full * .64f);
        canvas.Poly(Coal, outerInk, crease, ridge, edge, notch, joint - up * full * .44f);
        canvas.Poly(cleared ? Red : Ochre, outerInk, joint + up * full * .54f, edge, ridge, crease);
        if (!cleared) return;

        canvas.Poly(Ember, outerInk * peel, joint + up * full * .38f, edge, ridge);
        DrawFireRoot(joint, away, up, size, age, outerInk);
        if (restored) DrawWarmPulse(body, up, away, size, age);
    }

    /// <summary>确实回暖时，两枚暖色折片向胸口聚拢，方向与向外剥离的火条相反。</summary>
    /// <param name="body">当拍胸前挂点。</param>
    /// <param name="up">随身体转动的上方。</param>
    /// <param name="away">从肩往外的方向。</param>
    /// <param name="size">人物大小对应的像素数。</param>
    /// <param name="age">确认解除后经过的世界秒数。</param>
    private void DrawWarmPulse(Vector2 body, Vector2 up, Vector2 away, float size, float age)
    {
        float progress = Clamp01(age / .26f);
        float alpha = Sin(PI * progress);
        float span = size * Lerp(.29f, .03f, progress);
        for (int direction = -1; direction <= 1; direction += 2)
        {
            Vector2 arm = away * direction;
            Vector2 point = body + arm * span - up * size * .15f;
            Vector2 lip = point + arm * size * .12f;
            canvas.Poly(Coal, alpha, point, lip + up * size * .10f, lip - up * size * .10f);
            canvas.Poly(Warm, alpha, point, lip + up * size * .06f, lip - up * size * .06f);
        }
    }

    /// <summary>在翻开的内折留一截短火根，余屑从肩缘先后脱开。</summary>
    /// <param name="root">实际肩外折点。</param>
    /// <param name="away">从肩往外的方向。</param>
    /// <param name="up">随身体转动的上方。</param>
    /// <param name="size">人物大小对应的像素数。</param>
    /// <param name="age">确认解除后经过的世界秒数。</param>
    /// <param name="opacity">翻面回暗的程度。</param>
    private void DrawFireRoot(Vector2 root, Vector2 away, Vector2 up, float size, float age, float opacity)
    {
        float lick = Sin(PI * Clamp01(age / .19f));
        Vector2 heel = root - away * (size * .09f);
        Vector2 tipFire = root + away * (size * .33f) + up * (size * (.06f + .16f * lick));
        Vector2 kink = Vector2.Lerp(heel, tipFire, .60f) + up * (size * .07f);
        canvas.Poly(Coal, opacity * lick, heel, root + up * (size * .13f), kink, tipFire,
            root + away * (size * .20f) - up * (size * .10f));
        canvas.Poly(Ember, opacity * lick, root, kink, tipFire, root + away * (size * .16f));
        for (int index = 0; index < 3; index++)
        {
            float drift = InverseLerp(.065f + .03f * index, .28f + .02f * index, age);
            Vector2 mote = root + size * (away * (.27f + drift * (.53f + .12f * index)) +
                up * (.07f + .09f * index + drift * (.14f + .07f * index)));
            float ink = SmoothStep(0f, 1f, drift * 5f) * (1f - drift);
            canvas.Box(mote.x, mote.y, index == 0 ? 2f : 1f, 1f, index == 1 ? Coal : Ember, ink);
        }
    }
}
