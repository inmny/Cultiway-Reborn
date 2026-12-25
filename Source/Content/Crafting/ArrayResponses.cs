using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>每路只存触发结果与所学编号，按登记顺序分配同一笔储灵。</summary>
internal struct ArrayResponse
{
    public SpellEventKind On;
    public string Spell;
}

internal sealed partial class ArrayPattern
{
    /// <summary>阵图可以在常驻工作以外继续投送已学术式。旧图没有附加联动。</summary>
    public ArrayResponse[] Responses;

    /// <summary>能送出这些真实结果的支路才可参加编排。</summary>
    internal IEnumerable<SpellEventKind> Signals(DeviceWork job)
    {
        if (Guard || job == DeviceWork.Ward) yield return SpellEventKind.Intercepted;
        if (Pool || job == DeviceWork.Gather) yield return SpellEventKind.ResourceRestored;
        if (job is DeviceWork.Cast or DeviceWork.Lightning or DeviceWork.Cycle && !Combines)
            yield return SpellEventKind.Damage;
        if (WorkSpells.All.TryGetValue(job, out var operation))
            foreach (var result in SpellV4Catalog.IndividualResults(operation.Results))
                if (result != SpellEventKind.ResourceRestored || !Pool) yield return result;
        yield return SpellEventKind.Pulse;
    }

    internal bool ValidResponses(int flags) => Responses == null ||
        Responses.Length > 0 && Responses.Length <= flags && Responses.All(r => !string.IsNullOrEmpty(r.Spell) &&
            (r.On is SpellEventKind.Intercepted or SpellEventKind.Damage or SpellEventKind.ResourceRestored or SpellEventKind.Pulse ||
             WorkSpells.All.Values.Any(op => SpellV4Catalog.IndividualResults(op.Results).Contains(r.On))));

    /// <summary>点选与确认使用同一批能独立投送的术。阵图转手时要重新检查所学。</summary>
    internal bool BindResponses(ActorExtend owner, DeviceWork job)
    {
        if (Responses == null) return true;
        var known = InscribedDevices.Projectable(owner).ToArray();
        foreach (var response in Responses)
        {
            var spell = known.FirstOrDefault(s => s.Id == response.Spell);
            if (spell == null || !Signals(job).Contains(response.On)) return false;
            UnitCost = Mathf.Max(UnitCost, spell.Cost);
        }
        return true;
    }
}

