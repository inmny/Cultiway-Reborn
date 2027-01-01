using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BackBladeCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画一片钝背厚、开锋偏一侧的暗钢。亮棱只在反手抖开时短亮。</summary>
internal sealed class BackBladeDrawing : IDisposable
{
    /// <summary>画布边长及每地格的像素数。</summary>
    private const int Size = 80;
    private const float Density = 16f;

    /// <summary>保留脚下投影和原版人物遮挡所用的画层和脚位。</summary>
    private readonly PixelWorldCanvas canvas;
    private Vector3 foot;
    private Vector2 anchor;
    private readonly float shoulder;
    private readonly Vector2 reverse;

    /// <summary>同一刃面的上下两圈投影，逐帧用判定的真实刃面填入。</summary>
    private readonly Vector2[] top = new Vector2[Outline.Length];
    private readonly Vector2[] bottom = new Vector2[Outline.Length];

    /// <summary>在脚位建立小画布，保留原版人物和影子的独立显示。</summary>
    /// <param name="parent">当前世界的特效根物件。</param>
    /// <param name="foot">人物实际脚位。</param>
    /// <param name="shoulder">原版人物的抬手高度。</param>
    /// <param name="reverse">唯一出刃方向。</param>
    internal BackBladeDrawing(Transform parent, Vector3 foot, float shoulder, Vector2 reverse)
    {
        this.shoulder = shoulder;
        this.reverse = reverse;
        canvas = new PixelWorldCanvas(parent, "反锋 · 暗钢与折边", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        Place(foot, false);
    }

    internal void Place(Vector3 next, bool atHeight)
    {
        foot = next;
        anchor = (Vector2)foot + (atHeight ? Vector2.up * foot.z : Vector2.zero);
        canvas.Place(anchor, false);
    }

    /// <summary>先画实钢面，随后仅从已确认的碰点抖落少量折屑。</summary>
    /// <param name="blade">推进中或第一次接触时的实刃。</param>
    /// <param name="opening">刃从肩部向外抖开的比例。</param>
    /// <param name="after">第一次接触或挥空后的秒数，未结束时为负。</param>
    /// <param name="end">真实触点，挥空时为刃尖。</param>
    internal void Draw(in AbilityCapsule blade, float opening, float after, Contact end)
    {
        canvas.Clear();
        if (after < .146f) DrawSteel(blade, opening, after);
        if (after >= 0f && (end.Phase != null || end.Target != 0)) DrawBreak(end, after);
        ClearFootprint();
        canvas.Publish();
    }

    /// <summary>用侧壁撑住厚度，先露不对称的暗面，再沿短斜尖抖出窄亮边。</summary>
    /// <param name="blade">与接触共用的刃面顶点。</param>
    /// <param name="opening">抖开的比例。</param>
    /// <param name="after">停止推进后的秒数。</param>
    private void DrawSteel(in AbilityCapsule blade, float opening, float after)
    {
        var pose = blade.Prism.Pose;
        int count = Outline.Length;
        float collapse = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.027f, .146f, after));
        float alpha = (1f - collapse) * Mathf.Lerp(.78f, 1f, opening);
        canvas.ShadowEdge(blade.A, Vector3.Lerp(Tip(blade), blade.A, collapse * .69f),
            Mathf.Lerp(.055f, .31f, opening), alpha);
        float shine = after < 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .84f, opening)) :
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, .076f, after));
        for (int index = 0; index < count; index++)
        {
            top[index] = Project(Vector3.Lerp(pose.Vertex(index + count), blade.A, collapse * .69f));
            bottom[index] = Project(Vector3.Lerp(pose.Vertex(index), blade.A, collapse * .86f));
        }

        canvas.Poly("#28272b", alpha, bottom);
        for (int index = 0; index < count; index++)
        {
            int next = (index + 1) % count;
            canvas.Poly(index is 2 or 3 ? "#423332" : "#312c2e", alpha,
                bottom[index], bottom[next], top[next], top[index]);
        }

        Vector2 heel = Vector2.Lerp(top[0], top[5], .22f);
        Vector2 ridge = Vector2.Lerp(top[2], top[4], Mathf.Lerp(.37f, .61f, opening) - .16f * collapse);
        Vector2 bevel = Vector2.Lerp(top[2], top[4], .80f);
        Vector2 bend = Vector2.Lerp(top[1], top[5], .72f);
        canvas.Poly("#383439", alpha, top);
        canvas.Poly("#60504e", alpha, top[0], top[1], top[2], ridge, bend, heel);
        canvas.Poly("#8c6c53", alpha, heel, bend, ridge, top[3], bevel, Vector2.Lerp(heel, top[5], .72f));
        canvas.Poly("#bd9367", alpha * (.63f + .37f * shine), Vector2.Lerp(heel, top[5], .72f),
            bevel, top[3], top[4], top[5]);
        for (int j = 1; j < 5; j++)
        {
            float u = j*.19f;
            var root = Vector2.Lerp(heel, ridge, u);
            var tip = Vector2.Lerp(top[5], bevel, u);
            canvas.Bar(root, Vector2.Lerp(root,tip,.73f), .59f, "#493441", alpha);
            canvas.Bar(root, Vector2.Lerp(root,tip,.49f), .26f, "#f1bc71", alpha*shine);
        }
        Brushwork.Hilt(canvas,heel,top[3],opening*5,alpha,Pigment.Steel);
        // 沿背刃挂住一枚内弯倒钩，转到身后时才完全露出。
        var hook=Vector2.Lerp(bevel,heel,.31f);
        var across=Vector2.Perpendicular((bevel-heel).normalized);
        Brushwork.Scute(canvas,bevel,hook+across*(opening*6f),2.43f,Pigment.Jade,alpha);
        if (shine > .06f)
            canvas.Poly("#f4dfb2", alpha * shine, Vector2.Lerp(top[5], bevel, .44f), bevel,
                top[3], Vector2.Lerp(top[3], top[4], .33f), Vector2.Lerp(top[4], top[5], .46f));
    }

    /// <summary>在真实碰点压出短窄断面，碎屑从截面弹回到来路一侧。</summary>
    /// <param name="end">实际碰人的位置或真实挡面。</param>
    /// <param name="after">碰后经过的世界秒数。</param>
    private void DrawBreak(Contact end, float after)
    {
        Vector2 normal = ((Vector2)end.Normal).normalized;
        if (normal == Vector2.zero) normal = reverse;
        Vector2 tangent = new(-normal.y, normal.x);
        float flash = 1f - Mathf.InverseLerp(.012f, .068f, after);
        if (flash > 0f)
        {
            Vector2 tip = Project(end.Point);
            Vector2 cut = Project(end.Point - (Vector3)normal * .095f);
            Vector2 span = new Vector2(tangent.x, -tangent.y) * 2.5f;
            canvas.Poly("#c69c72", flash, tip, cut + span, cut - span * .68f);
            canvas.Poly("#fff0cf", flash, tip, cut + span * .42f, cut - span * .26f);
        }

        for (int index = 0; index < 3; index++)
        {
            float delay = .018f + index * .014f;
            float life = Mathf.InverseLerp(delay, .154f + index * .017f, after);
            if (after < delay || life >= 1f) continue;
            float drift = life * (2f - life);
            Vector2 offset = -normal * (.095f + (.23f + index * .044f) * drift) +
                             tangent * ((index - .79f) * (.06f + .17f * drift));
            Vector3 point = end.Point + (Vector3)offset;
            point.z = Mathf.Max(foot.z, point.z + (.20f + index * .031f) * life - .51f * life * life);
            Vector2 pixel = Project(point);
            canvas.Box(pixel.x, pixel.y, index == 0 ? 2f : 1f, 1f,
                life < .34f ? "#dfbd92" : "#7b614e", 1f - life);
        }
    }

    /// <summary>脚下这一小块保持透明，原版投影和落脚处始终能读出来。</summary>
    private void ClearFootprint()
    {
        int centre = Size / 2;
        float width = Density * Mathf.Max(.24f, shoulder * .65f);
        float height = Density * Mathf.Max(.15f, shoulder * .36f);
        canvas.Cut(new Vector4(centre + .5f, centre + .5f, width, height));
    }

    /// <summary>把实际离地高度沿原版画面的上方投影。</summary>
    /// <param name="point">地图实点和它的离地高度。</param>
    private Vector2 Project(Vector3 point) =>
        new(Size * .5f + (point.x - anchor.x) * Density, Size * .5f - (point.y + point.z - anchor.y) * Density);

    /// <summary>退出时交还本次的世界画层。</summary>
    public void Dispose() => canvas.Dispose();
}
