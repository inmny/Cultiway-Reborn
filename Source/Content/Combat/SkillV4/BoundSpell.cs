using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>由载体授予的即时术。使用四代配方和接续事件，不能从普通领悟池绕过载体取得。</summary>
internal sealed class BoundSpell
{
    /// <summary>依托所属的稳定编号。</summary>
    internal readonly string Id;
    /// <summary>未熟练时的完整原式。</summary>
    internal readonly SpellRecipe Original;
    /// <summary>融会之后的配方。</summary>
    internal readonly SpellRecipe Mastered;
    /// <summary>该原式实际支持的追加词条。</summary>
    internal readonly string[] Options;
    /// <summary>附着在本原式上的有名词条，其他载体不能代为使用。</summary>
    private readonly Dictionary<string, SpellAffix> choices;

    /// <summary>同一套设计格式核对词条，保持原本的即时投送和触点数量。</summary>
    /// <param name="design">以本术为主的词条组合。</param>
    internal SpellRecipe Compile(SpellV4Design design)
    {
        design.Validate();
        if (design.Basis != Id || design.Swarm != null || design.Follow != null || design.Stages != null ||
            design.Arrangement != null || design.Cadence != null || design.IsKnight ||
            design.Affixes.Any(id => !choices.ContainsKey(id)))
            throw new ArgumentException("这份编排不属于当前载体");
        return RecipeComposer.Compose(Original, design.Affixes.Select(id => choices[id]).ToArray());
    }

    /// <summary>从同一结果声明编译各层，空效果和无来源的接续在登记时拒绝。</summary>
    /// <param name="id">能力的稳定编号。</param>
    /// <param name="basis">原式与目标要求。</param>
    /// <param name="words">原有作用。</param>
    /// <param name="extra">熟练后加入的词条。</param>
    internal BoundSpell(string id, SpellRecipe basis, SpellAffix[] words, SpellAffix[] extra)
    {
        Id = id;
        Original = RecipeComposer.Compose(basis, words);
        choices = extra.ToDictionary(a => a.Traits.Single(), StringComparer.Ordinal);
        Options = choices.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Mastered = Compile(new SpellV4Design { Basis = Id, Rules = 3, Affixes = Options });
    }

    /// <summary>主图和独立战场接入同一份法体。前招交割立即完成，余势由本场时钟推进。</summary>
    /// <param name="actor">已经取得使用权的施术者。</param>
    /// <param name="order">本次确认的目标与场地。</param>
    /// <param name="mastered">本次出手是否已经融会。</param>
    /// <param name="contacts">由本场提供的有序触点。</param>
    /// <param name="grown">当次确实催生的数量。</param>
    internal bool Release(Actor actor, in ActiveAbilityTarget order, bool mastered,
        IEnumerable<SpellEvent> contacts, out int grown)
    {
        grown = 0;
        var recipe = mastered ? Mastered : Original;
        WorldSpellCast cast = null;
        bool changed = false;
        int plants = 0;
        try
        {
            foreach (var contact in contacts)
            {
                if (cast == null)
                {
                    cast = WorldSpellCast.ForContact(Id, recipe, actor, order, contact);
                    if (cast == null) return false;
                    cast.OnPrimaryResult = (result, _) =>
                    {
                        if ((result.Kind & SpellV4Catalog.ConfirmedResults) != 0) changed = true;
                        if (result.Kind == SpellEventKind.Grown) plants++;
                    };
                }
                cast.ResolveContact(contact);
            }
            grown = plants;
            return changed;
        }
        finally
        {
            if (cast != null)
            {
                cast.OnPrimaryResult = null;
                cast.FinishExternal();
                if (!changed || cast.Visuals == null) cast.Cancel();
            }
        }
    }
}

internal static partial class SpellV4Catalog
{
    /// <summary>依托型术式不进入普通创法候选。只保存编译好的原型，人物与世界由出手时提供。</summary>
    private static readonly Dictionary<string, BoundSpell> bound = new(StringComparer.Ordinal);

    /// <summary>与公版原术共用编号空间。</summary>
    /// <param name="spell">已通过配方验证的术式。</param>
    internal static void Bind(BoundSpell spell)
    {
        if (bases.ContainsKey(spell.Id)) throw new ArgumentException(spell.Id);
        bound.Add(spell.Id, spell);
    }
}

internal sealed partial class WorldSpellCast
{
    /// <summary>即时交割不依赖当前镜头。远景及未挂接画面的场地只创建本次接触，不占活动法体名额。</summary>
    /// <param name="id">所属能力。</param>
    /// <param name="recipe">本次编排。</param>
    /// <param name="actor">实际持有人。</param>
    /// <param name="order">已确认的场地。</param>
    /// <param name="first">首触的真实位置。</param>
    internal static WorldSpellCast ForContact(string id, SpellRecipe recipe, Actor actor,
        in ActiveAbilityTarget order, in SpellEvent first)
    {
        var site = order.Space;
        if (site?.Root != null)
            return ExternalLocal(site.Scene, site.Root, recipe, new LocalSpellModels(), site.Source, site.Target);
        if (site == null && MapBox.isRenderGameplay())
            return StartExternal(id, recipe, actor, order, default, first.Direction, true, id, null);
        var cast = new WorldSpellCast(id, site == null ? actor : null, order, 0, null, localCaster: site?.Source)
        {
            Local = site?.Scene, detached = true, externalOpen = true, Map = World.world
        };
        cast.externalSource = cast.runner.ExternalSource(recipe,
            new CastAim(first.From ?? cast.Foot, first.Point, first.Direction, first.Target));
        return cast;
    }

    /// <summary>外部动作逐人确认，整批共用同一个前招和接续额度。</summary>
    /// <param name="contact">实际脚点或物件。</param>
    internal void ResolveContact(in SpellEvent contact) => runner.ResolveContact(externalSource, contact);
}
