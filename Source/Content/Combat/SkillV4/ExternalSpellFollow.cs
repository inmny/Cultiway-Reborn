using System;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>把另一个执行器确认的结果交给四代，原来的动作和器身仍由原执行器管理。</summary>
internal sealed class ExternalSpellFollow(string ability, Actor caster, ActiveAbilityTarget order,
    SpellRecipe recipe, SpellEventKind trigger, string basis, string next, bool open = true)
{
    private readonly ActorData identity = caster.data;
    private readonly MapBox map = World.world;
    private WorldSpellCast worldCast;
    private bool acceptsMore = open;
    private double retainThrough;

    /// <summary>为一次外部施放编译唯一的后招，仍使用原有触点、目标和额度检查。</summary>
    internal static SpellRecipe Build(SpellEventKind results, SpellV4Follow rule, Func<SkillCastPayment> pay = null,
        string resource = null, SpellDamageFrequency frequency = SpellDamageFrequency.Legacy)
    {
        SpellV4Catalog.TryGet(rule.Spell, out var definition);
        return RecipeComposer.Compose(new SpellRecipe(new ResultShape()) { ExternalResults = results },
            rule.Build(SpellV4Catalog.RecipeFor(rule.Spell), definition, oncePerCast: true, beginPayment: pay, resource: resource,
                payOnSchedule: frequency != SpellDamageFrequency.Legacy, frequency: frequency));
    }

    /// <summary>把一次真实回报交给共用执行器，其中可尝试多个已学成品。</summary>
    internal static SpellRecipe BuildSelection(SpellEventKind result, Action<SpellEffectContext> select) =>
        RecipeComposer.Compose(new SpellRecipe(new ResultShape()) { ExternalResults = result },
            new SpellAffix { AddEffects = [new(result, select)] });

    /// <summary>有多种后续时，外部动作只提供真实结果和扣费种类。</summary>
    internal static SpellRecipe FromResults(SpellEventKind results, string resource) =>
        new(new ResultShape()) { ExternalResults = results, PaymentResource = resource };

    internal static SpellRecipe WithConduction(SpellRecipe source)
    {
        var recipe = source?.Copy() ?? new SpellRecipe(new ResultShape());
        recipe.ExternalResults |= SpellEventKind.Ground;
        return RecipeComposer.Compose(recipe, new SpellAffix { AddEffects = [SpellMaterialEffects.Conduct] });
    }

    /// <summary>只用原世界中的真实结果触发，所有触点共用本次前招的额度。</summary>
    internal void Submit(SpellEvent result, Vector2 forward)
    {
        if ((result.Kind & trigger) == 0 || World.world != map || caster.data != identity || caster.isRekt() ||
            order.WorldScope?.IsValid() == false) return;
        if (worldCast == null)
        {
            worldCast = WorldSpellCast.StartExternal(ability, recipe, caster, order, result, forward,
                acceptsMore, basis, next);
            if (!acceptsMore) worldCast?.FinishExternal(retainThrough);
        }
        else if (!worldCast.Ended)
            worldCast.SubmitExternal(result);
    }

    /// <summary>保留已离手飞行物的施放记录，直到本箭飞完并交回伤害结算。</summary>
    internal void ExpectFlight(float travel) => retainThrough = Math.Max(retainThrough, map.getCurWorldTime() + travel + .12d);

    /// <summary>前招结束后让已经生成的后招自行收尾，仍能交付之前已经发出的箭。</summary>
    internal void Finish()
    {
        acceptsMore = false;
        worldCast?.FinishExternal(retainThrough);
    }

    /// <summary>前招自己处理碰撞与绘制，结果载体本身没有作用区。</summary>
    private sealed class ResultShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) => default;
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }
    }
}
