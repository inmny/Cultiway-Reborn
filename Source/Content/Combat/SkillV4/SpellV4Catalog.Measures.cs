using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>出手词条，共用同一份可选条件、编译和费用。显化只由高阶谱授予。</summary>
    internal const string Crossing="cross_strokes", Answer="answer_beats", Widen="extend_front",
        Bide="hold_ground", Returning="return_front", Rake="sweep_arc", Manifest="manifest_form";

    /// <summary>新原式和原有离体编法共用原术身份。旧配方有明确弹道、施法源或阵列时，仍照旧谱编译。</summary>
    private sealed class Performance(string[] options, Func<Measure,SpellRecipe> make)
    {
        /// <summary>可组合的出手方式。</summary>
        internal readonly string[] Options=options;
        /// <summary>玩家单独使用原术时的正式登记。</summary>
        internal (BasicSpellDefinition Definition,SpellRecipe Recipe) Original;

        /// <summary>只在登记时解释词条；运行期只持有只读的法体。</summary>
        internal SpellRecipe Build(string key,string[] terms,BasicSpellDefinition definition)
        {
            var plan=new Measure(terms);
            var recipe=make(plan);
            recipe.Requirement=bases[key].Recipe.Requirement;
            SchoolGestures.Bind(key,recipe);
            SpellMaterialEffects.Assign(recipe,bases[key].Recipe.Material);
            SetPayment(definition,recipe);
            if (recipe.Shape is BeatShape stroke)
            {
                recipe.Range=stroke.Reach;
                recipe.Extent=stroke.Extent;
                recipe.DirectStrike=stroke.Extent==SpellExtent.Strike;
            }
            return recipe;
        }
    }

    /// <summary>登记的原式仅含配方与静态入口，人物、落子和积蓄均由本次施放持有。</summary>
    private static readonly Dictionary<string,Performance> scores = new(StringComparer.Ordinal);

    /// <summary>使用原术的资格、支付、目标、名字和技能栏。改谱只改出手过程。</summary>
    internal static void Arrange(string key,string[] options,Func<Measure,SpellRecipe> compose)
    {
        string id="v4."+key;
        var original=bases[id].Definition;
        var entry=new Performance(options,compose);
        var recipe=entry.Build(id,[],original);
        entry.Original=(WithRecipe(id,original,RecipeComposer.Compose(recipe),original.Label,allowAutonomous:true),recipe);
        scores.Add(id,entry);
    }

    /// <summary>只取登记时的原有作用和供力，不带上旧的接触及运动。</summary>
    internal static SpellRecipe Foundation(string key) => bases["v4."+key].Recipe;

    /// <summary>旧存档里已经飞出去的部分须沿原形体收完。新出手重新使用现行原式。</summary>
    internal static SpellRecipe SavedShape(string id,string name,SpellRecipe current) =>
        scores.ContainsKey(id) && bases[id].Recipe.Shape.GetType().FullName==name && name!=current.Shape.GetType().FullName
            ? bases[id].Recipe : current;

    /// <summary>仅明确选择旧运动时才借旧法体。不能让拳、声浪或地脉隐式继承飞行词条。</summary>
    private static bool SelectPerformance(SpellV4Design design, bool mixed, out SpellRecipe recipe)
    {
        recipe=null;
        if (!scores.TryGetValue(design.Basis,out var score)) return false;
        var terms=design.Affixes;
        bool marked=terms.Any(t=>score.Options.Contains(t));
        if (mixed || design.Swarm!=null || design.Arrangement!=null || design.Cadence.HasValue ||
            terms.Any(t=>!score.Options.Contains(t) && t is not (GatherForce or DeepGatherForce or Storage or Quick or Wind)))
        {
            if (marked) throw new InvalidDataException("同一段动作不能同时由阵列或离体轨迹接手");
            return false;
        }
        recipe=score.Build(design.Basis,terms,bases[design.Basis].Definition);
        if (terms.Contains(Storage) && recipe.Contact.Barrier<=0)
            throw new InvalidDataException("蓄护要有真实挡面");
        return true;
    }
}
