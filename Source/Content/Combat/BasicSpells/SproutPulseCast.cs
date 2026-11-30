using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>对点选位置附近的原版麦苗补一次生长时间。</summary>
/// <param name="order">正式点选入口给出的目标与任务许可。</param>
/// <param name="power">超过一倍时，将这一份生长量集中到离点选最近的麦苗。</param>
/// <param name="appearance">本阵位抽茎和翻叶的巨相进度。</param>
/// <param name="targets">同一阵内已确实促进过的麦苗。</param>
internal sealed class SproutPulseCast(ActiveAbilityTarget order, float power = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SproutPulse", "element_root/wood",
        4f, Range, Radius, target => new SproutPulseCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#90d571")
        {
            Effect = PulseTime,
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, form, targets) => new SproutPulseCast(aim, part.Slot.Power, form, targets),
        },
    };

    /// <summary>正式点选入口使用的能力编号。</summary>
    internal const string AbilityId = "basic.sprout_pulse";

    /// <summary>点选距离与作用半径，单位为地块。</summary>
    internal const float Range = 8f, Radius = 2f;

    /// <summary>受理后到实际催芽的世界秒数。</summary>
    internal const float PulseTime = .12f;

    /// <summary>本次交给原版更新的生长量占一个阶段的比例。</summary>
    internal const float GrowthFraction = .25f;

    /// <summary>真实点选位置、本次结算时点与成功后的画层。</summary>
    private Vector2 centre;
    private float appliedAt;
    private SproutPulseDrawing drawing;

    /// <summary>记住受理的点选位置，等待一次结算。</summary>
    /// <param name="input">正式入口确认的落点。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        Report("催芽起势", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing);
    }

    /// <summary>到点结算一次，等待嫩芽回落后归还画层。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (drawing == null)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Report("催芽中断", centre, elapsed, Vector2.zero, kind: EffectEventKind.Interrupted);
                Cancel();
                return;
            }
            if (elapsed < PulseTime) return;

            appliedAt = elapsed;
            List<Vector2> grown = GrowCrops();
            if (grown.Count == 0)
            {
                Report("催芽未生效", centre, elapsed, Vector2.zero);
                Finish(elapsed);
                return;
            }
            drawing = Own(new SproutPulseDrawing(Root, centre, grown, appearance));
        }

        float age = elapsed - appliedAt;
        if (age >= drawing.Lifetime) Finish(elapsed);
        else drawing.Draw(age);
    }

    /// <summary>逐格检查现有麦苗，只收集原版进度或阶段确实增加的格心。</summary>
    private List<Vector2> GrowCrops()
    {
        var grown = new List<Vector2>();
        if (!World.world_era.flag_crops_grow) return grown;

        int left = Mathf.FloorToInt(centre.x - Radius), right = Mathf.FloorToInt(centre.x + Radius);
        int bottom = Mathf.FloorToInt(centre.y - Radius), top = Mathf.FloorToInt(centre.y + Radius);
        WorldTile nearest = null;
        Vector2 nearestPoint = default;
        float nearestDistance = float.PositiveInfinity;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            var point = new Vector2(column + .5f, row + .5f);
            float distance = (point - centre).sqrMagnitude;
            if (distance > Radius * Radius) continue;

            WorldTile tile = Map.GetTile(column, row);
            if (!CropGrowthPacing.CanApply(tile) || tile.building.asset.id != "wheat" ||
                targets?.CanAffect(tile.building.id) == false ||
                order.WorldScope?.Allows(AbilityId, tile) == false) continue;

            if (power <= 1f)
            {
                if (GrowCrop(tile, point, GrowthFraction * power)) grown.Add(point);
                continue;
            }

            if (distance >= nearestDistance) continue;
            nearest = tile;
            nearestPoint = point;
            nearestDistance = distance;
        }
        if (nearest != null && GrowCrop(nearest, nearestPoint, GrowthFraction * power))
            grown.Add(nearestPoint);
        return grown;
    }

    /// <summary>通过原版入口更新麦苗，只有确认生长的根部才可发出接续。</summary>
    /// <param name="tile">确认为可催生的麦苗根部地块。</param>
    /// <param name="point">麦苗格心。</param>
    /// <param name="fraction">本次补上的生长阶段比例。</param>
    private bool GrowCrop(WorldTile tile, Vector2 point, float fraction)
    {
        Building crop = tile.building;
        if (!ApplyGrowth(crop, fraction, out float gained)) return false;

        targets?.Mark(crop.id);
        Report("催芽生长", point, appliedAt, Vector2.zero, crop.id, kind: EffectEventKind.WorldResult,
            strength: gained > 0f ? gained : 0f);
        ReportResult(SpellResultKind.GroundContact, point, (centre - (Vector2)Source.current_position).normalized,
            tile.tile_id, 1f);
        return true;
    }

    internal static bool ApplyGrowth(Building crop, float fraction, out float gained)
    {
        Wheat wheat = crop.component_wheat;
        float before = crop.data.grow_time;
        int stage = wheat.getCurrentLevel();
        wheat.update(crop.asset.growth_time * fraction);
        gained = crop.data.grow_time - before;
        return gained > 0f || wheat.getCurrentLevel() > stage;
    }

    /// <summary>记录本次收束并释放共用施放入口。</summary>
    /// <param name="elapsed">结束时距受理的世界秒数。</param>
    private void Finish(float elapsed)
    {
        Report("催芽结束", centre, elapsed, Vector2.zero, kind: EffectEventKind.Completed);
        Complete();
    }
}
