using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以浅金压面和两片贴地退折表现叩雷的短促冲力。</summary>
internal sealed class ThunderKnockDrawing : IDisposable
{
    /// <summary>根据实际止步原因选择接触闪面和退弧。</summary>
    internal enum Ending
    {
        /// <summary>雷面碰到地面敌人。</summary>
        Contact,

        /// <summary>雷面撞墙、遇到屏障或走到地面边界。</summary>
        Blocked,

        /// <summary>雷面走完行程，自然收尖。</summary>
        Spent
    }

    /// <summary>雷面停止后完成退弧的世界秒数。</summary>
    internal const float Life = .23f;

    /// <summary>局部画布以每格十二像素绘制，跟着在场的雷面移动。</summary>
    private const int Density = 12, Size = 48, Middle = Size / 2;

    /// <summary>从冷暗外缘到浅金实芯的由暗到亮四色。</summary>
    private const string Shade = "#393449", Fold = "#67647D", Gold = "#CA9959", Core = "#FFE5AA";

    /// <summary>固定的地面来向、横向以及当前画布中心。</summary>
    private readonly Vector2 forward, side;
    private Vector2 centre;

    /// <summary>画层及与实际碰撞共用的地面裁剪。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Func<Vector2, bool> openGround;

    /// <summary>把压面放在原版人物脚边的画层上。</summary>
    /// <param name="root">本次世界的特效根节点。</param>
    /// <param name="direction">施放的真实地面来向。</param>
    /// <param name="openGround">地面是否允许雷面经过。</param>
    internal ThunderKnockDrawing(Transform root, Vector2 direction, Func<Vector2, bool> openGround)
    {
        forward = direction;
        side = new Vector2(-direction.y, direction.x);
        this.openGround = openGround;
        canvas = new PixelWorldCanvas(root, "叩雷 · 压面", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
    }

    /// <summary>脚前轻收并压亮，随后沿实际的水平前缘弹出。</summary>
    /// <param name="origin">本次在地面推出的位置。</param>
    /// <param name="head">实际前缘的轴心和固定高度。</param>
    /// <param name="span">当时沿横向的轴长一半。</param>
    /// <param name="radius">当时前缘圆边的半径。</param>
    /// <param name="charge">从起势到推出的进度。</param>
    /// <param name="age">离手后的世界秒数，起势时为负。</param>
    /// <param name="spread">本次前缘宽度对应的展开程度。</param>
    internal void Travel(Vector2 origin, Vector3 head, float span, float radius, float charge, float age, float spread)
    {
        StartFrame(head);
        if (age < 0f)
        {
            float gather = Mathf.Clamp01(charge);
            DrawFace(origin + forward * Mathf.Lerp(.32f, .19f, gather), .24f, Mathf.Lerp(.13f, .30f, gather) * spread,
                .065f, .065f, gather * .6f, 0f);
        }
        else if (radius > 0f)
        {
            float distance = Vector2.Dot((Vector2)head - origin, forward);
            float press = 1f - Mathf.SmoothStep(0f, 1f, age / .12f);
            float depth = Mathf.Min(distance + .07f, .47f + .18f * press);
            float crease = Mathf.Sin(age * 22f) * .13f;
            DrawFace(head, depth, span + radius, radius, head.z * .72f, 1f, crease);
        }

        PublishGround();
    }

    /// <summary>在真实止点压住一拍，再让两片折面错开退向来路。</summary>
    /// <param name="point">真实的受术者或阻挡面触点及高度。</param>
    /// <param name="ending">实际止步原因。</param>
    /// <param name="progress">这次退弧的进度。</param>
    /// <param name="spread">实际雷面的展开程度。</param>
    internal void Finish(Vector3 point, Ending ending, float progress, float spread)
    {
        StartFrame(point);
        if (ending == Ending.Spent)
        {
            float fold = PixelMotion.EaseOut(progress);
            DrawFace((Vector2)point - forward * (.15f + .27f * fold), .49f - .34f * fold, (.55f - .45f * fold) * spread,
                .15f * (1f - fold), point.z * .6f * (1f - fold), (1f - progress) * .84f, 0f);
        }
        else
        {
            bool blocked = ending == Ending.Blocked;
            if (blocked) point.z = Mathf.Min(point.z, .055f);
            DrawRecoil(point, 1f, progress, blocked ? .52f : .73f, spread);
            DrawRecoil(point, -1f, Mathf.Clamp01(progress * 1.18f), blocked ? .42f : .62f, spread);

            float press = 1f - Mathf.SmoothStep(0f, 1f, (progress - .08f) / .24f);
            if (press > 0f)
                DrawFace(point, .60f - .12f * progress, (blocked ? .44f : .49f) * spread, 0f, point.z, press, -.07f);
        }
        PublishGround();
    }

    /// <summary>压面的厚底落在脚边，浅金前唇和偏心折面交代运动方向。</summary>
    /// <param name="head">前缘轴心的地面投影。</param>
    /// <param name="depth">从前缘向后能看见的厚度。</param>
    /// <param name="width">压面的实际半宽。</param>
    /// <param name="nose">前缘在轴心以外的深度。</param>
    /// <param name="lift">可见亮面的离地高度。</param>
    /// <param name="alpha">这一拍的整体覆盖程度。</param>
    /// <param name="crease">内侧亮褶的小幅变化。</param>
    private void DrawFace(Vector2 head, float depth, float width, float nose, float lift, float alpha, float crease)
    {
        Vector2 At(float ahead, float across, float height = 0f) => Screen(head, ahead, across * width, lift * height);

        canvas.Poly(Shade, alpha, At(-depth * .19f, -.98f, .22f), At(nose * .42f, -.70f, .78f),
            At(nose, -.39f, 1f), At(nose, .49f, 1f), At(nose * .29f, .86f, .70f),
            At(-depth * .24f, .98f, .26f), At(-depth * .63f, .76f), At(-depth, .13f + crease),
            At(-depth * .69f, -.28f), At(-depth * .84f, -.62f));
        canvas.Poly(Fold, alpha, At(-depth * .16f, -.90f, .27f), At(nose, -.37f, 1f), At(nose, .47f, 1f),
            At(-depth * .20f, .89f, .35f), At(-depth * .55f, .69f), At(-depth * .86f, .12f + crease, .16f),
            At(-depth * .41f, -.29f, .27f), At(-depth * .69f, -.58f, .12f));
        canvas.Poly(Gold, alpha, At(nose * .14f, -.80f, .65f), At(nose, -.34f, 1f), At(nose, .43f, 1f),
            At(nose * .21f, .74f, .69f), At(-depth * .42f, .59f, .46f), At(-depth * .69f, .12f + crease, .44f),
            At(-depth * .28f, -.27f, .56f), At(-depth * .52f, -.58f, .34f));
        canvas.Poly(Core, alpha, At(-depth * .06f, -.67f, .72f),
            At(nose - depth * .045f, -.32f, .94f), At(nose - depth * .04f, .39f, .94f),
            At(-depth * .08f, .62f, .67f), At(-depth * .31f, .46f, .57f),
            At(-depth * .52f, .13f + crease, .54f), At(-depth * .21f, -.25f, .66f),
            At(-depth * .35f, -.51f, .46f));
    }

    /// <summary>单片折面先离开中缝向后滑，再收窄露出冷边。</summary>
    /// <param name="touch">从真实接触点起步。</param>
    /// <param name="wing">回弧展开的一侧。</param>
    /// <param name="progress">单片弧的退光进度。</param>
    /// <param name="distance">单片弧最多退回的距离。</param>
    /// <param name="spread">实际雷面的展开程度。</param>
    private void DrawRecoil(Vector3 touch, float wing, float progress, float distance, float spread)
    {
        float slide = PixelMotion.EaseOut(progress);
        float back = .04f + distance * slide;
        float across = .025f + .18f * slide;
        float reach = .52f - .15f * slide;
        float thickness = .60f - .43f * slide;
        float lift = touch.z * (1f - slide) * .78f;
        float alpha = 1f - Mathf.SmoothStep(0f, 1f, progress);
        Vector2 At(float depth, float width) => Screen(touch, -back - depth * thickness, (across + width * reach) * wing * spread, lift);

        canvas.Poly(Shade, alpha, At(.68f, 0f), At(.18f, .09f), At(0f, .34f), At(.13f, .60f),
            At(.39f, .82f), At(.89f, 1f), At(.83f, .67f), At(1f, .46f), At(.74f, .29f));
        canvas.Poly(Fold, alpha, At(.20f, .10f), At(.02f, .34f), At(.17f, .59f), At(.44f, .81f),
            At(.79f, .91f), At(.66f, .62f), At(.87f, .45f), At(.61f, .30f), At(.55f, .04f));
        canvas.Poly(Gold, alpha, At(.20f, .14f), At(.04f, .34f), At(.19f, .59f), At(.59f, .81f),
            At(.52f, .54f), At(.71f, .44f), At(.48f, .29f), At(.48f, .10f));
        float shine = 1f - Mathf.SmoothStep(0f, 1f, (progress - .17f) / .39f);
        canvas.Poly(Core, alpha * shine, At(.19f, .19f), At(.06f, .34f), At(.19f, .57f),
            At(.42f, .66f), At(.39f, .48f), At(.52f, .43f), At(.36f, .31f), At(.36f, .15f));
    }

    /// <summary>围绕当前真正的雷面或接触点清出一帧。</summary>
    /// <param name="point">当前画面使用的世界中心附近位置。</param>
    private void StartFrame(Vector2 point)
    {
        centre = new Vector2(Mathf.Round(point.x * Density), Mathf.Round(point.y * Density)) / Density;
        canvas.Place(centre, false);
        canvas.Clear();
    }

    /// <summary>用地面来向和短暂的抬高量投到原版俯视画布。</summary>
    /// <param name="point">形状所在的地面锚点。</param>
    /// <param name="ahead">沿行进轴的距离。</param>
    /// <param name="across">沿横向的距离。</param>
    /// <param name="height">离地显示高度。</param>
    private Vector2 Screen(Vector2 point, float ahead, float across, float height)
    {
        Vector2 delta = point - centre + forward * ahead + side * across;
        return new Vector2(Middle + delta.x * Density, Middle - (delta.y + height) * Density);
    }

    /// <summary>裁去压进实心格的像素，把余形留在接触点可见的一侧。</summary>
    private void PublishGround()
    {
        canvas.CutTiles(centre, openGround);
        canvas.Publish();
    }

    /// <summary>余形结束或退出时回收画布。</summary>
    public void Dispose() => canvas.Dispose();
}
