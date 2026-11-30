using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ChaosRingCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ChaosRingDrawing : IDisposable
{
    /// <summary>按每地块十个像素画贴地冲环，周围留一像素余量。</summary>
    private const int Density = 10;

    /// <summary>按实际前缘最大范围分配方形画层。</summary>
    private int CanvasSize => CeilToInt(radius * Density) * 2 + 2;

    /// <summary>同一个贴地层容纳蓄势、前锋和余纹。</summary>
    private PixelWorldCanvas ground;

    /// <summary>巨相专用的空中画层。</summary>
    private PixelWorldCanvas crests;
    private readonly float radius;
    private readonly int seed;
    private readonly SpellAppearance crestAppearance;
    private readonly Func<Vector2, bool> allows;
    private Vector2 centre;

    /// <summary>折锋最高点的地块高度上限。</summary>
    private const float MaxCrestHeight = 4.4f;

    /// <summary>在前缘画层的基础上为离地折锋留出空间。</summary>
    private int CrestCanvasSize => CanvasSize + CeilToInt(MaxCrestHeight * Density) * 2;

    /// <summary>建立放在原版人物脚下的画层，随本次施放回收。</summary>
    internal ChaosRingDrawing(Transform root, int seed, float radius, SpellAppearance appearance, Func<Vector2, bool> allows)
    {
        this.seed = seed;
        this.radius = radius;
        this.allows = allows;
        crestAppearance = appearance;
        ground = new PixelWorldCanvas(root, "震环 · 贴地", RenderSortingLayerNames.Objects_4, -102,
            CanvasSize, CanvasSize, Density);
        if (crestAppearance.Target > 1f)
            crests = new PixelWorldCanvas(root, "震环巨相 · 折锋", RenderSortingLayerNames.EffectsTop_5, 0,
                CrestCanvasSize, CrestCanvasSize, Density);
    }

    /// <summary>用原版整身贴图表现脚下蓄力和出手后回正。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">原版人物整身的绘制器。</param>
    internal static bool PaintPose(SpriteRenderer renderer, float time)
    {
        if (renderer.sprite == null || time >= SlowAt) return false;
        float brace = time < ReleaseAt ? SmoothStep(0f, 1f, time / ReleaseAt) :
            1f - PixelMotion.EaseOut(InverseLerp(ReleaseAt, SlowAt, time));
        float scale = Max(.03f, Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        FormNativeSpriteDeformation.SetAction(renderer, Vector3.back * (.14f * shoulder * brace),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    /// <summary>先确定当前前缘，再逐像素画出贴地实色和已经扫过的余纹。</summary>
    /// <param name="at">当前施放时点。</param>
    internal void Draw(Vector2 centre, float at, float front, float turn, float sweepEnd, float endAt)
    {
        this.centre = centre;
        ground.Place(centre, false);
        ground.Clear();
        if (at < endAt)
        {
            float phase = PixelMotion.Noise(seed, 0) * 2f * PI;
            float middle = CanvasSize * .5f;
            float reach = Max(front, 1.05f) * Density;
            ground.SpellInk(PixelSpellInk.ChaosRing, new Rect(middle - reach, middle - reach, reach * 2f, reach * 2f),
                    new Vector4(middle, Density, radius, turn), new Vector4(at, front, phase, seed),
                    new Vector4(ReleaseAt, SlowAt, sweepEnd, endAt));
            if (crests != null) DrawCrests(at, front, seed, sweepEnd, endAt);
            ground.CutTiles(centre, allows);
        }

        ground.Publish();
    }

    public void Dispose()
    {
        ground.Dispose();
        crests?.Dispose();
    }
}
