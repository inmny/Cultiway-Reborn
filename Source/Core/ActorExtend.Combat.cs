using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Cultiway.Abstract;
using Cultiway.Content;
using Cultiway.Content.Combat;
using Cultiway.Const;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Components;
using Cultiway.Debug;
using NeoModLoader.api.attributes;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Patch;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using HarmonyLib;
using strings;
using UnityEngine;

namespace Cultiway.Core;

public partial class ActorExtend
{
    /// <summary>本次在场期间上一次地块持续伤害的游戏时刻，独立于人物是否显示闪红。</summary>
    internal double LastTerrainHit = double.NegativeInfinity;

    /// <summary>通知已经实际扣除的生命及确认位置，原目标已回收时身份为空。</summary>
    internal static event Action<Actor, BaseSimObject, int, Vector3?> HealthLossConfirmed;
    /// <summary>保留原身份的实扣结算。按元素触发的能力在此读取实扣量，免疫或整笔被盾吸收时不派发。</summary>
    internal static event Action<ActorExtend, BaseSimObject, float, ElementComposition, AttackType> DamageSettled;
    /// <summary>只有实际消耗的盾量才通知寄托于护盾持有者的效果。</summary>
    internal static event Action<Actor, float> ShieldAbsorptionConfirmed;

    public static void RegisterCombatActionOnAttack(Action<ActorExtend, BaseSimObject, ListPool<CombatActionAsset>> action)
    {
        action_on_attack += action;
    }
    private static Action<ActorExtend, BaseSimObject, ListPool<CombatActionAsset>> action_on_attack;

    /// <summary>注册战斗动作已经真实启动后的副作用。</summary>
    public static void RegisterActionOnCombatStarted(Action<ActorExtend, BaseSimObject> action)
    {
        action_on_combat_started += action;
    }
    private static Action<ActorExtend, BaseSimObject> action_on_combat_started;
    private const float MinSkillCastRange = 18f;
    private const float MaxSkillCastRange = 64f;
    private const float CloseCombatCasterChance = 0.25f;
    private const float CasterPreferredRangeRatio = 0.65f;

