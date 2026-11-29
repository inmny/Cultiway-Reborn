using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把实际针身、脚下短影和撞点火星画在原版画面上。</summary>
/// <param name="root">本次施放的画层根节点。</param>
/// <param name="size">针身各处的实际尺寸倍率。</param>
/// <param name="length">实际针身全长。</param>
internal sealed class RicochetNeedleDrawing(Transform root, float size, float length) : IDisposable
{
    /// <summary>最后一次接触的像素反馈持续的世界秒数。</summary>
    internal const float ContactLife = .17f;

    /// <summary>每格像素数和小画布的中心。</summary>
    private const int Density = 16, Size = 40;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>针身有钢黑边、冷灰暗面和接近白色的棱光，撞墙的亮屑略带暖色。</summary>
    private const string Ink = "#273139", Steel = "#586772", Bevel = "#A0B2BC", Glint = "#EDF6F5",
        Ember = "#AB643E", Brass = "#F1B572", Hot = "#FFF0D0";

    /// <summary>脚下的影子按地面放置，针身在出手前后可经过原版人物的前后层。</summary>
    private readonly PixelWorldCanvas shadow = new(root, "回针 · 针影", RenderSortingLayerNames.Objects_4, -108,
        Size, Size, Density);
    private readonly PixelWorldCanvas back = new(root, "回针 · 人物后方", RenderSortingLayerNames.Objects_4, -62,
        Size, Size, Density);
    private readonly PixelWorldCanvas front = new(root, "回针 · 人物前方", RenderSortingLayerNames.EffectsTop_5, 1,
        Size, Size, Density);

    /// <summary>两个反弹点与终点分开画，各自在真实触点收光。</summary>
    private Flash? bounceFlash, secondBounceFlash, endFlash;

    /// <summary>一次已经发生的接触及其固定画布。</summary>
    /// <param name="layer">以实际投影点为中心的空气层。</param><param name="normal">墙面朝外方向。</param>
    /// <param name="incoming">实际来向。</param><param name="at">接触发生的世界时点。</param>
    private readonly struct Flash(PixelWorldCanvas layer, Vector2 normal, Vector2 incoming, float at)
    {
        /// <summary>以实际投影点为中心的空气层。</summary>
        internal readonly PixelWorldCanvas Layer = layer;
        /// <summary>墙面朝外方向，触敌时为零。</summary>
        internal readonly Vector2 Normal = normal;
        /// <summary>针身的实际来向。</summary>
        internal readonly Vector2 Incoming = incoming;
        /// <summary>接触发生的世界时点。</summary>
        internal readonly float At = at;
    }

    /// <summary>撞墙时固定火星位置，针身反射后火星仍从原触点飞出。</summary>
    /// <param name="point">墙面撞点的原版投影。</param><param name="normal">实际墙面向外的方向。</param>
    /// <param name="incoming">针身实际来向。</param><param name="at">实际撞墙时点。</param>
    /// <param name="reflection">反弹顺序，从零开始。撞停时为负数。</param>
    internal void TouchWall(Vector2 point, Vector2 normal, Vector2 incoming, float at, int reflection)
    {
        var flash = new Flash(ContactLayer(point), normal, incoming, at);
        if (reflection == 0) bounceFlash = flash;
        else if (reflection == 1) secondBounceFlash = flash;
        else endFlash = flash;
    }

    /// <summary>触敌反馈只在实体相交后出现。</summary>
    /// <param name="point">触身点的原版投影。</param><param name="incoming">针身实际来向。</param>
    /// <param name="at">实际触身时点。</param>
    internal void TouchEnemy(Vector2 point, Vector2 incoming, float at) =>
        endFlash = new Flash(ContactLayer(point), Vector2.zero, incoming, at);

    /// <summary>在触点建立短时画层，画布不会跟随飞行中的针。</summary>
    /// <param name="point">确定的原版投影点。</param>
    private PixelWorldCanvas ContactLayer(Vector2 point)
    {
        var layer = new PixelWorldCanvas(root, "回针 · 接触", RenderSortingLayerNames.EffectsTop_5, 2,
            Size, Size, Density);
        layer.Place(point, false);
        return layer;
    }

