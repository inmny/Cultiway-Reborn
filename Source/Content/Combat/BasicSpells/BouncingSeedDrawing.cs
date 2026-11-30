using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以原版整身作短抛，像素画层跟随确认的种籽位置和接触时点。</summary>
internal sealed partial class BouncingSeedCast
{
    /// <summary>原版人物收肩、送出手势，然后回到原姿态。</summary>
    /// <param name="actor">当前原版人物。</param><param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && PaintCaster(actor, renderer, facing, time);
    }

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 facing, float time)
    {
        if (time >= RecoverAt || renderer.sprite == null) return false;
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.067f, ReleaseAt, time));
        float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .067f, time)) * (1f - drive);
        float push = drive * (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, RecoverAt, time)));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .56f;
        Vector3 shift = (Vector3)facing * (.21f * push - .14f * pull) +
            Vector3.forward * (.08f * push - .07f * pull);
        bool right = Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale,
            null, new Vector2(.12f * push, -.11f * pull), flipX: right);
        return true;
    }

    /// <summary>把触地点留在地图上，种身、裂缝和余屑用各自真正的离地高度。</summary>
    private void Draw()
    {
        if (bounceAt >= 0f) drawing.Footprint(bouncePoint, direction, time - bounceAt);
        float height = Mathf.Max(0f, position.z - GroundAt(position));
        Vector2 axis = released ? direction : facing;
        if (grand != null)
        {
            float size = Mathf.Min(12f, appearance.At(time, appearance.Seconds));
            if (bounceAt >= 0f) grand.Press(bouncePoint, axis, size, time - bounceAt);
            if (endAt < 0f)
                grand.Flight(position, height, axis, size, time, bounceAt, Mathf.Max(0f, legAt - time));
            else
                grand.Break(ending.Point, Mathf.Max(0f, ending.Point.z - GroundAt(ending.Point)), axis,
                    size, time - endAt, CloseDelay, ending.Surface == Surface.Water);
        }
        if (endAt >= 0f)
        {
            float touchHeight = Mathf.Max(0f, ending.Point.z - GroundAt(ending.Point));
            drawing.Finish(ending.Point, touchHeight, axis, time - endAt, FinishTime, ending.Surface == Surface.Water);
            return;
        }

        float age = Mathf.Max(0f, time - ReleaseAt);
        float press = 0f, split = 0f;
        if (bounceAt >= 0f)
        {
            press = .60f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(bounceAt, legAt + .037f, time)));
            split = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(legAt + .025f, legAt + HopTime * .62f, time));
        }
        else if (released && velocity.z < Gravity * age)
            press = .24f * (1f - Mathf.InverseLerp(Radius, Radius + .20f, height));
        bool behind = facing.y > .24f && time < ReleaseAt + .048f;
        float form = Mathf.Lerp(.69f, 1f, Mathf.InverseLerp(0f, ReleaseAt, time));
        drawing.Flight(position, height, axis, age, press, split, form, behind);
    }
}

/// <summary>实色青皮和木胚，以及贴地的压痕和短促余屑。</summary>
internal sealed class BouncingSeedDrawing : IDisposable
{
    /// <summary>画层分辨率、像素密度和画布中心。</summary>
    private const int Size = 46, Density = 18;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>青皮有暗缘、果皮本色和短亮脊，木胚用浅赭和象牙色区分。</summary>
    private const string Edge = "#263629", SkinDark = "#41613C", Skin = "#739451", SkinLight = "#AAC064",
        WoodDark = "#966640", Wood = "#CC9D5E", Pith = "#F4D69A";

    /// <summary>影子和干地压痕各自落在地图上，种身按出手方向过人物前后。</summary>
    private readonly PixelWorldCanvas shadow, stamp, back, front;
    private readonly int seed;

