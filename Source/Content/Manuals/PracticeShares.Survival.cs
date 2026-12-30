using System;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

internal static partial class PracticeShares
{
    /// <summary>只在保命顺序末尾和真实扣血后登记，动作、特效和模拟估价都不扣款。</summary>
    internal static void RegisterRescues()
    {
        ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Reconstitution, Reconstitute);
        ActorExtend.DamageSettled += Escape;
    }

    /// <summary>同一套已学篇章、角色与兼修约束决定整具申请和现有效果。</summary>
    internal static CultibookAsset Claimant(ActorExtend owner)
    {
        if (!GeneralSettings.EnableCultibookSystems || !owner.HasCultisys<Xian>() ||
            !owner.TryGetComponent(out ActorCultibookState state) || state.MainCultibook?.Pattern == null ||
            state.MainCultibook.Clause == null && state.Notes?.Aids is not { Length: > 0 }) return null;
        return new ManualFlow(owner, state.MainCultibook, state).WholeSource;
    }

    /// <summary>只有有效的真血篇能支取旧血。其他整具用途不能代领。</summary>
    internal static bool CanReform(ActorExtend owner) => Claimant(owner)?.Clause is { Use: PracticeUse.Vitality };

    /// <summary>整具转化须能收下整份产出和随之而来的负担，否则原样交给拆分。</summary>
    internal static bool TakeWhole(ActorExtend owner, Remains body)
    {
        if (body.Units <= 0 || Claimant(owner) is not { Clause: { } clause } book ||
            book.id != body.Claim || !Remains.HasBody(owner)) return false;
        var balance = Read(owner) ?? new PracticeReserve { Day = Today(owner) };
        double amount = body.Units * clause.Fraction;
        if (amount <= 0 || balance.Burden + amount * clause.Residue > 100) return false;
        if (clause.Use == PracticeUse.Vitality)
        {
            if (amount + balance.Raw + balance.Essence > PracticeReserve.Capacity) return false;
            balance.Raw += amount;
        }
        else if (!PrepareLot(owner, ref balance, body, clause, amount)) return false;
        balance.Burden += amount * clause.Residue;
        owner.GetOrAddComponent<PracticeReserve>() = balance;
        Ways.Witness(owner,book);
        ResultArt.Show(PracticeArt.Intake(clause), owner.Base,
            start: (body.Space, new Vector2(body.X, body.Y), body.Source));
        return true;
    }

    /// <summary>只有本人肉身仍可重塑时才支付，保持身份、控制权和实际脚点。</summary>
    private static void Reconstitute(ActorExtend owner, BaseSimObject attacker, ElementComposition composition,
        AttackType attack, ref float damage)
    {
        var actor = owner.Base;
        if (actor.data.health <= 0 || damage < actor.data.health || actor.is_invincible ||
            attack is AttackType.Divine or AttackType.Metamorphosis or AttackType.Age ||
            !owner.HasComponent<PracticeReserve>() || !CanReform(owner) || !Remains.HasBody(owner)) return;
        var next = Read(owner).Value;
        if (!next.TryRestore()) return;
        owner.GetComponent<PracticeReserve>() = next;
        damage = 0;
        actor.setHealth(Math.Max(1, actor.getMaxHealthPercent(.35f)));
        ResultArt.Show(PracticeArt.Restore, actor);
    }

    /// <summary>实际受伤跌入危急区后，按所在场地的通路后撤，封路、已有运动和主动控制不扣款。</summary>
    private static void Escape(ActorExtend owner, BaseSimObject attacker, float lost,
        ElementComposition composition, AttackType attack)
    {
        var actor = owner.Base;
        if (lost <= 0 || !actor.hasHealth() || actor.getHealthRatio() > .3f ||
            attacker == null || !attacker.isActor() || attacker.a == actor ||
            !owner.HasComponent<PracticeReserve>() || CombatDamageEffects.IsResolvingReaction ||
            ControllableUnit.isControllingUnit(actor) || CombatControl.BlocksMovement(actor) ||
            !CanReform(owner) || !Remains.HasBody(owner) ||
            !FormationSpace.Together(actor, attacker.a, out var space, out var foot, out var threat)) return;
        var next = Read(owner).Value;
        if (next.Essence < 3 || next.Burden > 95) return;
        Vector2 direction = ((Vector2)(foot - threat)).normalized;
        if (direction == Vector2.zero) return;
        const float duration = .25f;
        var offset = direction * 3;
        if (space == null)
        {
            if (ConstructedActorImpulse.Owns(actor) || !WindStepCast.CanReach(actor,
                    new ActiveAbilityTarget(null, (Vector2)foot + offset), "practice.escape")) return;
            ConstructedActorImpulse.BeginDirected(actor, offset / duration, duration, CombatTerrain.BodyTerrain);
        }
        else
        {
            var scene = space.Combat?.Scene;
            if (scene?.FindPerson(actor.id) is not { Alive: true, Forced: false } body ||
                scene.FrozenAt(body) || !CombatTravel.Open(scene, body.Foot, (Vector2)body.Foot + offset, StepKind.Retreat)) return;
            body.Push(scene.Time, offset, 0, duration);
        }
        next.Essence -= 3;
        next.Burden += 5;
        next.Escapes++;
        owner.GetComponent<PracticeReserve>() = next;
        ResultArt.Show(PracticeArt.Escape, actor);
    }
}
