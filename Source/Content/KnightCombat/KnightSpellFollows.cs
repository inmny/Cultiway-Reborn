using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>骑士招式使用原有四代接续配置。各招式仍由原动作执行器推进。</summary>
internal static class KnightSpellFollows
{
    /// <summary>同一条接续配置在第一次用到时编成配方，战斗中直接读取。</summary>
    private static readonly Dictionary<string, (SpellRecipe Recipe, SpellEventKind Results, string[] Decorations)> recipes = new();

    /// <summary>按战技编号配置可以接续的四代法术。</summary>
    private static Dictionary<string, SpellV4Follow[]> definitions;

    /// <summary>每次真实施放独立记录词条用量，挥空时无需启动四代施放。</summary>
    internal static Action<SpellEvent, Vector2> ForCast(string ability, Actor caster, ActiveAbilityTarget order,
        out string[] decorations, out Action finished)
    {
        var (recipe, results, traits) = Get(ability);
        decorations = traits;
        finished = null;
        if (recipe == null) return null;
        WorldSpellCast follow = null;
        ActorData identity = caster.data;
        bool ended = false;
        finished = () =>
        {
            ended = true;
            follow?.FinishExternal();
        };
        return (result, forward) =>
        {
            if ((results & result.Kind) == 0 || caster.data != identity || order.WorldScope?.IsValid() == false) return;
            if (follow == null)
                follow = WorldSpellCast.StartExternal(ability, recipe, caster, order, result, forward, !ended);
            else if (!follow.Ended)
                follow.SubmitExternal(result);
        };
    }

    /// <summary>启动时一次性检查表内的正式能力和接续资料。</summary>
    internal static void Init()
    {
        recipes.Clear();
        definitions = JsonConvert.DeserializeObject<Dictionary<string, SpellV4Follow[]>>(File.ReadAllText(
            Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "KnightWeaponSpellFollows.json")));
        foreach (string ability in definitions.Keys)
        {
            KnightTechniqueCatalog.Get(ability);
            Get(ability);
        }
    }

    /// <summary>接续本身不占地图形状，后招仍按四代配方创建真实形状。</summary>
    private static (SpellRecipe, SpellEventKind, string[]) Get(string ability)
    {
        if (recipes.TryGetValue(ability, out var cached)) return cached;
        if (!definitions.TryGetValue(ability, out var follows)) return default;
        var affixes = new SpellAffix[follows.Length];
        SpellEventKind results = SpellEventKind.None;
        for (int i = 0; i < follows.Length; i++)
        {
            SpellV4Follow follow = follows[i];
            if (!SpellV4Catalog.TryGet(follow.Spell, out var definition))
                throw new InvalidDataException($"骑士招式 {ability} 接续了未知法术 {follow.Spell}");
            affixes[i] = follow.Build(SpellV4Catalog.RecipeFor(follow.Spell), definition);
            results |= follow.On;
        }
        const SpellEventKind supported = SpellEventKind.Actor | SpellEventKind.Damage | SpellEventKind.Blocked |
            SpellEventKind.Ground | SpellEventKind.Released;
        SpellRecipe recipe = RecipeComposer.Compose(new SpellRecipe(new ResultShape()) { ExternalResults = supported }, affixes);
        var compiled = (recipe, results, RecipeComposer.VisualTraits(recipe));
        recipes.Add(ability, compiled);
        return compiled;
    }

    /// <summary>用于接收原招式结果，本身没有独立的判定和画面。</summary>
    private sealed class ResultShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) => default;
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }
    }
}