    /// <summary>在同一个施放根下持有所有临时画层。</summary>
    /// <param name="root">原版共用的施放画层根。</param><param name="seed">本次固定的碎屑种子。</param>
    internal BouncingSeedDrawing(Transform root, int seed)
    {
        this.seed = seed;
        shadow = new(root, "跳籽 · 地影", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
        stamp = new(root, "跳籽 · 压痕", RenderSortingLayerNames.Objects_4, -107, Size, Size, Density);
        back = new(root, "跳籽 · 身后", RenderSortingLayerNames.Objects_4, -62, Size, Size, Density);
        front = new(root, "跳籽 · 种身", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>地影固定在下方，种身抬到实际高度。接地时压扁，弹起后两边壳沿浅缝错开。</summary>
    /// <param name="point">确认到达的种心。</param><param name="height">种心离地高度。</param>
    /// <param name="direction">实际前进方向。</param><param name="age">离手后的秒数。</param>
    /// <param name="press">触地时种籽的压扁程度。</param><param name="split">弹起后浅裂缝的展开程度。</param>
    /// <param name="form">手上种籽当前的大小。</param><param name="behind">种籽是否仍处在人物身后。</param>
    internal void Flight(Vector2 point, float height, Vector2 direction, float age, float press, float split, float form,
        bool behind)
    {
        shadow.Clear();
        shadow.Place(point, false);
        float lift = Mathf.InverseLerp(.29f, 1.5f, height);
        shadow.Disc(Middle, Mathf.Lerp(6.4f, 4f, lift) * form + press * 2f, Mathf.Lerp(2.9f, 1.8f, lift) * form,
            "#252C25", Mathf.Lerp(.62f, .22f, lift));
        shadow.Publish();

        Vector2 visible = point + Vector2.up * (height - press * .22f);
        OpenBody(visible);
        float turn = Mathf.Sin(age * 11f - .32f) * .36f * (1f - press);
        Vector2 axis = (direction + Vector2.up * turn).normalized;
        Vector2 side = new(-axis.y, axis.x);
        PixelWorldCanvas canvas = behind ? back : front;
        Kernel(canvas, new KernelFrame(axis, side, press, form), split);
        PublishBody();
    }

    /// <summary>本帧把种身局部像素转成俯视画布点，压身时只降低画面纵向厚度。</summary>
    /// <param name="axis">种籽尖端方向。</param><param name="side">种籽短轴。</param>
    /// <param name="press">触地压扁程度。</param><param name="form">当前比例。</param>
    private readonly struct KernelFrame(Vector2 axis, Vector2 side, float press, float form)
    {
        /// <summary>取种身局部像素落在画布的实际位置。</summary>
        /// <param name="along">向种尖的距离。</param><param name="across">向种皮一侧的距离。</param>
        internal Vector2 At(float along, float across)
        {
            Vector2 offset = axis * along + side * across;
            return Middle + new Vector2(offset.x * (1f + press * .43f), -offset.y * (1f - press * .75f)) * form;
        }
    }

    /// <summary>用相接的实色面画出宽腹、尖端、青皮厚度和浅色木胚。</summary>
    /// <param name="canvas">当前种身画层。</param><param name="coord">本帧的种身局部坐标。</param>
    /// <param name="split">第二段浅缝展开程度。</param>
    private static void Kernel(PixelWorldCanvas canvas, in KernelFrame coord, float split)
    {
        float spread = split * 1.35f;
        canvas.Poly(Edge, 1f, coord.At(-6.9f, .1f), coord.At(-4.4f, -3.3f - spread),
            coord.At(-.2f, -4.1f - spread), coord.At(3.8f, -2.3f), coord.At(6.9f, .1f),
            coord.At(3.2f, 3.0f), coord.At(-1.5f, 4.3f + spread), coord.At(-5.4f, 3.1f + spread));
        canvas.Poly(SkinDark, 1f, coord.At(-5.8f, .1f), coord.At(-3.7f, -2.7f - spread),
            coord.At(.1f, -3.2f - spread), coord.At(5.5f, .2f), coord.At(2.7f, 2.4f),
            coord.At(-1.6f, 3.4f + spread), coord.At(-4.7f, 2.5f + spread));
        canvas.Poly(Skin, 1f, coord.At(-5.5f, .2f), coord.At(-3.2f, .9f + spread),
            coord.At(.6f, 1.0f + spread), coord.At(4.9f, .25f), coord.At(2.4f, 2.3f),
            coord.At(-1.4f, 3.5f + spread), coord.At(-4.6f, 2.0f + spread));
        canvas.Bar(coord.At(-4.0f, 2.0f + spread), coord.At(-1.5f, 2.95f + spread), .54f, SkinLight);
        canvas.Poly(WoodDark, 1f, coord.At(-4.4f, -.25f), coord.At(-1.85f, -.95f - spread),
            coord.At(.4f, -.58f - spread * .6f), coord.At(4.7f, .15f), coord.At(1.6f, .7f + spread * .6f),
            coord.At(-1.0f, .2f + spread));
        canvas.Poly(split > .17f ? Pith : Wood, 1f, coord.At(-3.4f, -.2f),
            coord.At(-1.6f, -.42f - spread * .69f), coord.At(.35f, -.19f - spread * .50f),
            coord.At(3.4f, .18f), coord.At(1.3f, .36f + spread * .44f), coord.At(-.9f, -.12f + spread * .63f));
    }

    /// <summary>第一次弹地留下短而扁的深压痕，少数浅土屑沿前进方向散回地面。</summary>
    /// <param name="point">实际干地触点。</param><param name="direction">出手方向。</param><param name="age">弹地后的秒数。</param>
    internal void Footprint(Vector2 point, Vector2 direction, float age)
    {
        stamp.Clear();
        stamp.Place(point, false);
        float progress = Mathf.InverseLerp(0f, .23f, age);
        float fade = (1f - progress) * (1f - progress);
        stamp.Disc(Middle, 6.6f + progress * 2f, 2.3f, "#4C452E", fade * .83f);
        Vector2 axis = new(direction.x, -direction.y * .65f);
        Vector2 side = new(-axis.y, axis.x);
        stamp.Bar(Middle - axis * 4f - side, Middle + axis * 4f, .65f, "#AC8D55", fade);
        for (int index = 0; index < 5; index++)
        {
            float start = PixelMotion.Noise(seed, index) * .045f;
            float travel = PixelMotion.EaseOut(Mathf.InverseLerp(start, .16f, age));
            if (age < start) continue;
            Vector2 offset = axis * (2f + index * 1.5f) + side * ((index % 2 == 0 ? -1f : 1f) * (2f + index * .5f));
            Vector2 chip = Middle + offset * travel - Vector2.up * (4f * travel * (1f - travel));
            stamp.Box(chip.x, chip.y, index < 2 ? 2f : 1f, 1f, index < 2 ? Wood : WoodDark, fade);
        }
        stamp.Publish();
    }

    /// <summary>只在最终触点画出短促收尾，水面用小波纹，实物接触留下少量青皮和木胚。</summary>
    /// <param name="point">最终实际触点。</param><param name="height">触点离地高度。</param>
    /// <param name="direction">种籽来向。</param><param name="age">触点后的秒数。</param>
    /// <param name="duration">整个收尾的时长。</param><param name="water">是否碰到真实水面。</param>
    internal void Finish(Vector2 point, float height, Vector2 direction, float age, float duration, bool water)
    {
        shadow.Clear();
        shadow.Publish();
        OpenBody(point + Vector2.up * height);
        float progress = Mathf.Clamp01(age / duration);
        float fade = (1f - progress) * (1f - progress);
        if (water)
        {
            float width = 4.2f + PixelMotion.EaseOut(progress) * 5.5f;
            front.Disc(Middle, width, 2.3f + progress, "#739EA9", fade * .60f);
            front.Bar(Middle - new Vector2(width * .72f, 0f), Middle + new Vector2(width * .70f, 0f),
                .65f, "#C0D7CF", fade);
        }
        else
        {
            Vector2 axis = new(direction.x, -direction.y);
            Vector2 side = new(-axis.y, axis.x);
            for (int index = 0; index < 6; index++)
            {
                float noise = PixelMotion.Noise(seed ^ 569, index);
                Vector2 offset = axis * ((index < 2 ? -.55f : .35f) * (5f + noise * 6f)) +
                    side * ((index % 2 == 0 ? -1f : 1f) * (1f + noise * 5f));
                Vector2 chip = Middle + offset * (.20f + .80f * PixelMotion.EaseOut(progress));
                chip.y -= 7f * progress * (1f - progress) * noise;
                float size = index < 3 ? 2f : 1f;
                front.Box(chip.x, chip.y, size + 1f, size, Edge, fade);
                front.Box(chip.x, chip.y, size, 1f, index < 2 ? Pith : index < 4 ? SkinLight : Wood, fade);
            }
        }
        PublishBody();
    }

    /// <summary>在同一真实投影位置清掉上一帧的前后种身。</summary>
    /// <param name="point">实际地图位置加离地投影。</param>
    private void OpenBody(Vector2 point)
    {
        front.Place(point, false);
        back.Place(point, false);
        front.Clear();
        back.Clear();
    }

    /// <summary>交付两侧画层，避免前后切换时留下旧种身。</summary>
    private void PublishBody()
    {
        front.Publish();
        back.Publish();
    }

    /// <summary>共用施放关闭时销毁本次创建的原版图层。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        stamp.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
