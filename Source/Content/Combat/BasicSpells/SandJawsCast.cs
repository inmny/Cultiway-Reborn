using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在干地槽口的两侧各划一次砂板，整次只把最先碰到的敌人交给受击结算。</summary>
/// <param name="order">点选请求、伤害倍率与允许使用的地图范围。</param>
internal sealed partial class SandJawsCast(ActiveAbilityTarget order, float width = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandJaws", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d9b386")
        {
            Release = FirstStroke, Power = true, GroundContact = true, Scale = true, Once = true,
            VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
            Create = (_, aim, part, look, selection) => new SandJawsCast(aim, part.Slot.Scale, look, selection),
        },
    };

    /// <summary>登记编号、灵力代价和以施术者为中心的点选距离。</summary>
    internal const string AbilityId = "basic.sand_jaws";
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>两扇各自只滑行一小段，收势只留下很短的落砂。</summary>
    internal const float Stroke = .23f, Crumble = .26f;
    internal const float GrandCrumble = .78f;
    internal const float FirstStroke = .12f, SecondStroke = .165f;
    internal const float Outside = 1.74f, Inside = .435f, Damage = 13f;

    /// <summary>两块砂板及相邻两帧的接地脚位。</summary>
    private readonly Board[] boards = [new(FirstStroke, width), new(SecondStroke, width)];
    private Dictionary<long, Vector2> previousFeet = new(), feet = new();

    /// <summary>槽口与长轴在受理时固定，出手后沿用同一套敌我规则。</summary>
    private Vector2 slot, along;
    private Kingdom kingdom;
    private long sourceId;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private SandJawsDrawing drawing;

    /// <summary>施放时钟以及整次共用的首次触脚、受击和结束状态。</summary>
    private double started;
    private float time;
    private int boardsAtSlot;
    private Touch contact;
    private bool pending, stopped;

    /// <summary>支付前检查点选距离、干地和地图许可。</summary>
    /// <param name="source">以当前脚位量距的施术者。</param>
    /// <param name="target">实际的点地请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            !(((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range) ||
            target.WorldScope?.IsValid() == false) return false;

        WorldTile tile = TileAt(World.world, target.Position);
        return IsDry(tile) && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>从基础法术的正式点地入口创建一份独立运行资料。</summary>
    /// <param name="input">施术者和实际瞄点。</param>
    /// <param name="order">本次点选请求。</param>
    internal static SandJawsCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanTarget(input.Source, order) ? new SandJawsCast(order) : null;

    /// <summary>允许已经离手的砂板在原地落尽。</summary>
    protected override bool SurvivesSource => time >= boards[0].Release;

    /// <summary>以施术者到槽口的方向为长轴，两扇都沿它的垂直方向运动。</summary>
    /// <param name="input">正式受理交来的落点和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        slot = input.Target;
        along = (slot - Source.current_position).normalized;
        if (along == Vector2.zero) along = input.Right ? Vector2.right : Vector2.left;
        Vector2 cross = new(-along.y, along.x);
        boards[0].Set(slot, along, -cross);
        boards[1].Set(slot, -along, cross);
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        sourceId = Source.id;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, Damage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);

        drawing = Own(new SandJawsDrawing(Root, slot, boards, unchecked((int)Id), appearance, OpenAt));
        Report("砂铰起砂", slot, 0f, along, kind: EffectEventKind.Preparing);
        foreach (Board board in boards) Sweep(board, 0f, 0f, 0f);
        ReadFeet(previousFeet);
        drawing.Draw(0f);
    }

    /// <summary>分别推进和截停两扇，再比较同一帧内两侧的首触，最后等落砂和正式受击回执。</summary>
    /// <param name="elapsed">从正式施放到当前帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (contact.Target == 0 && (boards[0].Stopped < 0f || boards[1].Stopped < 0f)) ReadFeet(feet);
        Touch first = default;
        foreach (Board board in boards)
        {
            if (board.Stopped >= 0f) continue;
            if (time < board.Release)
            {
                Sweep(board, time, Mathf.Min(elapsed, board.Release), elapsed);
                if (board.Stopped >= 0f || elapsed < board.Release) continue;
                Report("砂铰划砂", board.Position, board.Release, board.Inward, kind: EffectEventKind.Released);
            }

            Touch touch = Sweep(board, Mathf.Max(time, board.Release), Mathf.Min(elapsed, board.End), elapsed);
            if (touch.Precedes(first)) first = touch;
            if (board.Stopped < 0f && elapsed >= board.End)
            {
                board.Stopped = board.End;
                Report("砂铰到槽", board.Position + board.Inward * Nose, board.End, board.Inward,
                    kind: EffectEventKind.Active);
                if (++boardsAtSlot == boards.Length && OpenAt(slot))
                {
                    Report("砂铰合槽", slot, board.End, along, kind: EffectEventKind.WorldResult);
                    ReportResult(SpellResultKind.GroundContact, slot, along);
                }
            }
        }

        if (first.Target != 0)
        {
            contact = first;
            drawing.Touch(first.Board, first.Point, first.Time);
            Report("砂铰触脚", first.Point, first.Time, first.Board.Inward, first.Target,
                kind: EffectEventKind.Contact);
            pending = CombatDamageEffects.QueueContact(damage, first.Target, first.Point, 1f, Settle);
            if (pending) targets?.Mark(first.Target);
        }

        (previousFeet, feet) = (feet, previousFeet);
        time = elapsed;
        if (boards[0].Stopped >= 0f && boards[1].Stopped >= 0f &&
            time >= Mathf.Max(boards[0].Stopped, boards[1].Stopped) +
                (appearance.Target > 1f ? GrandCrumble : Crumble) && !pending)
        {
            if (contact.Target == 0) Report("砂铰空放", slot, time, along, kind: EffectEventKind.WorldResult);
            Report("砂铰砂尽", slot, time, along, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(time);
    }

    /// <summary>只记录正式伤害回执里的实际扣血与盾吸收量。</summary>
    /// <param name="result">标准受击系统的回执。</param>
    private void Settle(DamageSettlement result)
    {
        pending = false;
        if (stopped || Map != World.world) return;
        bool wounded = result.HealthLost > 0;
        bool shielded = result.ShieldAbsorbed > 0f;
        if (wounded)
            ReportResult(SpellResultKind.Damage, contact.Point, contact.Board.Inward, contact.Target, result.HealthLost);
        Report(wounded ? "砂铰土伤" : shielded ? "砂铰被盾吸收" : "砂铰触而未伤",
            contact.Point, (float)(Map.getCurWorldTime() - started), contact.Board.Inward, contact.Target,
            result.HealthLost, result.ShieldAbsorbed,
            wounded ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
            strength: wounded ? result.HealthLost : result.ShieldAbsorbed);
    }

    /// <summary>中止时给实录留下原因时点，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Report("砂铰中止", slot, time, along, kind: EffectEventKind.Interrupted);
    }
}
