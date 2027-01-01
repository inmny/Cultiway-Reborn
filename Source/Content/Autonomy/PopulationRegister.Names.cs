using System;
using System.Collections.Generic;
using System.Reflection;
using Cultiway.Content.Names;
using Cultiway.Core.ActorFiltering;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    private const string NamesKey = "Cultiway.ResidentNames.V1";
    private static Dictionary<string, Vocabulary> words;
    private static readonly FieldInfo generator = typeof(Randy).GetField("rnd", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly FieldInfo sequence = typeof(Randy).GetField("rand", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    private sealed class Vocabulary
    {
        public string[] Surnames, Male, Female;
        private readonly ConditionalWeakTable<PersonCondition, bool[]> maleMatches = new(), femaleMatches = new();
        internal bool[] Matches(string[] pool, PersonCondition filter) => (pool == Male ? maleMatches : femaleMatches)
            .GetValue(filter, condition => pool.Select(word => condition.Match(_ => word) == true).ToArray());

        internal string Name(uint seed, ActorSex sex)
        {
            var names = sex == ActorSex.Female ? Female : Male;
            string given = names[(seed >> 8) % names.Length];
            return Surnames == null ? given : Surnames[seed % Surnames.Length] + given;
        }
    }

    // 原版名字生成会重置世界的三个随机源，连读姓名也会干预战斗。封在主线程边界内。
    private static T WithPrivateRandom<T>(Func<T> draw)
    {
        var unity = UnityEngine.Random.state;
        var system = generator.GetValue(null);
        var math = sequence.GetValue(null);
        try { return draw(); }
        finally
        {
            generator.SetValue(null, system);
            sequence.SetValue(null, math);
            UnityEngine.Random.state = unity;
        }
    }

    private static Dictionary<string, Vocabulary> Words()
    {
        if (words != null) return words;
        string saved = null;
        World.world.map_stats.custom_data?.get(NamesKey, out saved, "");
        return words = string.IsNullOrEmpty(saved) ? new() : JsonConvert.DeserializeObject<Dictionary<string, Vocabulary>>(saved);
    }

    /// <summary>按文化与命名模板冻结词库。一次生成后，查人、街区和入场都不再依赖同族演员。</summary>
    private static string VocabularyFor(Actor actor, string style)
    {
        bool phonetic = actor.asset.id == "human" && VanillaHumanNames.Male != null;
        string key = phonetic ? "human:phonetic" :
            style != null ? "style:" + style : actor.asset.id + ":" + actor.data.culture;
        var library = Words();
        if (library.ContainsKey(key)) return key;
        Vocabulary bank;
        if (phonetic)
        {
            bank = new Vocabulary { Male = VanillaHumanNames.Male, Female = VanillaHumanNames.Female };
        }
        else if (style != null && EasternHumanNameLibrary.TryGet(style, out var data) && data.unit?.surnames?.Count > 0 &&
            data.unit.given_female?.Count > 0 && data.unit.given_male?.Count > 0)
        {
            bank = new Vocabulary { Surnames = data.unit.surnames.ToArray(), Male = data.unit.given_male.ToArray(), Female = data.unit.given_female.ToArray() };
        }
        else
        {
            string[] Names(ActorSex sex)
            {
                var names = new string[512];
                for (int i = 0; i < names.Length; i++)
                {
                    long seed = Math.Max(1u, Mix(i, actor.data.culture, (int)sex));
                    Randy.resetSeed(seed);
                    names[i] = actor.generateName(MetaType.Unit, seed, sex);
                }
                return names;
            }
            bank = WithPrivateRandom(() => new Vocabulary { Male = Names(ActorSex.Male), Female = Names(ActorSex.Female) });
        }
        library.Add(key, bank);
        World.world.map_stats.custom_data ??= new SaveCustomData();
        World.world.map_stats.custom_data.set(NamesKey, JsonConvert.SerializeObject(library));
        return key;
    }

    private static string NameFor(Cohort row, long id, Actor model)
    {
        if (row.Identity != null) return row.Original().name;
        var form = row.AppearanceFor(id);
        uint seed = row.PersonalSeed(id);
        var sex = form?.Sex ?? (seed % 2 == 0 ? ActorSex.Female : ActorSex.Male);
        if (form?.Vocabulary != null && Words().TryGetValue(form.Vocabulary, out var bank)) return bank.Name(seed, sex);
        string name = Patch.PatchNameGenerator.ResidentName(form?.Style, sex, seed);
        if (name != null) return name;
        return WithPrivateRandom(() =>
        {
            Randy.resetSeed((long)seed);
            return model?.generateName(MetaType.Unit, seed, sex) ?? NameGenerator.getName(
                AssetManager.actor_library.get(row.Species).getNameTemplate(MetaType.Unit), sex, pSeed: seed + World.world.map_stats.life_dna + (int)MetaType.Unit);
        });
    }
}
