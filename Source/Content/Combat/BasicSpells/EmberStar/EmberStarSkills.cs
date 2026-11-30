using System;
using Cultiway.Abstract;
using Cultiway.Content.Skills;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Combat.BasicSpells.EmberStar;

/// <summary>烬星的技能栏资料及原有冷却存档。</summary>
internal sealed class EmberStarSkills : ICanInit
{
    private const float Cost = 27f;
    private const float Range = 19f;

    internal static BasicSpellDefinition Registration => new("v4.ember_star", "Cultiway.EmberStar", "element_root/fire",
        Cost, Range, EmberStarCast.BlastRadius, ActiveAbilityTargetMode.Point)
    {
        PayOnEffect = true,
        Ready = actor => CooldownRemaining(actor.GetExtend()) <= 0f,
    };

    public void Init()
    {
        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, RecoverySave>(
            "ember_star", "烬星恢复时间", 1,
            actor => actor.TryGetComponent(out Recovery state)
                ? new RecoverySave { Remaining = (float)Math.Max(0, state.Ready - Now) }
                : null,
            (actor, state) => actor.AddComponent(new Recovery { Ready = Now + state.Remaining }),
            state =>
            {
                if (!(state.Remaining >= 0f && state.Remaining <= 5f))
                    throw new System.IO.InvalidDataException("烬星恢复时间无效");
            }));
    }

    private static double Now => World.world.getCurWorldTime();

    /// <summary>按保存恢复剩余冷却时间。</summary>
    private static float CooldownRemaining(ActorExtend caster) =>
        caster.TryGetComponent(out Recovery state) ? (float)Math.Max(0d, state.Ready - Now) : 0f;

    /// <summary>开始实际牵引时结清本招的费用及恢复时间。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="costScale">本次主位对原费用的倍率，独立施放使用一倍。</param>
    internal static bool Pay(ActorExtend caster, float costScale)
    {
        using var payment = ConstructionResources.TryBegin(caster, "wakan", Cost * costScale);
        if (payment == null) return false;
        payment.Commit();
        caster.AddComponent(new Recovery { Ready = Now + 5d });
        return true;
    }

    private struct Recovery : IComponent
    {
        internal double Ready;
    }

    private sealed class RecoverySave
    {
        public float Remaining;
    }
}
