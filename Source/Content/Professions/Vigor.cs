using System;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>在接触、承击或移动发生时才支付。战技后招沿用四代编排的费用，不能再按普通攻击重复扣款。</summary>
internal static class Vigor
{
    /// <summary>当次运气的身体位置。画面不参与受力和付费。</summary>
    internal enum Use { Force, Shell, Edge, Aspect, Screen, Wings, Fallen, Restore }

    /// <summary>确认本人斗气足够才开始动作。</summary>
    internal static bool Spend(ActorExtend owner, float demand)
    {
        if (demand <= 0 || !owner.HasCultisys<Knight>() || CombatControl.BlocksCast(owner.Base)) return false;
        using var cost = ConstructionResources.TryBegin(owner, SkillCastResources.Vigor.id, demand);
        if (cost == null) return false;
        cost.Commit();
        return true;
    }

    /// <summary>两界只使用本场脚点，区分正面、侧面和背后。</summary>
    private static bool Facing(Actor a, Actor b, out float side)
    {
        var worlds = ModClass.I.SubWorldManager;
        bool local = worlds.Locate(a, out var here, out var at);
        side = 0;
        if (local != worlds.Locate(b, out var there, out var to) || here != there) return false;
        if (!local) { at = a.current_position; to = b.current_position; }
        var delta = ((Vector2)(to - at)).normalized;
        side = Mathf.Abs(delta.x) < .1f ? 0 : Mathf.Sign(delta.x);
        return true;
    }

    /// <summary>低阶引气随真实武器接触。护体按来向和守势消耗，不能化解无来源的环境伤害。</summary>
    internal static void Contact(ActorExtend target, BaseSimObject source, ref ElementComposition elements,
        ref AttackType kind, ref float damage, ref bool ignore)
    {
        if (damage <= 0 || DamageResolutionContext.IsReaction || source is not Actor attacker ||
            attacker == target.Base || !attacker.TryGetExtend(out var owner) ||
            (!target.HasCultisys<Knight>() && !owner.HasCultisys<Knight>()) ||
            !Facing(target.Base, attacker, out float side)) return;
        if (kind == AttackType.Weapon && owner.TryGetComponent(out Knight knight) && knight.level >= 1 &&
            !CombatControl.Incapacitated(attacker) && Spend(owner, 1 + knight.level * .4f))
        {
            float drive = .06f + .012f * knight.level + .06f * knight.breath.Tempo;
            if (knight.oath.Upholds(Commitment.Duty.Courage) && target.GetPowerLevel() >= owner.GetPowerLevel())
                drive += .01f * knight.oath.Resolve;
            damage *= 1 + drive;
            VigorArt.Show(attacker, Use.Force, .47f, -side);
        }
        if (ignore || !target.TryGetComponent(out Knight guard) || guard.level < 2) return;
        var body = target.Base;
        bool right = ModClass.I.SubWorldManager.Locate(body, out var space, out _) ?
            space.Combat?.Scene?.FindPerson(body.id)?.FacingRight ?? false : body.flip;
        float front = side == 0 ? .65f : right == (side > 0) ? 1 : .3f;
        float resolve = guard.oath.Upholds(Commitment.Duty.Protect) ? guard.oath.Resolve * .015f : 0;
        float fraction = Mathf.Min(.65f, .12f + guard.breath.Guard * .3f + resolve);
        float stop = Mathf.Min(damage * fraction * front, (guard.level + 1) * (2 + guard.breath.Guard * 4));
        if (stop < .01f || !Spend(target, 1f + stop * .4f)) return;
        damage -= stop;
        VigorArt.Show(body, Use.Shell, .8f, side);
    }

