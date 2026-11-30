using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让点选的一格浅水短暂成为可步行的薄冰。</summary>
/// <param name="order">正式施放收到的点选和地块许可。</param>
/// <param name="bearing">本阵位是否能由站稳的施术者维持。</param>
/// <param name="appearance">桥面的画面倍率与生长时间。</param>
/// <param name="bridgeAxis">阵中共用的桥向。</param>
internal sealed class FrostFootingCast(ActiveAbilityTarget order, bool bearing = false, SpellAppearance appearance = default, Vector2 bridgeAxis = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostFooting", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#b6eaff")
        {
            DistinctTiles = true,
            Effect = GatherTime,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, look, _) => CreateAt(input, target, part.Slot.Primary, look, part.Normal),
        },
    };

    /// <summary>点选登记使用的编号。</summary>
    internal const string AbilityId = "basic.frost_footing";

    /// <summary>灵力费用、最远点选距离和成冰后的世界秒数。</summary>
    internal const float Cost = 3f, Range = 4f, Lifetime = 3.5f;

    /// <summary>水面开始收拢到实际成冰的世界秒数。</summary>
    internal const float GatherTime = .24f;
    private const float BearingLimit = 2f;

    /// <summary>锁定的原版格子、格心和从施术者到格心的方向。</summary>
    private WorldTile tile;
    private Vector2 centre, direction;

    /// <summary>这次成冰及其地表画层。</summary>
    private FrostFootingSurface surface;
    private FrostFootingDrawing drawing;
    /// <summary>只有选择巨相的阵位才有冰梁和离地晶鳍。</summary>
    private FrostFootingGrandDrawing grand;

    /// <summary>当前施放时间和实际成冰时点。负值表示还没成冰。</summary>
    private float time, formedAt = -1f, heldFor;
    /// <summary>承足与巨相成形各只回报一次。</summary>
    private bool reportedBearing;
    private bool reportedGrand;

    /// <summary>已成冰的地表在施术者离场后仍按原时点收回。</summary>
    protected override bool SurvivesSource => surface != null;

    /// <summary>支付前检查普通世界内点到的浅水和任务许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选位置及本次许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        AimTile(source, target) != null;

    /// <summary>基础法术入口在建立施放前使用同一套判定。</summary>
    /// <param name="input">正式入口交付的施术者。</param>
    /// <param name="target">正式入口交付的点选和许可。</param>
    internal static FrostFootingCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CreateAt(input, target, false, default, default);

    /// <summary>晚于预览再按本次施放的真实落点建立冰面。</summary>
    /// <param name="input">实际施术者。</param>
    /// <param name="target">当前阵位的点选和许可。</param>
    /// <param name="bearing">本阵位是否支持踏住续冻。</param>
    /// <param name="appearance">本阵位的冰梁外观。</param>
    /// <param name="bridgeAxis">阵位使用的桥向。</param>
    private static FrostFootingCast CreateAt(PixelWorldCastInput input, ActiveAbilityTarget target, bool bearing,
        SpellAppearance appearance, Vector2 bridgeAxis)
    {
        WorldTile aim = AimTile(input.Source, target);
        return aim == null ? null : new FrostFootingCast(target, bearing, appearance, bridgeAxis) { tile = aim };
    }

    /// <summary>取得点到的原版格子，距离按施术者到格心计算。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地块点选及本次许可。</param>
    private static WorldTile AimTile(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() ||
            !ReferenceEquals(map.units.get(source.id), source) || target.Object != null)
            return null;

        Vector3 point = target.Position;
        WorldTile aim = map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return FrostFootingSurface.CanForm(aim) &&
               ((Vector2)aim.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               target.WorldScope?.IsValid() != false && target.WorldScope?.Allows(AbilityId, aim) != false
            ? aim : null;
    }

    /// <summary>先从真实水面收拢冷纹，画层与结算共用同一格心。</summary>
    /// <param name="input">正式施放入口的输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = tile.posV3;
        direction = (centre - Source.current_position).normalized;
        drawing = Own(new FrostFootingDrawing(Root, centre, direction));
        if (appearance.Target > 1f)
            grand = Own(new FrostFootingGrandDrawing(Root, centre, bridgeAxis, appearance));
        drawing.DrawGather(0f);
        Report("渡冰聚寒", centre, 0f, direction, kind: EffectEventKind.Preparing);
    }

    /// <summary>到时重查落点并结冰，随后按这格的实际地表状态画冰面。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        float delta = elapsed - time;
        time = elapsed;
        if (surface == null)
        {
            if (elapsed < GatherTime)
            {
                drawing.DrawGather(elapsed / GatherTime);
                grand?.DrawGather(elapsed / GatherTime);
                return;
            }

            if (!ReferenceEquals(AimTile(Source, order), tile) ||
                (surface = FrostFootingSurface.TryForm(Map, tile)) == null)
            {
                Report("渡冰未结冰", centre, elapsed, direction, kind: EffectEventKind.WorldResult, strength: 0f);
                Complete();
                return;
            }

            Own(surface);
            formedAt = elapsed;
            Report("渡冰单格成冰", centre, elapsed, direction, kind: EffectEventKind.WorldResult, strength: 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, amount: 1f);
            delta = 0f;
        }

        float age = elapsed - formedAt;
        float remaining = Lifetime + heldFor - age;
        if (surface.IsPresent && remaining > -delta)
        {
            // 仅在将化未化时由施术者踏住维持，避免提前囤积延时。
            if (bearing && remaining < .22f && heldFor < BearingLimit &&
                SourceAlive && ReferenceEquals(Source.current_tile, tile) && !Source.isInAir() &&
                !Source.isFlying() && !Source.isInsideSomething() && !Source.under_forces)
            {
                heldFor = Mathf.Min(BearingLimit, heldFor + delta);
                remaining = Lifetime + heldFor - age;
                if (!reportedBearing && remaining > 0f)
                {
                    reportedBearing = true;
                    Report("渡冰承足续冻", centre, elapsed, direction, Source.id, kind: EffectEventKind.WorldResult);
                }
            }

            if (remaining > 0f)
            {
                drawing.DrawIce(age, remaining);
                if (grand != null)
                {
                    grand.DrawIce(age, remaining);
                    if (!reportedGrand && age >= appearance.Seconds)
                    {
                        reportedGrand = true;
                        Report("渡冰冰梁立起", centre, elapsed, direction, kind: EffectEventKind.Active);
                    }
                }
                return;
            }
        }

        surface.Dispose();
        Report(FrostFootingSurface.CanForm(tile) ? "渡冰复水" : "渡冰冰面消失", centre, elapsed, direction,
            kind: EffectEventKind.WorldResult, strength: 0f);
        Report("渡冰结束", centre, elapsed, direction, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>中止时报告本次停止，画层和地面由共同入口清理。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Report("渡冰中断", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
