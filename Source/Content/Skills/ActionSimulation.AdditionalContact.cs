using System.Collections.Generic;
using Cultiway.Utils.Extension;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.Skills;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>只在真实命中后抽取至多一个候选，未触发时不抽取候选编号。</summary>
    /// <param name="choice">已经编译的候选资料。</param><param name="result">真实接触结果。</param>
    private static CompiledConstructionContactOutcome SelectContactOutcome(CompiledConstructionRandomContact choice, ApplyAttackState result, Actor actor)
    {
        if (choice?.HasEffect != true || result != ApplyAttackState.Hit) return null;
        if (choice.Chance < 1f && !(actor == null ? Randy.randomChance(choice.Chance)
            : Fortune.Chance(actor.GetExtend(), FortuneUse.Reaction, choice.Chance))) return null;
        return choice.Outcomes[Randy.randomInt(0, choice.Outcomes.Count)];
    }

    /// <summary>按顺序完成同次追加伤害，每次回调后核对世界和目标，避免向池中替身继续作用。</summary>
    /// <param name="running">本次真实施放。</param><param name="node">实际接触部位。</param>
    /// <param name="target">真实人物。</param><param name="targetId">接触时确认的人物编号。</param>
    /// <param name="effects">已经编译的伤害资料。</param><param name="strength">接触位置或传播路程的余力倍率。</param>
    /// <param name="attempted">是否实际向共同受击入口提交了至少一份伤害。</param>
    /// <param name="contactDamage">是否向本次接触人物提交了伤害，用于真实致死后续作用。</param>
    /// <param name="settled">已确实结算到接触人物的结果，不混入控制者受伤。</param>
    private static bool ApplyAdditionalDamage(RunningCast running, int node, Actor target, long targetId,
        IReadOnlyList<CompiledConstructionContactDamage> effects, float strength, out bool attempted, out bool contactDamage,
        out DamageSettlement settled, bool contactOwnsFeedback = false)
    {
        attempted = contactDamage = false;
        settled = default;
        if (effects == null || effects.Count == 0) return true;
        float force = (node < 0 ? running.Power : running.Cast.RemainingForce(node)) * strength;
        if (strength <= 0f) return true;
        long generation = worldGeneration;
        bool targetWasAlive = target.isAlive() && target.hasHealth();
        foreach (CompiledConstructionContactDamage effect in effects)
        {
            CastAuthority owner = running.Owner(node);
            Actor receiver = effect.Target == ConstructionContactActor.Contact ? targetWasAlive ? target : null : owner.IsLive ? owner.Actor : null;
            if (receiver == null) continue;
            float amount = force * effect.PerForce + strength * (receiver.getHealth() * effect.PerHealth +
                UnityEngine.Mathf.Max(effect.MinimumBonus, receiver.getMaxHealth() * effect.PerMaxHealth));
            if (amount <= 0f) continue;
            var damage = owner.Damage;
            // 追加一份已确认接触的效果，不再触发只响应主动伤害的被动。
            damage.DamageOrigin = DamageOrigin.Reaction;
            damage.TargetID = receiver.data.id;
            damage.Damage = amount;
            damage.Element = effect.Element;
            damage.IgnoreDamageReduction = effect.IgnoreDamageReduction;
            if (effect.Source == ConstructionContactActor.Contact) damage.BindAttacker(target, targetId);
            attempted = true;
            contactDamage |= damage.TargetID == targetId;
            damage.ContactOwnsFeedback = contactOwnsFeedback && damage.TargetID == targetId;
            DamageSettlement result = GetHitEventSystem.Resolve(damage);
            if (damage.TargetID == targetId) settled += result;
            if (generation != worldGeneration || target.data?.id != targetId || targetWasAlive && (!target.isAlive() || !target.hasHealth())) return false;
        }
        return true;
    }
}