    /// <summary>堕落后的掠夺只转走对手实际失去的体力。自身已满、友方和不能抵抗者均无收益。</summary>
    internal static void Drain(ActorExtend source, ActorExtend target, float damage)
    {
        if (!source.GetCultisys<Knight>().oath.Fallen || damage <= 0 || CombatControl.Incapacitated(target.Base) ||
            !Commitment.Directed(source.Base, target.Base) ||
            source.Base.kingdom?.isEnemy(target.Base.kingdom) != true) return;
        int need = source.Base.getMaxStamina() - source.Base.getStamina();
        int taken = Math.Min(need, Math.Min(target.Base.getStamina(), Mathf.CeilToInt(Mathf.Sqrt(damage))));
        if (taken <= 0 || !Spend(source, taken * .5f)) return;
        int before = target.Base.getStamina();
        target.Base.spendStamina(taken);
        source.Base.addStamina(before - target.Base.getStamina());
        VigorArt.Show(source.Base, Use.Fallen, .8f);
    }

    /// <summary>武技创法和传授都依据同一份实效、持械和次数约定。</summary>
    internal static SpellV4Design Pattern(string first,string second,string group,SpellEventKind when) =>
        new() { Rules = 4, Basis = first, WeaponGroup = group, Follow = second,
            On = when, AutoFollow = true,
            DamageFrequency = when == SpellEventKind.Damage ? SpellDamageFrequency.First : SpellDamageFrequency.Legacy };

    /// <summary>把已学习的真实术式付诸兵器。可接受的离手、命中、格挡和落地事件由原动作编译得出。</summary>
    internal static string Weave(ActorExtend owner, string first, string second, SpellEventKind when)
    {
        if (!owner.TryGetComponent(out Knight k) || k.level < 3 || !owner.Base.hasWeapon() ||
            !KnightTechniqueSkills.HasLearnedTechnique(owner, first) || !KnightTechniqueCatalog.TryGet(first, out var basis) ||
            !LearnedSpellV4Abilities.ReadRecipes(owner).Contains(second) ||
            owner.HasCultisys<Magic>() && MagicSpellProgressionService.CurrentTrial(owner) is { IsNull: false } draft &&
            draft.GetComponent<SkillContainer>().SkillEntityAssetID == second ||
            !SpellV4Catalog.TryGet(second, out var spell) || SpellV4Catalog.RecipeFor(second) is not { } recipe || !SpellPort.InScene(recipe) ||
            KnightTechniqueSkills.KnownVariants(owner).Count() >= 128) return null;
        var group = owner.Base.getWeaponAsset().group_id;
        if (!KnightTechniqueCatalog.GetByWeaponGroup(group).Contains(basis) ||
            basis.ActiveUse?.ConstructionFor(group) is not { Body: not null } motion ||
            (KnightSpellV4.Results(basis, motion) & when) == 0 ||
            SpellV4Catalog.ResultFollow(second, when) is not { } rule ||
            rule.RequireDirection && !KnightSpellV4.HasDirection(when)) return null;
        var design=Pattern(first,second,group,when);
        var compiled = SpellV4Creations.TryCompile(design);
        if (compiled?.Knight == null || KnightTechniqueSkills.HasLearnedTechnique(owner, compiled.Id)) return null;
        var skill = SpellV4Creations.LearnCreation(owner, compiled, first);
        if (skill.IsNull) return null;
        Knowledge.ResearchService.RecordSpell(owner, skill, true, first, second);
        return compiled.Id;
    }

    /// <summary>具备代表招式后，从本人所学的合法结果中选取一个新组合。</summary>
    internal static void Practice(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out Knight k) || k.level < 3 || k.confidence < 2 ||
            !owner.Base.hasWeapon() || !KnightTechniqueCatalog.TryGet(k.signature, out var basis) ||
            basis.ActiveUse?.ConstructionFor(owner.Base.getWeaponAsset().group_id) is not { Body: not null } motion) return;
        var available = KnightSpellV4.Results(basis, motion);
        foreach (var other in LearnedSpellV4Abilities.KnownRecipes(owner).OrderBy(x => x, StringComparer.Ordinal).Take(8))
        foreach (var when in SpellV4Catalog.IndividualResults(available))
            if (Weave(owner, k.signature, other, when) != null) return;
    }
}
