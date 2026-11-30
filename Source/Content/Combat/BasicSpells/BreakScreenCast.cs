using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处点选的正上方压下一楔，劲力只交给途中的敌方构造屏障。</summary>
/// <param name="order">正式点选请求及其地块许可。</param>
/// <param name="heightScale">钢楔开始压下的相对高度。</param>
/// <param name="appearance">钢楔外观的放大与增长。</param>
internal sealed class BreakScreenCast(ActiveAbilityTarget order, float heightScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BreakScreen", "element_root/iron",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#d9c493")
        {
            Release = GatherTime,
            Effect = GatherTime,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, target, part, look, _) => CanPlaceAt(input.Source, input.Target, target)
                ? new BreakScreenCast(target, part.Slot.Scale, look) : null
        },
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.break_screen";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>一次压下的固定劲力与垂直通路的起始高度。</summary>
    internal const float Force = 24f, TopHeight = 3.25f;

    /// <summary>聚楔和收束所用的世界秒数。</summary>
    internal const float GatherTime = .19f;
    internal const float SettleTime = .23f;

    /// <summary>巨楔碎片滑落和退影所用的世界秒数。</summary>
    private const float GrandSettleTime = .94f;

    /// <summary>同一次压下按共用结算返回的先后顺序留下的触点及实际扣量。</summary>
    private readonly List<(Vector3 Point, float Absorbed)> contacts = new();

    /// <summary>锁定的地面坐标、施放阵营和画层。</summary>
    private Vector2 centre;
    private Kingdom kingdom;
    private BreakScreenDrawing drawing;

    /// <summary>本次真正压下的时刻，负值表示仍在聚楔。</summary>
    private float pressedAt = -1f;

    /// <summary>画面和屏障结算共用的下压起点。</summary>
    private readonly float topHeight = TopHeight * heightScale;

    /// <summary>劲力已经交付后，余屑自行散尽。</summary>
    protected override bool SurvivesSource => pressedAt >= 0f;

    /// <summary>供正式点选在支付前检查距离和地块许可。</summary>
    /// <param name="source">当前施术者。</param><param name="target">点选请求。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>使用正式施放入口交付的实际坐标建立本次动作。</summary>
    /// <param name="input">施术者和实际点选坐标。</param><param name="target">点选请求。</param>
    internal static BreakScreenCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new BreakScreenCast(target) : null;

    /// <summary>点选只接受近处允许施法的实地。</summary>
    /// <param name="source">当前施术者。</param><param name="point">本次使用的地面坐标。</param>
    /// <param name="target">点选请求及其地块许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        AllowsLand(World.world, point, target);

    /// <summary>受理和压下时各确认一次地表及任务许可。</summary>
    /// <param name="map">本次施放所在世界。</param><param name="point">锁定的地面坐标。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool AllowsLand(MapBox map, Vector2 point, in ActiveAbilityTarget target, string ability = AbilityId)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, liquid: false } &&
               target.WorldScope?.IsValid() != false && target.WorldScope?.Allows(ability, tile) != false;
    }

    /// <summary>固定点选及阵营，让地面先出现一小片投影。</summary>
    /// <param name="input">正式受理后传入的施术者及点选资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        drawing = Own(new BreakScreenDrawing(Root, centre, unchecked((int)Id), topHeight, appearance));
        Report("破幕聚楔", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, height: topHeight);
        drawing.Gather(0f);
    }

    /// <summary>聚楔后结算一次，随后按回报画触点并收起画层。</summary>
    /// <param name="elapsed">施放开始后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (pressedAt < 0f)
        {
            if (!AllowsLand(Map, centre, order))
            {
                Cancel();
                return;
            }

            if (elapsed < GatherTime)
            {
                drawing.Gather(elapsed / GatherTime);
                return;
            }

            Press(elapsed);
        }

        float age = elapsed - pressedAt;
        float settle = appearance.Target > 1f ? GrandSettleTime : SettleTime;
        if (age >= settle)
        {
            Report("破幕收尽", centre, elapsed, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Settle(age / settle, contacts);
    }

    /// <summary>让共用垂直通路依次扣除屏障容量，未交付的劲力记为空收。</summary>
    /// <param name="elapsed">实际结算时的施放秒数。</param>
    private void Press(float elapsed)
    {
        pressedAt = elapsed;
        Report("破幕压下", centre, elapsed, Vector2.zero, kind: EffectEventKind.Released,
            strength: Force, height: topHeight);
        float remaining = ConstructedAbilityService.ConductOverhead(centre, topHeight, kingdom, Source.id, Force,
            (point, absorbed) =>
            {
                contacts.Add((point, absorbed));
                Report("破幕抵幕", point, elapsed, Vector2.zero, shield: absorbed,
                    kind: EffectEventKind.Clash, strength: absorbed, height: point.z);
                if (absorbed > 0f)
                    ReportResult(SpellResultKind.Arrived, point, Vector2.zero, amount: absorbed, height: point.z);
            });
        if (remaining > 0f)
            Report(contacts.Count == 0 ? "破幕空收" : "破幕余劲空收", centre, elapsed, Vector2.zero,
                kind: EffectEventKind.Recovering, strength: remaining);
    }
}