    [Hotfixable]
    public bool TryToAttack(BaseSimObject target, Action kill_action = null, float bonus_area_effect = 0, bool do_checks = true)
    {
        SkillCasterContext carrierContext = SkillCasterContextService.Resolve(this);
        bool soulCarrier = carrierContext.IsValid && carrierContext.Kind == SkillCarrierKind.Soul;
        if (!soulCarrier && CombatWorldService.ShouldExecuteImmediateAttack(Base, target))
        {
            return CombatWorldService.TryExecuteImmediate(
                this,
                target,
                kill_action,
                bonus_area_effect,
                do_checks);
        }

        var actor = Base;
        if (do_checks)
        {
            if (actor.isInWaterAndCantAttack()) return false;
            if (!actor.isAttackPossible()) return false;
            if (target != null && !CanUseCombatActionAtCurrentDistance(target)) return false;
        }
        if (target.isRekt()) return false;
        if (actor.kingdom == null)
        {
            ModClass.LogError($"Actor {actor.id}({(actor.isActor() ? actor.a.asset.id : actor.b.asset.id)}) has no kingdom");
        }
        CombatActionAsset basic_attack_action = null;
        
        using var attack_action_pool = new ListPool<CombatActionAsset>();
        // 魂体没有拳脚、武器或肉身弹丸动作。
        if (!soulCarrier && (do_checks ? CanUseMeleeAttackAtCurrentDistance(target) : actor.hasMeleeAttack()))
        {
            basic_attack_action = WorldboxGame.CombatActions.AttackMelee;
        }
        else if (!soulCarrier &&
                 (do_checks ? CanUseRangeAttackAtCurrentDistance(target) : actor.hasRangeAttack()))
        {
            basic_attack_action = WorldboxGame.CombatActions.AttackRange;
        }
        
        if (basic_attack_action != null) basic_attack_action.AddToPool(attack_action_pool);
        // 加入原版技能
        if (do_checks ? CanUseVanillaSpellAtCurrentDistance(target) : actor.hasSpells() && actor.canUseSpells())
        {
            WorldboxGame.CombatActions.CastVanillaSpell.AddToPool(attack_action_pool);
        }
        // 所有 Core/Content 主动能力经同一入口参与战斗动作选择。
        using var activeAbilities = new ListPool<ActiveAbilityHandle>();
        using var activeAbilityWeights = new ListPool<int>();
        int activeAbilityWeight = ActiveAbilityService.CollectAiCandidates(
            this,
            target,
            activeAbilities,
            activeAbilityWeights);
        if (activeAbilityWeight > 0)
        {
            WorldboxGame.CombatActions.CastActiveAbility.AddToPool(
                attack_action_pool,
                Mathf.Min(activeAbilityWeight, 10));
        }
        action_on_attack?.Invoke(this, target, attack_action_pool);
        

        float target_size = target.stats[S.size];
        Vector3 target_pos = new Vector3(target.current_position.x, target.current_position.y);
        if (target.isActor() && target.a.is_moving && target.isFlying())
        {
            target_pos = Vector3.MoveTowards(target_pos, target.a.next_step_position, target_size * 3f);
        }
        float dist = Vector2.Distance(actor.current_position, target.current_position) + target.getHeight();
        Vector3 new_point = Toolbox.getNewPoint(actor.current_position.x, actor.current_position.y, target_pos.x, target_pos.y, dist - target_size, true);

        AttackData attack_data = new(actor, target.current_tile, new_point, actor.current_position, target, actor.kingdom, AttackType.Weapon,
            actor.haveMetallicWeapon(), true, actor.hasRangeAttack(), actor.getWeaponAsset().projectile, kill_action, bonus_area_effect);
        
        if (!attack_action_pool.Any() && basic_attack_action == null) return false;

        actor.startAttackCooldown();
        CombatActionAsset combatAction = null;
        bool combatActionDone = false;
        if (attack_action_pool.Any())
        {
            // 随机选择一个攻击动作
            combatAction = attack_action_pool.GetRandom();
            combatActionDone = combatAction.action(attack_data);
            if (!combatActionDone && !combatAction.basic && basic_attack_action != null)
            {
                // 如果不是普攻且失败了，那就尝试普攻
                combatAction = basic_attack_action;
                combatActionDone = combatAction.action(attack_data);
            }
        }
        else
        {
            combatAction = basic_attack_action;
            combatActionDone = combatAction.action(attack_data);
        }
        
        if (combatActionDone)
            actor.punchTargetAnimation(target.current_position, true, actor.hasRangeAttack());
        finishAttackAttempt(combatAction, combatActionDone);
        NotifyCombatActionStarted(target);
        return true;

        [Hotfixable]
        void finishAttackAttempt(CombatActionAsset combatActionAsset, bool combatActionSucceeded)
        {
            if (combatActionSucceeded)
            {
                actor.spendStamina(combatActionAsset.cost_stamina);
                actor.spendMana(combatActionAsset.cost_mana);
            }
            if (combatActionAsset.play_unit_attack_sounds && actor.asset.has_sound_attack)
            {
                MusicBox.playSound(actor.asset.sound_attack, actor.current_tile.x, actor.current_tile.y);
            }
            if (actor.needsFood() && Randy.randomBool())
            {
                actor.decreaseNutrition();
            }
            // TODO: 后坐力
        }
    }

    /// <summary>在统一执行器确认动作已启动后触发一次攻击侧副作用。</summary>
    internal void NotifyCombatActionStarted(BaseSimObject target)
    {
        action_on_combat_started?.Invoke(this, target);
    }

    /// <summary>
    /// 判断当前距离下是否能立即执行任意战斗动作。
    /// </summary>
    /// <param name="target">当前攻击目标。</param>
    /// <returns>近战、远程武器、原版法术或统一主动能力中任一项可用时返回 true。</returns>
    public bool CanUseCombatActionAtCurrentDistance(BaseSimObject target)
    {
        if (target.isRekt() || !YuanshenTravelService.CanTargetSoulCarrier(Base, target)) return false;
        return CanUsePhysicalAttackAtCurrentDistance(target) || CanUseMagicActionAtCurrentDistance(target);
    }

    /// <summary>
    /// 判断是否应该继续保留当前战斗目标。
    /// </summary>
    /// <param name="target">当前攻击目标。</param>
    /// <returns>已经能物理攻击，或可通过施法范围/可接近路径处理目标时返回 true。</returns>
    public bool CanKeepCombatTarget(BaseSimObject target)
    {
        if (target.isRekt() || !YuanshenTravelService.CanTargetSoulCarrier(Base, target)) return false;
        return CanUsePhysicalAttackAtCurrentDistance(target) || CanKeepMagicCombatTarget(target);
    }

