using System;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using strings;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>只在共处一个空间时相遇。契约沿原规则付款，冲突按本地距离和敌意决定。</summary>
    private static void MeetResidents(SubWorldManager manager, SubWorldRuntime space)
    {
        var layer = space.Layer;
        if (space.Clock.IsPaused || layer.NextEncounter > space.Clock.LocalTime || space.AfterStep != null) return;
        var people = manager.GetVisitors(space).ToArray();
        foreach (var guest in people)
        {
            if (space.Animals.ContainsKey(guest.Local) || !space.TryGetActor(guest.Local, out var person)) continue;
            foreach (var wild in people)
            {
                if (!space.Animals.ContainsKey(wild.Local) || !space.TryGetActor(wild.Local, out var creature) ||
                    !wild.Actor.isAlive() || !guest.Actor.isAlive()) continue;
                var a = person.GetComponent<Position>().value;
                var b = creature.GetComponent<Position>().value;
                float distance = (a - b).sqrMagnitude;
                if (distance > 144) continue;
                if (SpiritBond.BindNearby(guest.Actor, wild.Actor, distance))
                {
                    space.Animals.Remove(wild.Local);
                    space.TryWithdraw(wild.Local);
                    layer.Bonds++;
                    return;
                }
                if (!SkillTargetRelationResolver.HasHostileRelation(guest.Actor, wild.Actor) &&
                    !SkillTargetRelationResolver.HasHostileRelation(wild.Actor, guest.Actor)) continue;
                if (TryLocalSpell(manager, space, guest, wild))
                {
                    layer.Releases++;
                    layer.NextEncounter = space.Clock.LocalTime + 2;
                    return;
                }
                if (distance > 5) continue;
                var (attacker, victim) = layer.Battles % 2 == 0 ? (wild, guest) : (guest, wild);
                var composition = new ElementComposition(earth: 1f);
                Strike(space, attacker.Actor, victim.Actor, Mathf.Max(1, attacker.Actor.stats[S.damage]), composition);
                manager.ReleaseFallen(victim.Actor.id);
                layer.NextEncounter = space.Clock.LocalTime + 1;
                return;
            }
        }
    }

    /// <summary>通过原人物的护盾、境界、抗性和器官回调结算，只将确实发生的接触记在本地。</summary>
    private static DamageSettlement Strike(SubWorldRuntime space, Actor from, Actor to, float damage, ElementComposition element)
    {
        var result = to.GetExtend().ResolveHit(damage, ref element, from, AttackType.Other, false, null,
            contactOwnsFeedback: true);
        space.Layer.Battles++;
        space.Layer.LastImpact = space.Clock.LocalTime;
        space.Layer.ImpactAt = to.id;
        space.Layer.LastDamage = damage;
        space.Layer.Absorbed += result.ShieldAbsorbed;
        space.Layer.Wounds += result.HealthLost;
        return result;
    }

    /// <summary>取已学进攻术，在所在地形和时钟执行。施放中任何一方离场都停止后续结算。</summary>
    private static bool TryLocalSpell(SubWorldManager manager, SubWorldRuntime space, (Actor Actor, long Local) source,
        (Actor Actor, long Local) target)
    {
        var owner = source.Actor.GetExtend();
        if (!owner.HasCultisys<Xian>() || !space.TryGetActor(source.Local, out var left) ||
            !space.TryGetActor(target.Local, out var right)) return false;
        var start = left.GetComponent<Position>().value;
        var end = right.GetComponent<Position>().value;
        foreach (string id in LearnedSpellV4Abilities.KnownRecipes(owner, false))
        {
            if (LearnedSpellV4Abilities.AttackShape(id) == null) continue;
            var recipe = SpellV4Catalog.RecipeFor(id);
            if (recipe.UpfrontCost > owner.GetCultisys<Xian>().wakan || (start - end).magnitude > recipe.Range) continue;
            var battle = new SubWorldCombat(space);
            var caster = battle.Add(start, true, source.Actor.asset.id, source.Actor.data.health);
            var victim = battle.Add(end, false, target.Actor.asset.id, target.Actor.data.health);
            caster.Resource = recipe.UpfrontCost;
            caster.Power = owner.GetPowerLevel();
            victim.Power = target.Actor.GetExtend().GetPowerLevel();
            long victimId = target.Actor.id;
            battle.ConfirmHit = (unit, amount, element, point) =>
            {
                if (unit != victim || !target.Actor.isAlive() || right.IsNull || left.IsNull) return default;
                var result = Strike(space, source.Actor, target.Actor, amount, element);
                victim.Health = Mathf.Max(0, victim.Health - result.HealthLost);
                return result;
            };
            var aim = new CastAim(start, end, ((Vector2)(end - start)).normalized, victim.Id);
            var cast = WorldSpellCast.StartLocal(battle, caster, manager.EffectOrigin(space.InstanceId), recipe, aim, id, new SpellFieldIndex());
            if (cast == null) { battle.Close(); continue; }
            void End()
            {
                space.AfterStep = space.OnRetire = null;
                cast.Cancel();
                battle.Close();
            }
            if (!WakanResourceService.TrySpend(owner, recipe.UpfrontCost)) { End(); return false; }
            space.OnRetire = End;
            space.AfterStep = () =>
            {
                if (left.IsNull || right.IsNull || !source.Actor.isAlive() || !target.Actor.isAlive())
                {
                    End();
                    manager.ReleaseFallen(victimId);
                    return;
                }
                caster.Move(left.GetComponent<Position>().value);
                victim.Move(right.GetComponent<Position>().value);
                battle.Flush();
                cast.StepLocal();
                if (cast.Settled && !battle.Pending || !victim.Alive)
                {
                    End();
                    manager.ReleaseFallen(victimId);
                }
            };
            return true;
        }
        return false;
    }
}
