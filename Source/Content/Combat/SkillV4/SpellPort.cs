using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>只从本次落点、方向、阵营和出手功力取值的形态。</summary>
internal interface IIndependentShape { }

/// <summary>施放所需条件。由原术及其后招决定，不列举物品或招式编号。</summary>
[Flags]
internal enum SpellNeed { None = 0, Body = 1, Personal = 2, LaterPayment = 4, Station = 8, SinglePayment = 16, Offering = 32 }

/// <summary>把原术交给另一个出口前，同时检查用身、付款、瞄点和实际结果。</summary>
internal sealed class SpellPort
{
    // 固定定义、世界成品按原对象共用查询结果，世界卸载后不持有旧成品。
    private static readonly ConditionalWeakTable<BasicSpellDefinition, SpellPort> ports = new();
    private static readonly SpellPort empty = new(null);

    /// <summary>完整配方登记后才提供给载体。后台和主线程不修改共享配方。</summary>
    internal static SpellPort For(BasicSpellDefinition spell) =>
        spell == null ? empty : ports.GetValue(spell, static value => new SpellPort(value));
    internal readonly BasicSpellDefinition Spell;
    internal readonly SpellRecipe Recipe;
    internal readonly SpellNeed Needs;
    internal readonly SpellEventKind Results;

    private SpellPort(BasicSpellDefinition spell)
    {
        Spell = spell;
        Recipe = spell == null ? null : SpellV4Catalog.RecipeFor(spell.Id);
        if (Recipe == null) return;
        Needs = Requirements(Recipe);
        Results = RecipeComposer.AvailableEvents(Recipe);
        Independent = Fits(SpellNeed.None) && Spell.Ready == null && Spell.AimRule == null &&
            Spell.PrepareTarget == null && !Spell.PrepareWithAim && Free(Recipe);
    }

    /// <summary>混编和接续不能把依赖真实身体的动作藏在可投送的主术中。</summary>
    private static SpellNeed Requirements(SpellRecipe recipe)
    {
        SpellNeed needs = recipe.NeedsMotion || recipe.Shape is IWorldSpellBody or BeatShape { Attached:true } ? SpellNeed.Body : SpellNeed.None;
        if (recipe.Requirement != null || recipe.Joint) needs |= SpellNeed.Offering;
        if (recipe.SelfTarget) needs |= SpellNeed.Personal;
        if (recipe.Source != null) needs |= SpellNeed.Station;
        if (recipe.HasEffectPayment)
            needs |= recipe.SingleActivation && recipe.EffectCost > 0 ? SpellNeed.SinglePayment : SpellNeed.LaterPayment;
        if (recipe.Companions != null)
            foreach (var member in recipe.Companions) needs |= Requirements(member);
        foreach (var effect in recipe.Effects)
            if (effect.Continuation != null)
                needs |= Requirements(effect.Continuation) & ~SpellNeed.Personal;
        return needs;
    }

    /// <summary>必须整张配方都能脱离人物。需要操纵身体、另行供款或向本人查询目标的部分不能省略。</summary>
    internal readonly bool Independent;

    private static bool Free(SpellRecipe recipe) => !recipe.SelfTarget && recipe.Shape is IIndependentShape and not IWorldSpellResolvedAim &&
        !recipe.GuardsOpening && recipe.MemberRange <= 0 && recipe.Swarm?.FromBody != true &&
        (recipe.Companions == null || recipe.Companions.All(Free)) &&
        recipe.Effects.All(rule => rule.Continuation == null || Free(rule.Continuation));

    /// <summary>地块、灵植和真实炉次仅存在于主图。不能通过接续或混编从演武场写回主图。</summary>
    internal static bool InScene(SpellRecipe recipe) => recipe.Shape is not IWorldOnlySpell && ArtRoot.For(recipe)?.NeedsLand != true &&
        (recipe.Companions == null || recipe.Companions.All(InScene)) &&
        recipe.Effects.All(rule => rule.Continuation == null || InScene(rule.Continuation));

    /// <summary>纸面可替使用者付一笔按实效收取的费用。重复按效果付费不能预刻。</summary>
    internal bool Prepay => Recipe != null && (Needs & SpellNeed.Offering) == 0 && (!Recipe.HasEffectPayment ||
        Spell.PayOnEffect && (Needs & (SpellNeed.SinglePayment | SpellNeed.Body | SpellNeed.Personal | SpellNeed.LaterPayment)) ==
        SpellNeed.SinglePayment);

    /// <summary>固定出口、法宝和移动机架按需请求。需要自主选点时还须提供相应的目标类型。</summary>
    internal bool Fits(SpellNeed available, SpellEventKind results = SpellEventKind.None)
    {
        if (Recipe == null || Spell.Cost <= 0 || Spell.Range <= 0 || (Needs & ~available) != 0 ||
            results != SpellEventKind.None && (Results & results) == 0) return false;
        if (Spell.PayOnEffect) return Prepay && (available & SpellNeed.SinglePayment) != 0;
        return Recipe.Source != null || SpellV4Catalog.DeliveryFor(Spell, Recipe) != SpellDelivery.None;
    }

    /// <summary>器身固定朝向、付款一次。真实镜面也可由器身展开，保留其相对原点。</summary>
    internal bool ArtifactOutlet => Recipe != null && Needs == SpellNeed.None && !Spell.PayOnEffect &&
        Spell.Cost > 0 && Spell.Range > 0 && Spell.TargetMode != ActiveAbilityTargetMode.Self &&
        Spell.Ready == null && Spell.PrepareTarget == null && !Spell.PrepareWithAim &&
        (Fits(SpellNeed.None) || Recipe.Shape is IWorldSpellReturningProjectile || Recipe.Reflects || Recipe.ConstructedBarrier > 0 || Recipe.Contact.Barrier > 0);