internal static partial class InscribedDevices
{
    /// <summary>收集包括自创术在内的可投送配方。已有独立施法源的术不再套上第二个出口。</summary>
    internal static IEnumerable<BasicSpellDefinition> Projectable(ActorExtend owner)
    {
        foreach (var skill in owner.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !LearnedSpellV4Abilities.HasSource(owner, skill)) continue;
            var spell = LearnedSpellV4Abilities.PrepaidRecipe(skill, LearnedSpellV4Abilities.IsMagicRecipe(skill));
            if (spell != null && !spell.PayOnEffect && SpellPort.For(spell).Fits(SpellNeed.None)) yield return spell;
        }
    }

    /// <summary>每个条件只暂留最后一次真实结果。未出手的信号随撤图、换场和时间窗口结束。</summary>
    private static void Signal(in InscribedDevice d, SpellEventKind trigger, Vector2 point, long target, double now, string basis)
    {
        if (d.Field == null || d.Pattern?.Responses is not { } rules) return;
        for (int i = 0; i < rules.Length; i++)
        {
            if (rules[i].On != trigger) continue;
            d.Field.Pending ??= new (double, Vector2, long, string)[rules.Length];
            d.Field.Pending[i] = (now + 2, point, target, basis);
        }
    }

    /// <summary>每轮只批准一次附加施放。先选实际出口，再用原术的目标、射程和就绪条件复核。</summary>
    private static bool RespondFromPort(Entity item, InscribedDevice d, Actor owner, double now)
    {
        if (d.Pattern?.Responses is not { } rules || now < d.NextResponse || d.Remaining > 0 || d.Focus != null ||
            d.Cargo != null || d.Field.Sources == 0 || !Cultiway.Const.GeneralSettings.EnableSkillSystems) return false;
        var caster = owner?.GetExtend();
        for (int slot = 0; slot < rules.Length; slot++)
        {
            var rule = rules[slot];
            var signal = d.Field.Pending?[slot] ?? default;
            bool timed = rule.On == SpellEventKind.Pulse;
            if (!timed && signal.Until <= now || timed && d.Charge + .001f < d.Capacity) continue;
            if (!SpellV4Catalog.TryGet(rule.Spell, out var member) || member.Cost > d.Charge ||
                member.Ready?.Invoke(owner) == false || !Knows(d, caster, member)) continue;
            bool hostile = member.Role is BasicSpellRole.Attack or BasicSpellRole.Control;
            bool guard = member.Role == BasicSpellRole.Guard;
            Actor target = null;
            if (hostile)
            {
                if (signal.Target > 0) target = World.world.units.get(signal.Target);
                else target = Nearby(owner, d, d.Field.Points[0], d.Field.Extent + 4).FirstOrDefault();
                if (target == null || target.isRekt() || !target.isAlive() || ModClass.I.SubWorldManager.IsAway(target) ||
                    rule.On != SpellEventKind.Intercepted && !InDomain(d, target.current_position) ||
                    !d.Enemies.Matches(target)) continue;
            }
            else if (guard || member.TargetMode == ActiveAbilityTargetMode.Object)
            {
                target = owner ?? CombatTargeting.CandidateChunks(d.Field.Points[0], d.Field.Extent)
                    .FirstOrDefault(a => d.Friendly(a) && InDomain(d, a.current_position));
                if (target == null || !InDomain(d, target.current_position)) continue;
            }
            Actor recipient = target;
            Vector2 aim = target != null ? target.current_position : timed ? d.Field.Points[0] : signal.Point;
            if (member.TargetMode == ActiveAbilityTargetMode.Point) target = null;
            var order = new ActiveAbilityTarget(target, aim, runtimeData: new Core.Skills.Components.SkillCastRuntimeData
            { EffectScale = MaterialWorkshop.InscriptionScale(item) });
            if (owner != null && (!member.CanPrepareTarget(owner, target) || member.AimRule?.Invoke(owner, order) == false)) continue;
            var recipe = SpellV4Catalog.RecipeFor(member.Id);
            if (recipe.Shape is FieldOperation operation &&
                !operation.Locate(owner, d.Side, aim, member.Radius, out _, unit => InDomain(d, unit.current_position))) continue;
            int outlet = -1;
            float range = member.Range * member.Range;
            for (int i = 0; i < d.Nodes.Length; i++)
            {
                if ((d.Field.Sources & 1 << i) == 0) continue;
                var distance = (d.Field.Points[i] - aim).sqrMagnitude;
                if (distance > range || !GroundCoverageV4.Clear(null, d.Field.Points[i], aim)) continue;
                range = distance;
                outlet = i;
            }
            if (outlet < 0) continue;
            Vector2 point = d.Field.Points[outlet];
            bool Live() => !item.IsNull && item.TryGetComponent(out InscribedDevice live) && live.Field == d.Field &&
                live.Deployment == d.Deployment && live.Revision == d.Revision && live.Owner == d.Owner &&
                live.Charge >= member.Cost && Authorized(live, owner, item) && live.Emits(outlet) && (Network(live) & 1 << outlet) != 0 &&
                live.Field.Sources != 0 && Knows(live, caster, member) &&
                (recipient == null || !recipient.isRekt() && recipient.isAlive() && !ModClass.I.SubWorldManager.IsAway(recipient) &&
                    (hostile ? live.Enemies.Matches(recipient) : live.Friendly(recipient)) &&
                    (recipient.current_position - point).sqrMagnitude <= member.Range * member.Range &&
                    (rule.On == SpellEventKind.Intercepted || InDomain(live, recipient.current_position))) &&
                GroundCoverageV4.Clear(null, point, target == null ? aim : target.current_position);
            var shot = WorldSpellCast.Emit(SpellPort.For(member), recipe, owner,
                d.Side, d.Power, point, order, Live);
            if (shot == null) continue;
            if (!timed) d.Field.Pending[slot] = default;
            TrackShot(item, d, outlet, member, shot, Live, response: true);
            if (!timed) shot.OnReleased += _ => SpellInsights.Link(owner, signal.Basis, rule.On, member.Id);
            return true;
        }
        return false;
    }
}