    /// <summary>按实际针心绘制厚针身和地面影子，只在已经走过的当前直段上留短痕。</summary>
    /// <param name="centre">碰撞求出的针身中心。</param><param name="direction">当前飞行直段的方向。</param>
    /// <param name="time">本帧的施放时间。</param><param name="visible">针身是否仍成形或飞行。</param>
    /// <param name="released">针是否已经离手。</param><param name="legAt">当前直段实际开始时点。</param>
    /// <param name="speed">针沿直段的真实速度。</param><param name="releaseAt">实际离手时点。</param>
    /// <param name="height">针心离原版地面的真实高度。</param>
    internal void Draw(Vector3 centre, Vector2 direction, float time, bool visible, bool released,
        float legAt, float speed, float releaseAt, float height)
    {
        shadow.Clear();
        back.Clear();
        front.Clear();
        if (visible)
        {
            shadow.Place(centre, false);
            Vector2 air = (Vector2)centre + Vector2.up * height;
            back.Place(air, false);
            front.Place(air, false);

            Vector2 axis = ScreenDirection(direction) * Density;
            float form = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.012f, releaseAt, time));
            float half = length * .5f * Mathf.Lerp(.42f, 1f, form);
            float opacity = Mathf.InverseLerp(.012f, .07f, time);
            float trail = Mathf.Clamp((time - legAt) * speed - half, 0f, .40f);
            bool behind = direction.y > .28f && time < releaseAt + .055f;
            PixelWorldCanvas layer = behind ? back : front;
            if (released)
            {
                shadow.Bar(Middle - axis * half, Middle + axis * half, 1.1f, Ink, .31f / (1f + Mathf.Max(0f, height)));
                if (trail > 0f)
                    layer.Bar(Middle - axis * (half + trail), Middle - axis * (half + trail * .28f),
                        .62f, Bevel, .43f);
            }
            PaintNeedle(layer, axis * size, half / size, opacity);
        }
        shadow.Publish();
        back.Publish();
        front.Publish();
        PaintContact(ref bounceFlash, time);
        PaintContact(ref secondBounceFlash, time);
        PaintContact(ref endFlash, time);
    }

    /// <summary>把短锋、厚钢面、暗尾和窄反光连成一枚容易辨认的实体针。</summary>
    /// <param name="layer">针本帧所在的人物前后层。</param><param name="axis">每格像素数换算后的方向。</param>
    /// <param name="half">实际针长的一半。</param><param name="opacity">蓄势时针身的显现程度。</param>
    private static void PaintNeedle(PixelWorldCanvas layer, Vector2 axis, float half, float opacity)
    {
        Vector2 side = new(-axis.y, axis.x);
        if (side.y > 0f || side.y == 0f && side.x < 0f) side = -side;
        Vector2 tip = Middle + axis * half, heel = Middle - axis * half;
        Vector2 shoulder = Vector2.Lerp(tip, heel, .20f);
        const float width = RicochetNeedleCast.Radius;
        layer.Poly(Ink, opacity, tip, shoulder + side * width, heel + axis * .10f + side * .091f,
            heel + side * .04f, heel - side * .04f, heel + axis * .10f - side * .091f, shoulder - side * width);
        layer.Poly(Steel, opacity, tip - axis * .045f, shoulder - side * .086f,
            heel + axis * .102f - side * .050f, heel + axis * .065f,
            Vector2.Lerp(shoulder, heel, .53f) + side * .050f);
        layer.Poly(Bevel, opacity, tip - axis * .035f, shoulder + side * .095f,
            Vector2.Lerp(shoulder, heel, .57f) + side * .063f,
            Vector2.Lerp(shoulder, heel, .48f) - side * .012f, shoulder - side * .022f);
        layer.Bar(tip - axis * .075f, Vector2.Lerp(shoulder, heel, .24f) + side * .066f, .58f, Glint, opacity);
        Vector2 cap = heel + axis * .14f;
        layer.Bar(cap + side * .064f, cap - side * .051f, .52f, Bevel, opacity * .76f);
    }

    /// <summary>墙边先压出亮点，再向墙外甩三颗火星；触身只留短促的冷色闪光。</summary>
    /// <param name="flash">经碰撞确认的触点，绘完就释放。</param><param name="time">当前施放时间。</param>
    private static void PaintContact(ref Flash? flash, float time)
    {
        if (!flash.HasValue) return;
        Flash contact = flash.Value;
        float age = time - contact.At;
        PixelWorldCanvas layer = contact.Layer;
        if (age >= ContactLife)
        {
            layer.Dispose();
            flash = null;
            return;
        }

        layer.Clear();
        float white = 1f - Mathf.InverseLerp(.014f, .065f, age);
        bool wall = contact.Normal != Vector2.zero;
        Vector2 normal = ScreenDirection(wall ? contact.Normal : -contact.Incoming);
        Vector2 tangent = new(-normal.y, normal.x);
        if (white > 0f)
        {
            Vector2 mark = Middle + normal * .78f;
            float width = wall ? Mathf.Lerp(1.1f, 2.25f, white) : 1.15f;
            layer.Bar(mark - tangent * width, mark + tangent * width, .93f, wall ? Brass : Bevel, white);
            layer.Disc(mark, 1.05f, 1.05f, wall ? Hot : Glint, white);
        }
        if (wall)
        {
            float drift = Vector2.Dot(ScreenDirection(contact.Incoming), tangent);
            for (int index = 0; index < 3; index++)
            {
                float delay = .009f * index;
                float progress = Mathf.InverseLerp(delay, ContactLife - .009f * index, age);
                if (age < delay || progress >= 1f) continue;
                Vector2 travel = normal * (4.2f + index * .9f) + tangent * ((index - 1) * 3.9f + drift * 2f);
                Vector2 tip = Middle + normal * 1.15f + travel * PixelMotion.EaseOut(progress);
                float fade = 1f - Mathf.SmoothStep(.10f, 1f, progress);
                layer.Bar(tip - travel.normalized * Mathf.Lerp(2.35f, .58f, progress), tip,
                    Mathf.Lerp(.83f, .54f, progress), progress < .36f ? Hot : progress < .65f ? Brass : Ember, fade);
            }
        }
        layer.Publish();
    }

    /// <summary>实际地面方向换成向下数行的像素坐标。</summary>
    /// <param name="axis">实际平面方向。</param>
    private static Vector2 ScreenDirection(Vector2 axis) => new(axis.x, -axis.y);

    /// <summary>施放退出时释放针身画布和还活着的接触画布。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        back.Dispose();
        front.Dispose();
        bounceFlash?.Layer.Dispose();
        secondBounceFlash?.Layer.Dispose();
        endFlash?.Layer.Dispose();
    }
}
