using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Components;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>以另一门原术为本。原术和后招各自先学，编法仍由创法器检查并按结构保存。</summary>
    internal sealed class Branch
    {
        /// <summary>最低修为。</summary>
        internal readonly int Level;
        /// <summary>正式配方、成品编号和题名。</summary>
        internal readonly SpellV4Design Draft;
        internal readonly string Key, Title;

        /// <summary>没有后招时只改轨迹、节拍或蓄势。有后招时只认指定的实效。</summary>
        internal Branch(string basis, int level, string[] traits, string next = null, K on = K.Damage,
            int repeat = 1, SpellSwarm swarm = null, StageCondition condition = StageCondition.Always)
        {
            Level = level;
            Array.Sort(traits,StringComparer.Ordinal);
            Draft = new SpellV4Design { Rules = 3, Basis = "v4." + basis, Affixes = traits, Swarm = swarm };
            if (next != null)
                Draft.Stages = [new() { Spell = "v4." + next, On = on, Condition = condition, Limit = 1,
                    Repeat = repeat, Interval = repeat > 1 ? 290 : 0 }];
            Key = Draft.Identity();
            Title = "Cultiway.Heaven.Branch." + basis;
        }

        /// <summary>不把只会主卷的一招当成已经学过全部招式。</summary>
        internal bool Eligible(HashSet<string> known, int level) =>
            level >= Level && known.Contains(Draft.Basis) && !known.Contains(Key) &&
            (Draft.Stages == null || known.Contains(Draft.Stages[0].Spell));
    }

    /// <summary>同修者按本招实际供力的体系查境界。</summary>
    private static int Level(ActorExtend actor, ArtRoot root) => root?.Level(actor) ??
        LearnedSpellV4Abilities.StudyLevel(actor);

    /// <summary>每组模型跟随自己登记的供能。魔法从魔网、卷轴或试研而来，不挤占仙道悟法。</summary>
    internal static bool Scholarly(SpellRecipe recipe) => ArtRoot.For(recipe)?.Mana==true;

    internal static IEnumerable<(CompiledSpellV4 Spell,string Source)> Research(string source,int level,
        IReadOnlyCollection<string> known)
    {
        if(!Scholarly(SpellV4Catalog.RecipeFor(source)))yield break;
        string basis=SpellV4Catalog.FamilyOf(source);
        foreach(var line in All.Values)
        {
            if(line.Basis==basis)
            {
                int prior=Math.Max(0,System.Array.IndexOf(line.Keys,source));
                for(int grade=Math.Min(level,line.Keys.Length-1);grade>prior;grade--)
                {
                    var draft=line.DesignAt(grade);
                    if (draft.Stages != null && draft.Stages.Any(stage =>
                        !known.Any(x => SpellV4Catalog.FamilyOf(x) == stage.Spell))) continue;
                    var result=SpellV4Creations.TryCompile(draft.CopyForEdit());
                    if(result!=null)yield return (result,source);
                }
            }
            foreach(var branch in line.Branches)
                if(branch.Draft.Basis==basis&&branch.Level<=level&&branch.Key!=source &&
                   (branch.Draft.Stages is not {Length:>0} steps || known.Any(x=>SpellV4Catalog.FamilyOf(x)==steps[0].Spell)) &&
                   SpellV4Creations.TryCompile(branch.Draft.CopyForEdit()) is {} option)
                    yield return (option,source);
        }
    }

    /// <summary>本次机会可学的内容。固定术直接学，组合在确认后交回正式编译器。</summary>
    private readonly struct Lesson(string id, SpellV4Design design = null)
    {
        internal readonly string Id = id;
        internal string Teach(ActorExtend actor) => design != null ? Pass(actor, design, Id)
            : Id != null && LearnedSpellV4Abilities.TryLearn(actor, Id) ? Id : null;
    }

    /// <summary>从同一门内按已学、实物与作用选一招。每次最多接收一个结果。</summary>
    private static Lesson Choose(Line line, ActorExtend actor, PracticeLine practice, HashSet<string> known,
        int level, Random random)
    {
        int learned = 0, total = 0;
        Lesson pick = default;
        int next = line.Next(known, level);
        // 遍历本门原术，不逐人保存进度。刚入门先取得对敌手段，随后补充护持、行道和调御。
        foreach (var id in line.Basics)
            if (known.Contains(id)) learned++;
        foreach (var id in line.Basics)
        {
            if (known.Contains(id) || !SpellV4Catalog.TryGet(id, out var skill)) continue;
            var root = ArtRoot.For(SpellV4Catalog.RecipeFor(id));
            if (root != null && (!root.Meditates || !root.Knows(actor, practice))) continue;
            bool active = skill.Ready?.Invoke(actor.Base) ?? true;
            bool attack = (skill.Channel & ActiveAbilityChannel.Combat) != 0 &&
                skill.Role is BasicSpells.BasicSpellRole.Attack or BasicSpells.BasicSpellRole.Control;
            int weight = root == null && id != line.Basis && id != line.Finish ? 2 : 8;
            if (!active) weight = 1;
            else if (learned == 0 && attack) weight *= 3;
            if (id == line.Basis && active) weight += 18;
            if (next < 0 && next != int.MinValue && id == line.Basics[line.Basics.Length + next]) weight += 32;
            total += weight;
            if (random.Next(total) < weight) pick = new(id);
        }
        // 先拓宽原术，再深入多条路线。即使没有任何巨相，也可以学全本门。
        if (learned < 2 && total > 0) return pick;
        if (next > 0)
        {
            int weight = learned < 4 ? 12 : 37;
            total += weight;
            if (random.Next(total) < weight) pick = new(line.Keys[next], line.DesignAt(next));
        }
        if (level >= 2 && known.Contains(line.Basis))
            for (int i = 0; i < line.Variations.Length; i++)
            {
                var variation = line.Variations[i];
                var key = line.VariationKeys[i];
                if (known.Contains(key) || Array.IndexOf(line.Keys,key)>=0) continue;
                total += 9;
                if (random.Next(total)<9) pick = new(key,variation);
            }
        foreach (var branch in line.Branches)
        {
            if (!branch.Eligible(known, level)) continue;
            total += 18;
            if (random.Next(total) < 18) pick = new(branch.Key, branch.Draft);
        }
        return pick;
    }

    /// <summary>从本人来历、既有所学和灵根选择门路。空卷不占机会，已学过旁支也能反推本卷。</summary>
    internal static string Study(ActorExtend actor, HashSet<string> known, Random random)
    {
        var practice = ImmortalPractice.Select(actor);
        actor.TryGetComponent(out ElementRoot element);
        if (actor.HasCultisys<Xian>() && known.Count >= 4 && random.Next(12) == 0)
        {
            var options = Common[random.Next(Common.Length)];
            int start = random.Next(options.Length);
            for (int i = 0; i < options.Length; i++)
            {
                string id = "v4." + options[(start+i)%options.Length];
                if (!known.Contains(id) && LearnedSpellV4Abilities.TryLearn(actor,id)) return id;
            }
        }
        // 只在合参机会到来时查两端所学。术式身份不随人物、世界和读档顺序变化。
        if (known.Count >= 1 && LearnedSpellV4Abilities.StudyLevel(actor) >= 1 && random.Next(6) == 0)
        {
            // 仙修单独选课时过滤了战技和魔网。只在这次合参机会核对全部本人能够供力的门路。
            var studied=LearnedSpellV4Abilities.ReadRecipes(actor);
            int n = 0;
            Lesson joint = default;
            foreach (var pair in joins)
                if (!studied.Contains(pair.Key) && studied.Contains(pair.Value.Basis) &&
                    studied.Contains(pair.Value.Stages[0].Spell) &&
                    Admitted(pair.Key,Level(actor,ArtRoot.For(SpellV4Catalog.RecipeFor(pair.Value.Basis)))) &&
                    random.Next(++n) == 0)
                    joint = new(pair.Key, pair.Value);
            if (joint.Id != null) return joint.Teach(actor);
        }
        // 每卷至多一次抽签。主修有缺时优先补课，其次是有根基的辅篇，最后才是陌生的通用法术。
        int best = 0, total = 0;
        Lesson selected = default;
        bool wander = known.Count >= 4 && random.Next(7) == 0;
        foreach (var line in All.Values)
        {
            var root = ArtRoot.For(SpellV4Catalog.RecipeFor(line.Basis));
            if (root != null && (!root.Meditates || !root.Knows(actor, practice))) continue;
            int level = Level(actor, root);
            if (level < 0) continue;
            // 先核对这门来历，再看本人的真实经历。持斧、已有丹纹、做过押运都能引人入道。
            // 已学任意一门原术就能继续参悟，起手术不再是唯一入口。
            bool evidence = !wander && line.Interest?.Invoke(actor) == true;
            bool main = root?.Matches(practice) == true;
            int affinity = evidence || main ? 4 : root?.HasDiscipline == true ? 3 : 1;
            if (wander) affinity = 1;
            // 有来历而刚入门可向上提一级，散学的旧招至多升到熟悉。
            if (Math.Max(2, affinity + 1) < best) continue;
            int owned = 0;
            foreach (var key in line.Basics)
                if (known.Contains(key)) owned++;
            if (owned == line.Basics.Length && line.Next(known, level) == int.MinValue &&
                !line.Branches.Exists(b => b.Eligible(known, level)) &&
                (level < 2 || !line.VariationKeys.Any(v => !known.Contains(v) && Array.IndexOf(line.Keys,v)<0))) continue;
            if (!wander && affinity == 1 && owned > 0) affinity = 2;
            // 同时有几种来历时，先各习入门招。避免先学的那本书靠熟练度一直挤掉另一门。
            if (!wander && affinity >= 3 && owned < 3) affinity++;
            if (affinity < best) continue;
            int score = 5 + Math.Min(owned,4)*7;
            var relation = LearnedSpellV4Abilities.ElementOf(line.Basis);
            float amount = 0;
            for (int j=0;j<ElementIndex.Count;j++) amount += element[j]*relation[j];
            score += Math.Clamp((int)(amount*4),0,20);
            if (affinity == best && random.Next(total + score) >= score) { total += score; continue; }
            var trial = Choose(line,actor,practice,known,level,random);
            if (trial.Id == null) continue;
            total = (affinity == best ? total : 0) + score;
            best = affinity;
            selected = trial;
        }
        if (selected.Id != null) return selected.Teach(actor);
        return null;
    }
}