    /// <summary>
    /// 判断当前距离下是否能立即执行修士侧的法术类动作。
    /// </summary>
    /// <param name="target">当前攻击目标。</param>
    /// <returns>原版法术或统一主动能力可用时返回 true。</returns>
    public bool CanUseMagicActionAtCurrentDistance(BaseSimObject target)
    {
        if (target.isRekt()) return false;
        if (!IsAtPreferredSkillCombatDistance(target)) return false;

        return CanUseVanillaSpellAtCurrentDistance(target)
               || ActiveAbilityService.CountUsableCombatAbilities(this, target) > 0;
    }

    /// <summary>
    /// 判断指定技能容器在当前距离下是否可以释放。
    /// </summary>
    /// <param name="skill">技能容器实体。</param>
    /// <param name="target">当前攻击目标。</param>
    /// <returns>目标、距离和施法资源都满足时返回 true。</returns>
    public bool CanUseSkillContainerAtCurrentDistance(Entity skill, BaseSimObject target,
        SkillCastFundingSource fundingSource = SkillCastFundingSource.CasterResources)
    {
        if (target.isRekt()) return false;
        if (!IsWithinSkillCastRange(target)) return false;
        if (!IsAtPreferredSkillCombatDistance(target)) return false;
        return CanCastSkillContainer(skill, target, fundingSource);
    }

    /// <summary>
    /// 判断当前距离下是否能执行原版物理攻击。
    /// </summary>
    private bool CanUsePhysicalAttackAtCurrentDistance(BaseSimObject target)
    {
        SkillCasterContext context = SkillCasterContextService.Resolve(this);
        if (context.IsValid && context.Kind == SkillCarrierKind.Soul) return false;
        return CanUseMeleeAttackAtCurrentDistance(target) || CanUseRangeAttackAtCurrentDistance(target);
    }

    /// <summary>
    /// 判断当前距离下是否能执行原版近战攻击。
    /// </summary>
    private bool CanUseMeleeAttackAtCurrentDistance(BaseSimObject target)
    {
        if (target == null || !Base.hasMeleeAttack()) return false;
        if (target.position_height > 0f) return false;
        return Base.isInAttackRange(target);
    }

    /// <summary>
    /// 判断当前距离下是否能执行原版远程武器攻击。
    /// </summary>
    private bool CanUseRangeAttackAtCurrentDistance(BaseSimObject target)
    {
        if (target == null || !Base.hasRangeAttack()) return false;
        return Base.isInAttackRange(target);
    }

    /// <summary>
    /// 判断当前距离下是否能执行原版法术动作。
    /// </summary>
    private bool CanUseVanillaSpellAtCurrentDistance(BaseSimObject target)
    {
        if (target == null) return false;
        return Base.hasSpells() && Base.canUseSpells() && IsWithinSkillCastRange(target) &&
               IsAtPreferredSkillCombatDistance(target);
    }

    /// <summary>
    /// 判断法术类动作是否足以让行为树继续保留当前目标。
    /// </summary>
    private bool CanKeepMagicCombatTarget(BaseSimObject target)
    {
        if (!HasAnyMagicAction(target)) return false;
        if (IsWithinMagicCombatRange(target)) return true;
        return CanApproachTargetForMagic(target);
    }

    /// <summary>
    /// 判断技能容器是否满足释放前置条件并且目标在最大施法距离内。
    /// </summary>
    private bool CanCastSkillContainer(Entity skill, BaseSimObject target,
        SkillCastFundingSource fundingSource = SkillCastFundingSource.CasterResources)
    {
        if (!CanPrepareSkillContainer(skill, target, fundingSource)) return false;
        return IsWithinSkillCastRange(target);
    }

    /// <summary>
    /// 判断技能容器是否具备准备释放的基础条件。
    /// </summary>
    public bool CanPrepareSkillContainer(Entity skill, BaseSimObject target,
        SkillCastFundingSource fundingSource = SkillCastFundingSource.CasterResources)
    {
        if (!GeneralSettings.EnableSkillSystems) return false;
        if (CombatControl.BlocksCast(Base)) return false;
        if (skill.IsNull || !skill.HasComponent<SkillContainer>()) return false;
        if (target != null && target.isRekt()) return false;

        return SkillCastCost.GetAffordableStepLimit(this, skill, fundingSource) > 0;
    }

    /// <summary>
    /// 判断目标是否在技能最大施法距离内。
    /// </summary>
    private bool IsWithinSkillCastRange(BaseSimObject target)
    {
        if (target == null) return false;
        var range = GetSkillCastRange(target) + target.stats[S.size];
        return Toolbox.SquaredDistVec2Float(Base.current_position, target.current_position) <= range * range;
    }

