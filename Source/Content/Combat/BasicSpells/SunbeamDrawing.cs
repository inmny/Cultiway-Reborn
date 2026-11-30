using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SunbeamCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SunbeamDrawing : IDisposable
{
    /// <summary>画布能容纳任意朝向的条带，像素大小与原版人物相近。</summary>
    private const int CanvasSize = 120, Density = 12;

    /// <summary>条带的实际长度，单位为地块。</summary>
    private float BandLength => BandReach - StartAt;

    /// <summary>贴地预告和反光共用一层，束光单独按实际高度上移。</summary>
    private readonly PixelWorldCanvas ground, beam;

    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> allowed;
    private readonly float phase;
    private Vector2 origin, forward, side;
    private float height, BandReach, BandHalfWidth;
    private Vector2 BandStart => origin + forward * StartAt;
    private Vector2 BandEnd => origin + forward * BandReach;

    /// <summary>建立两层原版画布，一同交给施放统一回收。</summary>
    internal SunbeamDrawing(Transform root, SpellAppearance appearance, int seed, Func<Vector2, bool> allowed)
    {
        this.appearance = appearance;
        this.allowed = allowed;
        phase = (seed & 7) * .31f;
        if (appearance.Target > 1f)
        {
            CreateGrandLight(root);
            return;
        }

        ground = new PixelWorldCanvas(root, "曦光 · 贴地", RenderSortingLayerNames.Objects_4, -102,
            CanvasSize, CanvasSize, Density);
        beam = new PixelWorldCanvas(root, "曦光 · 束光", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>用整身原版贴图朝向照射方向，轻收肩、送身，再回正。</summary>
    /// <param name="actor">本帧正在绘制的人物。</param>
    /// <param name="renderer">原版整身贴图的绘制器。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, float age)
    {
        if (renderer.sprite == null || age >= BeamTime) return false;

        float brace = age < 0f ? SmoothStep(0f, 1f, time / WarningTime) : 0f;
        float lean = age < 0f ? 0f : 1f - SmoothStep(0f, 1f, age / BeamTime);
        float scale = Max(.03f, Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (shoulder * (.24f * lean - .17f * brace));
        bool right = Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.10f * shoulder * brace),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>先取实际落点和当前光势，再在同一条带内分别画地面和离地光。</summary>
    /// <param name="warning">预告已经经过的比例。</param>
    /// <param name="age">离闪通过去的世界秒数，负值表示预告。</param>
    internal void Draw(Vector3 point, Vector2 facing, float widthScale, float warning, float age,
        IReadOnlyList<Vector2> contacts)
    {
        origin = point;
        height = point.z;
        forward = facing;
        side = new Vector2(-facing.y, facing.x);
        BandReach = Reach(widthScale);
        BandHalfWidth = HalfWidth * widthScale;
        if (grandFloor != null)
        {
            DrawGrandLight(warning, age, contacts);
            return;
        }

        float middle = (StartAt + BandReach) * .5f;
        Vector2 centre = origin + forward * middle;
        ground.Place(centre, false);
        beam.Place(centre + Vector2.up * height, false);
        ground.Clear();
        beam.Clear();

        if (age < BeamTime)
        {
            float scan = Lerp(.18f, BandLength - .12f, warning);
            float spread = 1f - Abs(2f * InverseLerp(0f, .078f, age) - 1f);
            float launch = 1f - SmoothStep(0f, 1f, InverseLerp(.024f, .075f, age));
            float impact = 1f - SmoothStep(0f, 1f, InverseLerp(.037f, .098f, age));
            float pinch = SmoothStep(0f, 1f, InverseLerp(.018f, .095f, age));
            Vector2 start = BandStart;
            Vector2[] points = age < 0f || contacts.Count == 0 ? null : contacts
                .Select(point => point - start)
                .Select(offset => new Vector2(Vector2.Dot(offset, forward), Vector2.Dot(offset, side)))
                .ToArray();
            DrawLightOnGpu(centre, warning, age, scan, spread, launch, impact, pinch, points);
            ground.Publish();
            beam.Publish();
            return;
        }

        ground.Publish();
        beam.Publish();
    }

    /// <summary>贴地反光与空中光束使用同样的真实命中点和地图许可。</summary>
    private void DrawLightOnGpu(Vector2 centre, float warning, float age, float scan, float spread, float launch,
        float impact, float pinch, Vector2[] contacts)
    {
        Vector2 axisSpan = forward * (BandLength * .5f), acrossSpan = side * BandHalfWidth;
        Vector2 reach = new Vector2(Abs(axisSpan.x) + Abs(acrossSpan.x), Abs(axisSpan.y) + Abs(acrossSpan.y)) * Density;
        var bounds = new Rect(Vector2.one * (CanvasSize * .5f) - reach, reach * 2f);
        Vector4 anchor = new(forward.x, forward.y, BandLength, BandHalfWidth);
        Vector4 state = new(age, warning, scan, pinch);
        Vector4 paint = new(spread, launch, impact, phase);
        ground.CutTiles(centre, allowed);
        beam.CutTiles(centre, allowed);
        ground.SpellInk(PixelSpellInk.SunbeamFloor, bounds, anchor, state, paint, contacts);
        beam.SpellInk(PixelSpellInk.SunbeamLight, bounds, anchor, state, paint, contacts);
    }

    public void Dispose()
    {
        ground?.Dispose();
        beam?.Dispose();
        grandFloor?.Dispose();
        grandLight?.Dispose();
    }
}
