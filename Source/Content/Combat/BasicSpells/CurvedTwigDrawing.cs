using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CurvedTwigCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用实色画出芽身的木芯、湿皮、翻叶以及真实触点掉下的木屑。</summary>
internal sealed partial class CurvedTwigDrawing : IDisposable
{
    /// <summary>每格像素数和画布边长，覆盖短弧及其贴近身体的余势。</summary>
    private const int Density = 16, CanvasSize = 112;

    /// <summary>由深至浅的湿皮和木面，以及叶片的暗面和翻亮面。</summary>
    private const string Bark = "#2C3025", Wet = "#50533A", Sapwood = "#A27549", Grain = "#C29B5D",
        Core = "#EDCF8C", Cut = "#FFF0B7", Leaf = "#425637", Vein = "#88A955", PaleLeaf = "#BCD477";

    /// <summary>共用同一地图中心的地影与芽身画布。</summary>
    private Vector2 canvasCenter;
    private PixelWorldCanvas shadeLayer, bodyLayer;
    private readonly SpellAppearance appearance;
    private bool HasCanopy => appearance.Target > 1f;

    /// <summary>巨相的枝冠和原术使用相同像素密度，给更高的木冠留出画面。</summary>
    private int DrawingSize => HasCanopy ? 704 : CanvasSize;