    /// <summary>可交给实物的封存术。援助必须能真正改变目标或地面。</summary>
    internal bool Mounted => Fits(SpellNeed.SinglePayment | SpellNeed.Station, Spell?.Role == BasicSpellRole.Support
        ? SpellEventKind.Healed | SpellEventKind.StatusCleared | SpellEventKind.Grown | SpellEventKind.Repaired |
          SpellEventKind.Extinguished | SpellEventKind.TileChanged | SpellEventKind.ResourceRestored | SpellEventKind.ResourceDrained : SpellEventKind.None);

    /// <summary>本次实物只有一个起点，复制起点设置不会改动共享配方。</summary>
    internal static SpellRecipe AtOutlet(SpellRecipe recipe) =>
        RecipeComposer.Compose(recipe, new SpellAffix { Origin = SpellOrigins.AtSource });
}

/// <summary>从真实运转中取得下一次领悟的候选。人物只记录少量不同原理，不随命中次数增加存档。</summary>
internal static class SpellInsights
{
    private const string Key = "Cultiway.SpellInsights";
    private const int Limit = 6;
    private const string Chain = "Cultiway.SpellLink";

    /// <summary>只记最后一次确实出手的接续。人物不持有阵器、目标和当次施法的引用。</summary>
    internal static void Link(Actor actor, string source, SpellEventKind result, string next)
    {
        if (actor?.data == null || string.IsNullOrEmpty(source) || !SpellV4Catalog.IsBasis(source) ||
            source == next || (result & SpellV4Catalog.ConfirmedResults) == 0) return;
        string value = source + "|" + (int)result + "|" + next;
        actor.data.get(Chain, out string old);
        if (value != old) actor.data.set(Chain, value);
    }

    /// <summary>只向创法队列交付编号。已掌握、可交接和总量检查仍由创法入口执行。</summary>
    internal static string Capture(Actor actor)
    {
        actor.data.get(Chain, out string value);
        return value;
    }

    internal static SpellV4Design Rebuild(string value, HashSet<string> known)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 280) return null;
        var parts = value.Split('|');
        if (parts.Length != 3 || !known.Contains(parts[0]) || !known.Contains(parts[2]) ||
            !int.TryParse(parts[1], out int result)) return null;
        return new SpellV4Design
        {
            Rules = 3,
            Basis = parts[0],
            On = (SpellEventKind)result,
            Follow = parts[2],
            AutoFollow = true
        };
    }

    /// <summary>同一原理只记一次，领悟后按正式技能资料判断是否已经掌握。</summary>
    internal static void Observe(Actor actor, string id)
    {
        if (actor?.data == null || string.IsNullOrEmpty(id) || !SpellV4Catalog.IsBasis(id)) return;
        actor.data.get(Key, out string list, "");
        list ??= "";
        string mark = "|" + id + "|";
        if (list.Contains(mark)) return;
        if (list.Length == 0) list = "|";
        var entries = list.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
        if (entries.Length >= Limit) list = list.Substring(entries[0].Length + 1);
        actor.data.set(Key, list + id + "|");
    }

    /// <summary>已知对应原术时按配方引用找到基础术。只记录实收，不用相似状态猜测术名。</summary>
    internal static void Witness(Actor actor, SpellRecipe recipe, float amount)
    {
        if (!(amount > 0) || actor?.data == null || recipe == null) return;
        if (!originals.TryGetValue(recipe, out var id))
        {
            foreach (var entry in SpellV4Catalog.Recipes)
                if (entry.Recipe == recipe) { originals[recipe] = id = entry.Definition.Id; break; }
        }
        if (id != null) Observe(actor, id);
    }

    private static readonly Dictionary<SpellRecipe, string> originals = new();

    /// <summary>外部工艺只需交出实际完成的作用。选择同类最低费用的可学原理，平局按稳定编号处理。</summary>
    internal static void FromResult(Actor actor, SpellEventKind result, BasicSpellRole role)
    {
        if (actor?.data == null || result == SpellEventKind.None) return;
        var key = (result, role);
        if (!principles.TryGetValue(key, out string id))
        {
            float price = float.MaxValue;
            foreach (var (spell, recipe) in SpellV4Catalog.Recipes)
            {
                if (recipe.Requirement != null || spell.Role != role || spell.Cost > price || (RecipeComposer.AvailableEvents(recipe) & result) == 0 ||
                    spell.Cost == price && string.CompareOrdinal(spell.Id, id) >= 0) continue;
                id = spell.Id;
                price = spell.Cost;
            }
            principles[key] = id;
        }
        if (id != null) Observe(actor, id);
    }

    // 这里只保存固定目录的编号，不跨世界保存人物或临时术式。
    private static readonly Dictionary<(SpellEventKind, BasicSpellRole), string> principles = new();

    /// <summary>借用原本的一次领悟机会，不在受击和技能枚举的过程中直接改所学。</summary>
    internal static string Recall(Actor actor, HashSet<string> known, Func<string,bool> accepts = null)
    {
        actor.data.get(Key, out string list, "");
        if (string.IsNullOrEmpty(list)) return null;
        foreach (string id in list.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            if (!known.Contains(id) && LearnedSpellV4Abilities.IsRecipe(id) && (accepts==null || accepts(id))) return id;
        return null;
    }
}