    /// <summary>
    /// 判断目标是否进入任意已准备主动能力或原版法术的最远作用距离。
    /// </summary>
    private bool IsWithinMagicCombatRange(BaseSimObject target)
    {
        if (target == null) return false;
        float range = GetPreparedMagicCombatRange(target);
        range += target.stats[S.size];
        return Toolbox.SquaredDistVec2Float(Base.current_position, target.current_position) <= range * range;
    }

    private float GetPreparedMagicCombatRange(BaseSimObject target)
    {
        float range = ActiveAbilityService.ResolveMaxPreparedCombatRange(this, target);
        if (Base.hasSpells() && Base.canUseSpells())
        {
            range = Mathf.Max(range, GetSkillCastRange(target));
        }
        return range;
    }

    /// <summary>
    /// 判断目标是否进入当前战斗风格期望的出手距离。
    /// </summary>
    private bool IsAtPreferredSkillCombatDistance(BaseSimObject target)
    {
        if (target == null) return false;
        var range = GetDesiredCombatDistance(target) + target.stats[S.size];
        return Toolbox.SquaredDistVec2Float(Base.current_position, target.current_position) <= range * range;
    }

    /// <summary>
    /// 计算独立于原版物理攻击范围的技能最大施法距离。
    /// </summary>
    public float GetSkillCastRange(BaseSimObject target)
    {
        var base_range = Mathf.Max(Base.getAttackRange(), MinSkillCastRange);
        var power_bonus = Mathf.Max(0f, GetPowerLevel());
        return Mathf.Min(MaxSkillCastRange, base_range + power_bonus);
    }

    /// <summary>
    /// 计算单位对当前目标实际想要靠近到的出手距离。
    /// </summary>
    private float GetDesiredCombatDistance(BaseSimObject target)
    {
        var physical_range = Base.getAttackRange();
        var magicRange = GetPreparedMagicCombatRange(target);
        if (!Base.hasMeleeAttack()) return magicRange;
        if (!HasAnyMagicAction(target)) return physical_range;
        if (!CanPreferPhysicalCombatDistance(target)) return magicRange;

        var caster_chance = GetCasterCombatStyleChance(target);
        if (StableCombatRoll(Base, target) > caster_chance) return physical_range;

        return Mathf.Lerp(physical_range, magicRange, CasterPreferredRangeRatio);
    }

    /// <summary>
    /// 判断当前目标是否适合让单位选择近战距离作为期望距离。
    /// </summary>
    private bool CanPreferPhysicalCombatDistance(BaseSimObject target)
    {
        if (target.isRekt()) return false;
        if (!Base.hasMeleeAttack()) return false;
        if (target.position_height > 0f) return false;
        if (Base.isWaterCreature())
        {
            if (!target.isInLiquid() && !Base.asset.force_land_creature) return false;
        }
        else if (target.isInLiquid())
        {
            return false;
        }

        return IsTargetOnSameReachableIsland(target);
    }

    /// <summary>
    /// 判断单位是否能为了施法继续向目标所在位置靠近。
    /// </summary>
    private bool CanApproachTargetForMagic(BaseSimObject target)
    {
        if (target.isRekt()) return false;
        return IsTargetOnSameReachableIsland(target);
    }

    /// <summary>
    /// 判断目标当前位置是否处在单位可正常寻路接近的同一岛屿上。
    /// </summary>
    private bool IsTargetOnSameReachableIsland(BaseSimObject target)
    {
        if (target.isRekt() || target.current_tile == null || Base.current_tile == null) return false;
        if (target.isActor() && target.a.isInsideSomething()) return false;
        return target.current_tile.isSameIsland(Base.current_tile);
    }

    /// <summary>
    /// 判断单位是否拥有可准备的法术类动作。
    /// </summary>
    private bool HasAnyMagicAction(BaseSimObject target)
    {
        if (target.isRekt()) return false;
        if (Base.hasSpells() && Base.canUseSpells()) return true;
        return ActiveAbilityService.HasPreparedCombatAbility(this, target);
    }

    /// <summary>
    /// 计算当前单位对目标采用偏施法距离作战的概率。
    /// </summary>
    private float GetCasterCombatStyleChance(BaseSimObject target)
    {
        var chance = CloseCombatCasterChance;
        if (!Base.hasWeapon()) chance += 0.25f;
        chance += Mathf.Clamp(ActiveAbilityService.CountPreparedCombatAbilities(this, target), 0, 8) * 0.03f;
        chance += Mathf.Clamp01(GetPowerLevel() / 10f) * 0.1f;

        if (target?.isActor() ?? false)
        {
            var threat = target.a.GetExtend().GetPowerLevel() - GetPowerLevel();
            chance += Mathf.Clamp(threat, -2f, 4f) * 0.08f;
        }

        return Mathf.Clamp01(chance);
    }

