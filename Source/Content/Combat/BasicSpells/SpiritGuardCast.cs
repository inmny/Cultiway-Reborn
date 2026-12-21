using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal interface ISpellDamageGuard
{
    /// <summary>此刻仍可用于抵挡的额度。</summary>
    float Available { get; }
    void Absorb(ActorExtend target, BaseSimObject attacker, ref float damage);
}

/// <summary>把基础护盾接到统一的可消耗护盾阶段。</summary>
internal sealed class SpiritGuardDamageHook : ICanInit
{
    /// <summary>按受护人物查找正式生效的护盾，包含配方中的独立一拍。</summary>
    internal static readonly Dictionary<long, ISpellDamageGuard> SpiritGuards = new();

    /// <summary>按受护人物查找正式生效的陶盾，包含配方中的独立一拍。</summary>
    internal static readonly Dictionary<long, ISpellDamageGuard> ClayGuards = new();

    /// <summary>由内容初始化统一登记一次受击回调。</summary>
    public void Init() => ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Shield, OnHit);

    /// <summary>把减伤后的正伤害交给受击者此刻的基础护盾，先查护身罡。</summary>
    /// <param name="self">实际受击人物。</param>
    /// <param name="attacker">实际攻击来源，可能为空。</param>
    /// <param name="composition">本次伤害的组成。</param>
    /// <param name="attackType">原版受击类型。</param>
    /// <param name="damage">当前待结算伤害。</param>
    private static void OnHit(ActorExtend self, BaseSimObject attacker, ElementComposition composition,
        AttackType attackType, ref float damage)
    {
        if (damage <= 0f) return;
        var spaces = ModClass.I.SubWorldManager;
        bool away = spaces.TryGetVisitor(self.Base.id, out long instance, out long local);
        var body = away ? spaces.Get(instance)?.Combat?.ReadBody(local) : null;
        if (!away && SpiritGuards.TryGetValue(self.Base.id, out var guard) && guard.Available > 0f)
            guard.Absorb(self, attacker, ref damage);
        else if (!away && ClayGuards.TryGetValue(self.Base.id, out var clay) && clay.Available > 0f)
            clay.Absorb(self, attacker, ref damage);
        else if (self.Protection is { } protection && protection.Available(spaces.TimeOf(self.Base)) is { } charge)
        {
            if (charge == protection.Clay && CombatDamageEffects.IsResolvingReaction) return;
            float absorbed = charge.Absorb(self, spaces.TimeOf(self.Base), ref damage);
            if (body?.Protection == charge && absorbed > 0f)
                body.OnAbsorb?.Invoke(absorbed, ShieldAbsorptionScope.ContactFor(self) ?? body.Foot);
        }
        else if (body is { Protection: null, Shield: > 0f })
        {
            // 已保存的早期场内盾，以及没有法术持有者的额外盾值。
            float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref body.Shield, self);
            if (absorbed > 0f) body.OnAbsorb?.Invoke(absorbed, ShieldAbsorptionScope.ContactFor(self) ?? body.Foot);
        }
    }
}

/// <summary>短时护持施术者，罡面随剩余容量变薄。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
internal static class SpiritGuardCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpiritGuard", "skills/guard_blessing",
        6f, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
        Ready = static actor => !SpiritGuardDamageHook.SpiritGuards.ContainsKey(actor.id),
    };

    /// <summary>上游登记及事件导出使用的法术编号。</summary>
    internal const string AbilityId = "basic.spirit_guard";

    /// <summary>单次施放的固定吸收量和最长有效世界秒数。</summary>
    internal const float Capacity = 30f, Duration = 1.2f;

    /// <summary>自然收拢、破盾余势和接触痕迹的时长，单位为世界秒。</summary>
    internal const float SettleTime = .26f, ShatterTime = .32f, HitTime = .19f;

    /// <summary>破盾的主碎片抵达脚边地面所需的秒数。</summary>
    internal const float ShardFlightTime = .25f;

    /// <summary>聚锋护持的半角，命中方向与罡面轮廓使用同一边界。</summary>
    internal const float FrontHalfAngle = Mathf.PI / 3f;

    /// <summary>原版受击缺少撞点时沿来向在盾面取点；无来向时只在脚位留结算记录。</summary>
    /// <param name="outward">从人物朝实际来袭者的方向。</param>
    internal static Vector3 EstimateContact(Vector3 foot, float bodyHeight, Vector2 outward)
    {
        if (outward == Vector2.zero) return foot;
        float height = Mathf.Lerp(.52f, .28f, Mathf.Max(0f, -outward.y));
        return foot + new Vector3(outward.x * .52f, outward.y * .18f, height) * bodyHeight;
    }

    /// <summary>保存一击的坐标、时间和实际吸收量，供局部闪光使用。</summary>
    /// <param name="point">实际接触或由来向推算的位置。</param>
    /// <param name="outward">盾面向外的方向。</param>
    /// <param name="time">受击时的施放秒数。</param>
    /// <param name="amount">本次实际吸收量。</param>
    internal readonly struct GuardHit(Vector3 point, Vector2 outward, float time, float amount)
    {
        /// <summary>本次受击的世界位置和离地高度。</summary>
        internal readonly Vector3 Point = point;

        /// <summary>从人物向受击一侧的方向。</summary>
        internal readonly Vector2 Outward = outward;

        /// <summary>受击秒数和实际吸收点数。</summary>
        internal readonly float Time = time, Amount = amount;
    }
}