    /// <summary>把画布留在施放地点，整段离手动作不会随人移动。</summary>
    internal CurvedTwigDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        shadeLayer = new PixelWorldCanvas(root, "弯枝 · 影", RenderSortingLayerNames.Objects_4, -107,
            DrawingSize, DrawingSize, Density);
        bodyLayer = new PixelWorldCanvas(root, "弯枝 · 芽尖", RenderSortingLayerNames.EffectsTop_5, 1,
            DrawingSize, DrawingSize, Density);
    }

    internal void Place(Vector2 centre, Vector2 forward)
    {
        canvasCenter = centre;
        if (HasCanopy) canvasCenter += forward * 3f + Vector2.up * 5f;
        shadeLayer.Place(canvasCenter, false);
        bodyLayer.Place(canvasCenter, false);
    }

    /// <summary>用原版整身贴图做一次短收和侧向送力。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">人物的原版整身贴图。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, Vector2 first, float amount)
    {
        if (renderer.sprite == null) return false;
        float part = Mathf.Clamp01(amount);
        Vector2 shift = -forward * (.09f * Mathf.Sin(part * Mathf.PI)) + first * (.14f * part * part);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .62f,
            renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>从相同的真实位置画出芽身，遇阻时只剩从触点折下的木屑。</summary>
    /// <param name="elapsed">施放经过的世界秒数。</param>
    internal void Draw(float elapsed, float progress, End ending, float stoppedAt, Vector3 stopPoint,
        Vector3 stopNormal, float settleTime, float travelTime, Func<float, BudPose> poseAt,
        Func<Vector2, Vector2> across)
    {
        shadeLayer.Clear();
        bodyLayer.Clear();
        BudPose pose = poseAt(progress);
        if (HasCanopy) DrawCanopy(elapsed, pose, progress, ending, stoppedAt, stopPoint, settleTime, travelTime,
            poseAt, across);
        if (ending == End.Flying)
        {
            float grown = Mathf.SmoothStep(.23f, 1f, Mathf.Clamp01(elapsed / ReleaseAt));
            DrawBud(pose, grown, .84f + .16f * grown, 1f, progress);
        }
        else if (ending == End.Land)
        {
            float settle = Mathf.Clamp01((elapsed - stoppedAt) / settleTime);
            DrawBud(pose, 1f, Mathf.Lerp(1f, .52f, settle), 1f - settle * settle, progress);
        }
        else
        {
            DrawBreak(pose, Mathf.Clamp01((elapsed - stoppedAt) / settleTime), stopPoint, stopNormal);
        }
        shadeLayer.Publish();
        bodyLayer.Publish();
    }

    public void Dispose()
    {
        shadeLayer.Dispose();
        bodyLayer.Dispose();
    }

    /// <summary>先压住湿皮暗底，再从有厚度的外壳里露出成块的硬木和两枚小叶。</summary>
    /// <param name="pose">取自真实路线的芽身姿态。</param>
    /// <param name="size">起势时芽身长成的程度。</param>
    /// <param name="thickness">起势和落地时可见的厚度。</param>
    /// <param name="opacity">落地前后的本色浓淡。</param>
    private void DrawBud(BudPose pose, float size, float thickness, float opacity, float progress)
    {
        Vector2 shadow = Pixel(pose.Center - Vector3.forward * pose.Center.z);
        shadeLayer.Disc(shadow, .34f * size * Density, .13f * size * Density, Bark, .39f * opacity);

        var top = new Vector2[Outline.Length];
        var bottom = new Vector2[Outline.Length];
        for (int index = 0; index < Outline.Length; index++)
        {
            Vector2 rib = Outline[index];
            top[index] = FacePoint(rib.x, rib.y, 1f);
            bottom[index] = FacePoint(rib.x, rib.y, -1f);
        }
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            bodyLayer.Poly(index is 4 or 5 or 6 ? Wet : Bark, opacity,
                bottom[index], bottom[next], top[next], top[index]);
        }
        bodyLayer.Poly(Wet, opacity, top);
        bodyLayer.Poly(Sapwood, opacity,
            FacePoint(-.44f, -.06f), FacePoint(-.29f, -.17f), FacePoint(.05f, -.20f), FacePoint(.43f, .038f),
            FacePoint(.12f, .12f), FacePoint(-.16f, .13f), FacePoint(-.36f, .06f));
        bodyLayer.Poly(Core, opacity,
            FacePoint(-.30f, -.13f), FacePoint(.06f, -.16f), FacePoint(.405f, .025f),
            FacePoint(.14f, .058f), FacePoint(-.13f, .055f), FacePoint(-.27f, -.004f));
        bodyLayer.Poly(Grain, opacity,
            FacePoint(-.26f, -.085f), FacePoint(.15f, -.055f), FacePoint(.28f, .006f),
            FacePoint(-.10f, -.022f), FacePoint(-.29f, -.038f));
        bodyLayer.Poly(Cut, opacity,
            FacePoint(.071f, -.131f), FacePoint(.392f, .031f), FacePoint(.176f, -.037f), FacePoint(-.05f, -.083f));

        float turn = 1f - 2f * progress;
        DrawLeaf(pose, new Vector2(-.23f, .13f), size, turn, opacity);
        DrawLeaf(pose, new Vector2(-.03f, .17f), size * .72f, -.6f * turn, opacity);

        Vector2 FacePoint(float along, float across, float depth = 1f) =>
            Pixel(pose.Frame.MultiplyPoint3x4(new Vector3(along * size, depth * size * thickness, across * size)));
    }

    /// <summary>贴着湿皮留两枚偏暗的叶尖，弯入瞄点时各自翻出不同的亮面。</summary>
    /// <param name="pose">木芽当前的切向与横向。</param>
    /// <param name="baseAt">叶根在木芽表面的位置。</param>
    /// <param name="size">叶片大小。</param>
    /// <param name="turn">来向转动时的叶面开合。</param>
    /// <param name="opacity">叶片的本色浓淡。</param>
    private void DrawLeaf(BudPose pose, Vector2 baseAt, float size, float turn, float opacity)
    {
        Vector2 root = LeafPoint(0f, 0f), tip = LeafPoint(-.14f - .04f * turn, .145f);
        Vector2 rib = LeafPoint(-.09f, .09f);
        Vector2 edge = LeafPoint(-.017f, .09f + .032f * turn);
        bodyLayer.Poly(Bark, opacity, root, LeafPoint(-.13f, .036f), tip, edge);
        bodyLayer.Poly(Leaf, opacity, root, rib, tip, edge);
        bodyLayer.Poly(turn < 0f ? PaleLeaf : Vein, opacity, rib, tip, edge);

        Vector2 LeafPoint(float along, float across) => Pixel(pose.Frame.MultiplyPoint3x4(
            new Vector3((baseAt.x + along) * size, .90f * size, (baseAt.y + across) * size)));
    }

    /// <summary>木屑从已确认的触面向来路散开，保留深色断皮和浅色断芯两面。</summary>
    /// <param name="pose">芽身停止时的真实来向和朝向。</param>
    /// <param name="part">折断后经过的比例。</param>
    private void DrawBreak(BudPose pose, float part, Vector3 stopPoint, Vector3 stopNormal)
    {
        Vector2 normal = ((Vector2)stopNormal).normalized;
        if (normal == Vector2.zero) normal = pose.Direction;
        Vector2 tangent = new(-normal.y, normal.x);
        float opacity = 1f - part * part;
        for (int index = 0; index < 4; index++)
        {
            float scatter = index - 1.5f;
            Vector2 axis = (-normal + tangent * scatter * .58f).normalized;
            Vector3 tip = stopPoint + (Vector3)(axis * (.06f * index + part * (.23f + .072f * index)));
            tip.z = Mathf.Max(0f, tip.z + .22f * part - .58f * part * part);
            Vector2 nose = Pixel(tip);
            Vector2 heel = Pixel(tip + (Vector3)(axis * (.36f - .05f * index) * (1f - .48f * part)));
            Vector2 ragged = new Vector2(heel.y - nose.y, nose.x - heel.x).normalized * (index == 0 ? 1.6f : .9f);
            bodyLayer.Poly(Bark, opacity, nose, Vector2.Lerp(nose, heel, .58f) - ragged, heel, nose + ragged);
            bodyLayer.Poly(index is 0 or 2 ? Core : Sapwood, opacity, nose, Vector2.Lerp(nose, heel, .74f), nose + ragged * .78f);
        }
    }

    /// <summary>把实际离地高度投到原版屏幕的上方。</summary>
    /// <param name="point">人物脚位基准下的世界位置和高度。</param>
    private Vector2 Pixel(Vector3 point) => new(DrawingSize * .5f + (point.x - canvasCenter.x) * Density,
        DrawingSize * .5f - (point.y + point.z - canvasCenter.y) * Density);
}