    /// <summary>
    /// 为 actor-target 对生成稳定随机值，避免同一对目标每帧切换战斗风格。
    /// </summary>
    private static float StableCombatRoll(Actor actor, BaseSimObject target)
    {
        unchecked
        {
            var hash = actor.data.id * 73856093L ^ target.getID() * 19349663L;
            hash = (hash << 13) ^ hash;
            var value = (hash * (hash * hash * 15731L + 789221L) + 1376312589L) & 0x7fffffff;
            return value / (float)0x7fffffff;
        }
    }

    public void GetHit(float damage, ref ElementComposition damage_composition, BaseSimObject attacker,
        AttackType attack_type_for_vanilla = AttackType.Other, bool ignore_damage_reduction = false,
        float? attacker_power_level_override = null) => ResolveHit(damage, ref damage_composition, attacker,
        attack_type_for_vanilla, ignore_damage_reduction, attacker_power_level_override);

    /// <summary>沿原伤害规则扣除生命和护盾，把实际结果交给调用者。</summary>
    /// <param name="damage">进入结算的伤害。</param><param name="damage_composition">当前伤害构成。</param>
    /// <param name="attacker">实际攻击者。</param><param name="attack_type_for_vanilla">原版伤害类型。</param>
    /// <param name="ignore_damage_reduction">是否略过部分抗性。</param>
    /// <param name="attacker_power_level_override">施放时冻结的境界。</param>
    /// <param name="metallic_weapon">原版攻击冻结的材质，仅用于受伤显示。</param>
    [Hotfixable]
    internal DamageSettlement ResolveHit(float damage, ref ElementComposition damage_composition, BaseSimObject attacker,
        AttackType attack_type_for_vanilla, bool ignore_damage_reduction, float? attacker_power_level_override,
        bool? metallic_weapon = null, Vector3? contactPoint = null, bool usesDefenseSurface = false,
        bool contactOwnsFeedback = false)
    {
        if (Base == attacker) return default;
        if (Base.isAlive() && Base.data.health > 0)
        {
            RecordRecentAttacker(attacker);
            CombatWorldService.RecordAttackAttempt(attacker, Base);
        }

        if (!Base.isAlive() || Base.data.health <= 0)
        {
            return default;
        }
        if (Base.hasStatus("invincible"))
        {
            CombatWorldService.RecordDamageOutcome(attacker, Base, 0f, true);
            return ConfirmReaction(new DamageSettlement(0, 0, immune: true));
        }

        var damage_debug = CombatDamageDebug.ShouldLog(this, attacker)
            ? CombatDamageDebug.StartRecord(this, attacker, damage, ref damage_composition, attack_type_for_vanilla,
                ignore_damage_reduction)
            : null;

        using var shield = new ShieldAbsorptionScope(this, contactPoint, usesDefenseSurface);
        action_before_be_attacked?.Invoke(this, attacker, ref damage_composition, ref attack_type_for_vanilla, ref damage, ref ignore_damage_reduction);
        if (damage_debug != null)
        {
            damage_debug.DamageAfterPreActions = damage;
            damage_debug.AttackType = attack_type_for_vanilla.ToString();
            damage_debug.IgnoreDamageReduction = ignore_damage_reduction;
            CombatDamageDebug.RefreshComposition(damage_debug, this, ref damage_composition);
        }

        var attacker_power_level = attacker_power_level_override ??
                                   (((attacker?.isActor() ?? false) && !attacker.isRekt())
                                       ? attacker.a.GetExtend().GetPowerLevel()
                                       : SourcelessDamageLevels.GetLevel(attack_type_for_vanilla));
        var power_level = GetDefensePowerLevel(attacker_power_level, damage);
        var power_level_gap = power_level - attacker_power_level;
        var should_apply_minimum_damage = ShouldApplyMinimumDamage(damage, power_level_gap);
        if (damage_debug != null)
        {
            damage_debug.AttackerPowerLevel = attacker_power_level;
            damage_debug.TargetPowerLevel = power_level;
            damage_debug.PowerLevelGap = power_level_gap;
            damage_debug.MinimumDamageEligible = should_apply_minimum_damage;
            damage_debug.DamageBeforePowerSuppression = damage;
        }
        damage = ReduceIncoming(damage, power_level_gap, should_apply_minimum_damage,
            s_armor, ref damage_composition, damage_debug, ignore_damage_reduction);

        var ineffective_hit_chance = GetIneffectiveHitChance(damage, power_level_gap);
        var ineffective_hit = Fortune.Deflect(this, ineffective_hit_chance, damage, attack_type_for_vanilla,
            attacker == null && !attacker_power_level_override.HasValue);
        if (damage_debug != null)
        {
            damage_debug.IneffectiveHitChance = ineffective_hit_chance;
            damage_debug.IneffectiveHit = ineffective_hit;
        }

        if (ineffective_hit)
        {
            if (damage_debug != null)
            {
                damage_debug.FinalDamage = 0f;
                CombatDamageDebug.Log(damage_debug);
            }
            CombatWorldService.RecordDamageOutcome(attacker, Base, 0f, true);
            ResolveIneffectiveHit(attacker);
            return ConfirmReaction(new DamageSettlement(0, shield.Absorbed));
        }
        
        // 触发被攻击事件（在实际受到伤害之前）
        if (damage > 0 && attacker != null)
        {
            action_on_be_attacked?.Invoke(this, attacker, damage);
        }
        BaseSimObject attributionAttacker = ResolveAttributionAttacker(attacker);
        if (attributionAttacker != null && !attributionAttacker.isRekt() && attributionAttacker.isActor())
        {
            var damage_before_vanilla_special = damage;
            Base.checkSpecialAttackLogic(
                attributionAttacker.a,
                attack_type_for_vanilla,
                damage,
                out var final_damage);
            AchievementLibrary.clone_wars.checkBySignal(
                new ValueTuple<Actor, Actor>(Base, attributionAttacker.a));
            damage = Math.Min(damage, final_damage);
            if (damage_debug != null)
            {
                damage_debug.DamageBeforeVanillaSpecial = damage_before_vanilla_special;
                damage_debug.VanillaSpecialFinalDamage = final_damage;
            }
            var damage_before_minimum = damage;
            damage = ApplyMinimumDamage(damage, should_apply_minimum_damage);
            if (damage_debug != null)
            {
                damage_debug.MinimumDamageAppliedAfterVanillaSpecial = damage > damage_before_minimum;
            }
        }
        else if (damage_debug != null)
        {
            damage_debug.DamageBeforeVanillaSpecial = damage;
            damage_debug.VanillaSpecialFinalDamage = damage;
        }

        ApplyFinalDamageActions(attacker, damage_composition, attack_type_for_vanilla, ref damage);

        if (damage_debug != null)
        {
            damage_debug.FinalDamage = damage;
            CombatDamageDebug.Log(damage_debug);
        }
        CombatWorldService.RecordDamageOutcome(attacker, Base, damage, false);
        if (damage > 0f)
        {
            OnDamageResolved(attacker, damage, damage_composition, attack_type_for_vanilla);
        }
        Actor victim = Base;
        ActorData identity = victim.data;
        bool nativeImmune = victim.is_invincible;
        int lost = PatchActor.MeasureHit(
            victim,
            damage,
            pFlash: damage >= 1,
            pAttackType: attack_type_for_vanilla,
            pAttacker: attributionAttacker);
        if (lost > 0) Testing.ExperimentSession.Current?.Add("hit.healthLost", lost);
        var settlement = new DamageSettlement(lost, shield.Absorbed, lost == 0 && nativeImmune);
        if (victim.data == identity)
        {
            ConfirmReaction(settlement);
        }
        if (lost > 0)
        {
            if (victim.data == identity) DamageSettled?.Invoke(this, attacker, lost, damage_composition, attack_type_for_vanilla);
            HealthLossConfirmed?.Invoke(victim.data == identity ? victim : null, attacker, lost, contactPoint);
        }
        RestoreSpatialRetaliationTarget(attacker, attributionAttacker);
        return settlement;

        DamageSettlement ConfirmReaction(DamageSettlement settled)
        {
            if (settled.ShieldAbsorbed > 0f) ShieldAbsorptionConfirmed?.Invoke(Base, settled.ShieldAbsorbed);
            if (!contactOwnsFeedback && Base.isAlive() && (attacker != null || contactPoint.HasValue || settled.ShieldAbsorbed > 0f))
            {
                Vector2 away = contactPoint.HasValue ? Base.current_position - (Vector2)contactPoint.Value :
                    attacker != null ? Base.current_position - attacker.current_position : Vector2.zero;
                ActorActions.ShowDamage(Base, settled, away, World.world.getCurWorldTime());
            }
            return settled;
        }
    }

