using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SunbeamCast
{
    /// <summary>画布能容纳任意朝向的条带，像素大小与原版人物相近。</summary>
    private const int CanvasSize = 120, Density = 12;

    /// <summary>条带的实际长度，单位为地块。</summary>
    private float BandLength => BandReach - StartAt;

    /// <summary>贴地预告和反光共用一层，束光单独按实际高度上移。</summary>
    private PixelWorldCanvas ground, beam;

    /// <summary>闪通当拍记录的实际接触点，换算为条带内的前向、横向距离。</summary>
    private Vector2[] contacts;

    /// <summary>建立两层原版画布，一同交给施放统一回收。</summary>
    private void CreateDrawing()
    {
        if (appearance.Target > 1f)
        {
            CreateGrandLight();
            return;
        }

        ground = Own(new PixelWorldCanvas(Root, "曦光 · 贴地", RenderSortingLayerNames.Objects_4, -102,
            CanvasSize, CanvasSize, Density));
        beam = Own(new PixelWorldCanvas(Root, "曦光 · 束光", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density));
    }

    /// <summary>用整身原版贴图朝向照射方向，轻收肩、送身，再回正。</summary>
    /// <param name="actor">本帧正在绘制的人物。</param>
    /// <param name="renderer">原版整身贴图的绘制器。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || renderer.sprite == null) return false;
        float age = firedAt < 0f ? -1f : time - firedAt;
        if (age >= BeamTime) return false;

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
    private void Draw(float warning, float age)
    {
        if (grandFloor != null)
        {
            DrawGrandLight(warning, age);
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
            bool preparing = age < 0f;
            if (!preparing && contacts == null)
            {
                Vector2 start = BandStart;
                contacts = Facts.Where(fact => fact.Phase == "曦光接触")
                    .Select(fact => fact.Point - start)
                    .Select(offset => new Vector2(Vector2.Dot(offset, forward), Vector2.Dot(offset, side)))
                    .ToArray();
            }

            float scan = Lerp(.18f, BandLength - .12f, warning);
            float spread = 1f - Abs(2f * InverseLerp(0f, .078f, age) - 1f);
            float launch = 1f - SmoothStep(0f, 1f, InverseLerp(.024f, .075f, age));
            float impact = 1f - SmoothStep(0f, 1f, InverseLerp(.037f, .098f, age));
            float pinch = SmoothStep(0f, 1f, InverseLerp(.018f, .095f, age));
            float phase = (Id & 7) * .31f;
            DrawLightOnGpu(centre, warning, age, scan, spread, launch, impact, pinch, phase);
            ground.Publish();
            beam.Publish();
            return;
        }

        ground.Publish();
        beam.Publish();
    }

    /// <summary>贴地反光与空中光束使用同样的真实命中点和地图许可。</summary>
    private void DrawLightOnGpu(Vector2 centre, float warning, float age, float scan, float spread, float launch,
        float impact, float pinch, float phase)
    {
        Vector2 axisSpan = forward * (BandLength * .5f), acrossSpan = side * BandHalfWidth;
        Vector2 reach = new Vector2(Abs(axisSpan.x) + Abs(acrossSpan.x), Abs(axisSpan.y) + Abs(acrossSpan.y)) * Density;
        var bounds = new Rect(Vector2.one * (CanvasSize * .5f) - reach, reach * 2f);
        Vector4 anchor = new(forward.x, forward.y, BandLength, BandHalfWidth);
        Vector4 state = new(age, warning, scan, pinch);
        Vector4 paint = new(spread, launch, impact, phase);
        ground.CutTiles(centre, AllowedAt);
        beam.CutTiles(centre, AllowedAt);
        ground.SpellInk(PixelSpellInk.SunbeamFloor, bounds, anchor, state, paint, contacts);
        beam.SpellInk(PixelSpellInk.SunbeamLight, bounds, anchor, state, paint, contacts);
    }
}