    /// <summary>把临时命魂攻击的原版关系、成就和死亡归属解析到唯一身份所有者。</summary>
    private static BaseSimObject ResolveAttributionAttacker(BaseSimObject attacker)
    {
        if (attacker?.isActor() != true || attacker.isRekt() ||
            !attacker.a.TryGetExtend(out ActorExtend carrier)) return attacker;
        SkillCasterContext context = SkillCasterContextService.Resolve(carrier);
        return context.IsValid && context.Kind == SkillCarrierKind.Soul && context.Carrier == carrier &&
               context.Owner?.Base != null && !context.Owner.Base.isRekt()
            ? context.Owner.Base
            : attacker;
    }

    /// <summary>原版关系归属本体后，仍让受击者就近追击实际施法的临时命魂。</summary>
    private void RestoreSpatialRetaliationTarget(
        BaseSimObject spatialAttacker,
        BaseSimObject attributionAttacker)
    {
        if (spatialAttacker == null || spatialAttacker == attributionAttacker || spatialAttacker.isRekt() ||
            !Base.isAlive() || Base.attack_target != attributionAttacker ||
            Base.shouldIgnoreTarget(spatialAttacker) ||
            !Base.canAttackTarget(spatialAttacker, pCheckForFactions: false)) return;
        Base.setAttackTarget(spatialAttacker);
    }

    /// <summary>实体和演武副本共用境界压制、元素抗性、数值上限与最低伤害，生命与护盾仍由归属方结算。</summary>
    internal static float ReduceIncoming(float damage, float power_level_gap, bool should_apply_minimum_damage,
        float[] armor, ref ElementComposition damage_composition, CombatDamageDebugRecord damage_debug = null,
        bool ignore_damage_reduction = false)
    {
        if (!ignore_damage_reduction)
        {
            damage = ApplyPowerSuppression(damage, power_level_gap);

            if (damage_debug != null)
            {
                damage_debug.DamageAfterPowerSuppression = damage;
                damage_debug.DamageBeforeResistance = damage;
            }

            if (damage >= 1)
            {
                var damage_ratio = GetDamageReductionPassRatio(armor, ref damage_composition, damage_debug);
                damage = ApplyResistance(damage, damage_ratio);
            }
        }
        else if (damage_debug != null)
        {
            damage_debug.DamageAfterPowerSuppression = damage;
            damage_debug.DamageBeforeResistance = damage;
        }

        if (damage_debug != null) damage_debug.DamageAfterResistance = damage;
        var damage_before_minimum = damage;
        damage = ApplyMinimumDamage(damage, should_apply_minimum_damage);
        if (damage_debug != null)
        {
            damage_debug.DamageBeforeMinimum = damage_before_minimum;
            damage_debug.DamageAfterMinimum = damage;
            damage_debug.MinimumDamageAppliedBeforeIneffective = damage > damage_before_minimum;
        }

        return damage;
    }

    /// <summary>战斗和地表行程都在单次压制后应用相同的抗性比例。</summary>
    internal static float ApplyResistance(float damage, float ratio) =>
        Mathf.Clamp(damage * ratio, 0, int.MaxValue >> 2);

    internal static float ApplyPowerSuppression(float damage, float gap) => gap <= 0f ? damage :
        Mathf.Log(Mathf.Max(damage, 1), Mathf.Pow(DamageCalcHyperParameters.PowerBase, gap));

    internal static float GetDamageReductionPassRatio(float[] s_armor, ref ElementComposition damage_composition,
        CombatDamageDebugRecord damage_debug)
    {
        var damage_ratio = 1 - s_armor[ElementIndex.Entropy + 1];
        var five_element_pass_ratio = 1f;
        var polarity_pass_ratio = 1f;
        var polarity_entropy_pass_ratio = 1f;
        var entropy_pass_ratio = 1 - s_armor[ElementIndex.Entropy];

        var total_ratio = 0f;
        var sum = 0f;
        for (var i = 0; i < 5; i++)
        {
            total_ratio += damage_composition[i] * (1 - s_armor[i]);
            sum += damage_composition[i];
        }
        if (sum > 0)
        {
            five_element_pass_ratio = total_ratio / sum;
            damage_ratio *= five_element_pass_ratio;
        }

        total_ratio = 0f;
        sum = 0f;
        for (var i = 5; i < 7; i++)
        {
            total_ratio += damage_composition[i] * (1 - s_armor[i]);
            sum += damage_composition[i];
        }

        if (sum > 0)
        {
            polarity_pass_ratio = total_ratio / sum;
            polarity_entropy_pass_ratio = entropy_pass_ratio;
            damage_ratio *= polarity_pass_ratio * polarity_entropy_pass_ratio;
        }

        damage_ratio *= entropy_pass_ratio;

        if (damage_debug != null)
        {
            damage_debug.FiveElementPassRatio = five_element_pass_ratio;
            damage_debug.PolarityPassRatio = polarity_pass_ratio;
            damage_debug.PolarityEntropyPassRatio = polarity_entropy_pass_ratio;
            damage_debug.EntropyPassRatio = entropy_pass_ratio;
            damage_debug.TotalPassRatio = damage_ratio;
        }

        return damage_ratio;
    }

    /// <summary>
    /// 判断本次伤害是否应套用同境界/高打低的最低伤害保护。
    /// </summary>
    internal static bool ShouldApplyMinimumDamage(float damage, float power_level_gap)
    {
        if (damage <= 0) return false;
        if (power_level_gap > 0) return false;
        return true;
    }

    /// <summary>
    /// 在满足境界规则时，把结算伤害抬到至少 1 点。
    /// </summary>
    internal static float ApplyMinimumDamage(float damage, bool should_apply_minimum_damage)
    {
        return should_apply_minimum_damage ? Mathf.Max(damage, 1f) : damage;
    }

    /// <summary>
    /// 判断低境界攻击高境界时是否应按无效命中处理。
    /// </summary>
    private static float GetIneffectiveHitChance(float damage, float power_level_gap)
    {
        if (damage <= 0 || power_level_gap <= 0) return 0f;

        var chance = 1f - Mathf.Pow(0.5f, power_level_gap);
        return Mathf.Clamp01(chance);
    }

    private void ResolveIneffectiveHit(BaseSimObject attacker)
    {
        if (attacker.isRekt() || !attacker.isActor()) return;
        if (TacticalCombatSettings.Enabled) return;

        var actor = attacker.a;
        if (actor.has_attack_target && actor.attack_target == Base)
        {
            actor.clearAttackTarget();
        }
        attacker.ignoreTarget(Base);
        actor.makeWait(0.3f);
    }

    /// <summary>
    /// 记录最近攻击者，确保无效命中也能被后续施法规划识别为反击候选；原版 attackedBy 仍只由实际受击流程维护。
    /// </summary>
    private void RecordRecentAttacker(BaseSimObject attacker)
    {
        if (attacker.isRekt() || attacker == Base || !attacker.isActor()) return;

        var now = (float)World.world.map_stats.world_time;
        PruneRecentAttackers(now);

        var attackerId = attacker.getID();
        for (var i = 0; i < _recent_attackers.Count; i++)
        {
            if (_recent_attackers[i].AttackerId != attackerId) continue;
            _recent_attackers.RemoveAt(i);
            break;
        }

        _recent_attackers.Add(new RecentAttackerRecord(attacker, attackerId, now));
    }

    /// <summary>
    /// 返回短期内攻击过该单位的所有有效单位，并清理已死亡、复用或过期的记录。
    /// </summary>
    public List<BaseSimObject> GetRecentAttackersSnapshot()
    {
        var now = (float)World.world.map_stats.world_time;
        PruneRecentAttackers(now);

        var result = new List<BaseSimObject>(_recent_attackers.Count);
        for (var i = _recent_attackers.Count - 1; i >= 0; i--)
        {
            result.Add(_recent_attackers[i].Attacker);
        }

        return result;
    }

    /// <summary>
    /// 清理不再处于反击窗口内的最近攻击者记录。
    /// </summary>
    private void PruneRecentAttackers(float now)
    {
        for (var i = _recent_attackers.Count - 1; i >= 0; i--)
        {
            var record = _recent_attackers[i];
            if (now - record.LastAttackTime <= RecentAttackerLifetime && IsRecentAttackerStillValid(record)) continue;
            _recent_attackers.RemoveAt(i);
        }
    }

    /// <summary>
    /// 判断记录中的攻击者引用是否仍指向同一个存活单位，避免对象复用污染目标池。
    /// </summary>
    private static bool IsRecentAttackerStillValid(RecentAttackerRecord record)
    {
        var attacker = record.Attacker;
        if (attacker.isRekt() || !attacker.isActor()) return false;
        return attacker.getID() == record.AttackerId;
    }

    private readonly struct RecentAttackerRecord
    {
        public readonly BaseSimObject Attacker;
        public readonly long AttackerId;
        public readonly float LastAttackTime;

        public RecentAttackerRecord(BaseSimObject attacker, long attackerId, float lastAttackTime)
        {
            Attacker = attacker;
            AttackerId = attackerId;
            LastAttackTime = lastAttackTime;
        }
    }

}
