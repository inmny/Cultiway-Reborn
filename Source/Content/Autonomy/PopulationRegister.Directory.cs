using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cultiway.Content.Persistence;
using Cultiway.Content.Components;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Core.ActorFiltering;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Persistence;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Autonomy;

/// <summary>建立快照和接管人物在主线程执行，快照本身可以发往工作线程。</summary>
public static partial class People
{
    public static PersonSnapshot Snapshot(params string[] fields) => PopulationRegister.Publish(null, fields);
    public static PersonSnapshot Town(City city, params string[] fields) => PopulationRegister.Publish(city ?? throw new ArgumentNullException(nameof(city)), fields);
    public static IEnumerable<string> Fields => PersonRecords.Fields.Keys.Concat(new[]
    {
        "id", "age", "space", "city", "name", "study", "merit", "duty", "sect", "items", "skills", "pupils", "master", "talent"
    }).Concat(PopulationRegister.AdditionalFields());
    /// <summary>按编号写入普通组件的整数、财富或自定义整数，数组中的每个位置对应一位在册居民。</summary>
    public static bool SetNumbers(City city, long first, string field, int[] values) =>
        PopulationRegister.ChangeNumbers(city, first, field, values);
    public static ActorData Read(long id) => PopulationRegister.ReadPerson(id);
    public static Actor Activate(long id) => PopulationRegister.Activate(id);
    public static bool Set<T>(City city, long first, int count, T data) where T : struct, IComponent =>
        PopulationRegister.ChangePerson(city, first, count, PersonRecords.Key(typeof(T)), data);
    public static bool Remove<T>(City city, long first, int count) where T : struct, IComponent =>
        PopulationRegister.ChangePerson(city, first, count, PersonRecords.Key(typeof(T)), null);
}

internal static partial class PopulationRegister
{
    private static CancellationTokenSource lifetime = new();
    private readonly struct Register(Census book, City town, long space, int year)
    {
        internal readonly Census Book = book;
        internal readonly City Town = town;
        internal readonly long Space = space;
        internal readonly int Year = year;
    }

    /// <summary>尚在上课的学员也保有对应版本，回收时按户扫描。</summary>
    internal static void RetainLessons(HashSet<string> unused)
    {
        foreach (var entry in Books())
            foreach (var row in entry.Book.Residents)
            {
                if (unused.Count == 0) return;
                if (row.LessonBook != null) unused.Remove(row.LessonBook);
            }
    }

    private static IEnumerable<Register> Books(City only = null)
    {
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        if (only != null)
        {
            if (only.isAlive() && World.world.cities.get(only.id) == only) yield return new Register(Local(only), only, 0, year);
            yield break;
        }
        foreach (var town in World.world.cities.list)
            if (town.isAlive()) yield return new Register(Local(town), town, 0, year);
        foreach (var book in Refugees()) yield return new Register(book, null, 0, year);
        if (ModClass.I.SubWorldManager is not { } manager) yield break;
        foreach (var runtime in manager.Worlds)
        {
            if (runtime.Settlement == null) continue;
            var book = DomainBook(runtime.Settlement);
            yield return new Register(book, null, runtime.InstanceId, (int)(book.Month / 12) + 1);
        }
    }

    // 迁居、死亡和新生立即使全图索引失效。一次重建复用所有名册的真实区间。
    private static readonly List<(Members Range, Register Source, Cohort Row)> directory = new();
    private static bool indexed;
    private static void ResetDirectory()
    {
        directory.Clear();
        indexed = false;
    }

    private static (Register Source, Cohort Row) FindPerson(long id)
    {
        if (!indexed)
        {
            directory.Clear();
            foreach (var entry in Books())
                foreach (var row in entry.Book.Residents)
                    foreach (var run in row.Units) directory.Add((run, entry, row));
            directory.Sort((a,b) => a.Range.First.CompareTo(b.Range.First));
            for (int i = 1; i < directory.Count; i++)
                if (directory[i-1].Range.End > directory[i].Range.First) throw new InvalidOperationException("人物编号跨界重复");
            indexed = true;
        }
        int lo = 0, hi = directory.Count-1;
        while (lo <= hi)
        {
            int mid = lo + (hi-lo)/2;
            var entry = directory[mid];
            if (id < entry.Range.First) hi = mid-1;
            else if (id >= entry.Range.End) lo = mid+1;
            else return (entry.Source, entry.Row);
        }
        return default;
    }

    internal static (string Name, UnityEngine.Sprite Portrait) Card(long id)
    {
        if (World.world.units.get(id) is { } live && live.isAlive())
            return (live.data.name, Cultiway.UI.ActorPortraitStage.Frame(live));
        var (entry, row) = FindPerson(id);
        if (row == null) return default;
        var model = ModelFor(entry.Town, row);
        var look = Look(model, row.PersonalSeed(id), entry.Year-row.Year < row.Adult, row.AppearanceFor(id), id);
        return (NameFor(row,id,model), look?.Idle[0]);
    }

    internal static ActorData ReadPerson(long id)
    {
        var actor = World.world.units.get(id);
        if (actor?.isAlive() == true)
        {
            var copy = JsonConvert.DeserializeObject<ActorData>(JsonConvert.SerializeObject(actor.data, Compact), JsonHelper.read_settings);
            if (actor.TryGetExtend(out var owner))
                copy.set(WorldSaveCoordinator.ActorDataKey, ModClass.I.WorldSaves.Actors.Capture(owner, ModClass.I.GetDeclaration().Version));
            return copy;
        }
        var (entry, row) = FindPerson(id);
        if (row == null) return null;
        int year = entry.Space == 0 ? WorldCalendar.Year(World.world.getCurWorldTime()) : (int)(entry.Book.Month / 12) + 1;
        return Describe(row, id, ModelFor(entry.Town, row), year, entry.Town, entry.Town?.getTile());
    }

    internal static Actor Activate(long id)
    {
        var actor = World.world.units.get(id);
        if (actor?.isAlive() == true) return actor;
        var (entry, row) = FindPerson(id);
        return entry.Town == null || row == null ? null : OpenMember(entry.Town, id);
    }

    internal static PersonSnapshot Publish(City city, string[] fields, long first = 0, int count = 0)
    {
        var keys = fields.Distinct(StringComparer.Ordinal).ToArray();
        var entries = new List<PersonSnapshot.Partition>();
        var pageFields = Pages.Keys.Where(field => keys.Any(key => key == field ||
            field.StartsWith("person.", StringComparison.Ordinal) && (key.StartsWith(field + ".", StringComparison.Ordinal) ||
            field.StartsWith(key + ".", StringComparison.Ordinal)))).OrderBy(key => key.Length).ToArray();
        // 已复核的连续在册区间只访问覆盖该区间的行和差异页，跳过其他城市与活动人物。
        if (count > 0)
        {
            var book = Local(city);
            int year = WorldCalendar.Year(World.world.getCurWorldTime());
            long end = first + count;
            for (long at = first; at < end;)
            {
                var row = book.Find(at);
                var run = row.Units.First(r => r.First <= at && at < r.End);
                var slice = new Members(at, (int)(Math.Min(run.End, end) - at));
                AddResident(row, city, year, 0, slice);
                at = slice.End;
            }
            return new PersonSnapshot(keys, entries, lifetime.Token);
        }
        void AddResident(Cohort row, City town, int year, long space, Members? slice)
        {
            var source = new Record(row.Original(), null, row, town, year - row.Year, space);
            var values = keys.Select(source.Field).ToArray();
            var individual = values.Contains(null) ? Individual(row, keys, values) : null;
            if (slice.HasValue)
                PublishPages(entries, slice.Value, keys, values, individual, pageFields);
            else foreach (var run in row.Units)
                PublishPages(entries, run, keys, values, individual, pageFields);
        }
        var seen = new HashSet<long>();
        var away = new Dictionary<long,long>();
        if (ModClass.I.SubWorldManager is { } manager)
            foreach (var runtime in manager.Worlds)
                foreach (var visitor in manager.GetVisitors(runtime)) away[visitor.Actor.id] = runtime.InstanceId;
        void Add(Actor actor)
        {
            if (actor?.data == null || !actor.isAlive() || city != null && actor.city != city || !seen.Add(actor.id)) return;
            actor.TryGetExtend(out var owner);
            away.TryGetValue(actor.id, out long space);
            var source = new Record(actor.data, owner, null, actor.city, actor.getAge(), space);
            PublishPages(entries, new Members(actor.id, 1), keys, keys.Select(source.Field).ToArray(), null, pageFields);
        }
        foreach (var entry in Books(city))
        {
            foreach (var person in entry.Book.Pending) Add(person);
            foreach (var row in entry.Book.Residents)
            {
                if (row.People == 0) continue;
                AddResident(row, entry.Town, entry.Year, entry.Space, null);
            }
        }
        if (city == null)
        {
            foreach (var actor in World.world.units.getSimpleList()) Add(actor);
        }
        else foreach (var actor in city.units) Add(actor);
        return new PersonSnapshot(keys, entries, lifetime.Token);
    }

    /// <summary>把模板内有差异的值延迟到工作线程，闭包只留出生时的纯数据。</summary>
    private sealed class PersonalColumns
    {
        internal Func<long,int,object> Read;
        internal Func<long,bool> Sparse;
        internal Func<PersonCondition,Func<long,bool>> Names;
    }

    private static PersonalColumns Individual(Cohort row, string[] fields, object[] values)
    {
        long species = row.Subspecies;
        int edition = row.Edition;
        var ancestry = row.Ancestry;
        uint fixedSeed = row.People == 1 && row.Person != 0 ? row.Seed : 0;
        bool all = row.Wakan > 0;
        var forms = row.Forms ?? Array.Empty<Form>();
        var banks = forms.Select(f => f.Vocabulary != null && Words().TryGetValue(f.Vocabulary, out var bank) ? bank : null).ToArray();
        uint Seed(long id) => fixedSeed == 0 ? Cohort.SeedFor(id, species, edition) : fixedSeed;
        bool talentOnly = fields.Select((key,i) => values[i] != null || key is "talent" or "character.ElementRoot").All(x => x);
        // 对原版词表先比较名字，逐人只取对应位。复杂组合名仍逐一核对。
        Func<long,bool> Index(PersonCondition filter)
        {
            if (forms.Length == 0 || banks.Any(b => b == null || b.Surnames != null)) return null;
            var accepted = new bool[forms.Length][];
            for (int i = 0; i < forms.Length; i++)
            {
                var pool = forms[i].Sex == ActorSex.Female ? banks[i].Female : banks[i].Male;
                accepted[i] = banks[i].Matches(pool, filter);
            }
            return id =>
            {
                uint seed = Seed(id);
                var table = accepted[seed % accepted.Length];
                return table[(seed >> 8) % table.Length];
            };
        }
        return new PersonalColumns
        {
            Names = fields.Contains("name") ? Index : null,
            Sparse = !all && talentOnly ? id => Seed(id) % 2048 == 0 : null,
            Read = (id, column) =>
            {
                uint seed = Seed(id);
                var index = forms.Length == 0 ? -1 : (int)(seed % forms.Length);
                Form form = index < 0 ? null : forms[index];
                switch (fields[column])
                {
                    case "name": case "actor.name": return index < 0 || banks[index] == null ? PersonMissing.Unknown : banks[index].Name(seed, form.Sex);
                    case "actor.parent_id_1": return FindParents(ancestry, id).Father;
                    case "actor.parent_id_2": return FindParents(ancestry, id).Mother;
                    case "actor.sex": return form?.Sex.ToString() ?? (seed % 2 == 0 ? "Female" : "Male");
                    case "actor.head": return form?.Head ?? -1;
                    case "actor.phenotype_index": return form?.Skin ?? 0;
                    case "actor.phenotype_shade": return form?.Shade ?? 0;
                    default:
                        if (!all && seed % 2048 != 0) return PersonMissing.Absent;
                        return fields[column] == "talent" ? Strength(Affinity(seed)) : Affinity(seed).Cast<object>().ToArray();
                }
            }
        };
    }

    private static float Strength(float[] values) => (float)Math.Exp(ElementRootLibrary.CalculateLogStrength(values));

    /// <summary>仅在发布所需列时接触活动角色、原版自定义容器和存档转换器。</summary>
    private sealed class Record(ActorData data, ActorExtend owner, Cohort row, City city, int age, long space)
    {
        private JObject saved;
        private Entity Entity => owner?.E ?? (data == null ? default : WorldObjectSaveService.Holder(data.id));
        internal object Field(string key)
        {
            if (key.StartsWith("history.", StringComparison.Ordinal) || key.StartsWith("relation.", StringComparison.Ordinal)) return PersonMissing.Absent;
            switch (key)
            {
                case "id": case "actor.id": return 0L;
                case "age": return age;
                case "space": return space;
                case "city": case "actor.cityID": return city?.id ?? -1;
                case "name": case "actor.name":
                    if (data != null) return (object)data.name ?? PersonMissing.Unknown;
                    if (row.Forms?.Any(form => form.Vocabulary != null) == true) return null;
                    return row.People == 1 ? NameFor(row, row.IdAt(0), ModelFor(city,row)) : PersonMissing.Unknown;
                case "study": return row?.Study ?? 0;
                case "duty":
                    if (row != null) return row.Study > 0 || row.Contents()?["cultivation"]?["data"] is JObject c &&
                        (c["Xian"] != null || c["Magic"] != null || c["Knight"] != null) ? 4 : 2;
                    var person = owner?.Base ?? World.world.units.get(data.id);
                    return VillageDutyService.IsResident(person) ? (int)VillageDutyService.Classify(person) + 1 : 0;
                case "merit":
                    if (data == null) return 0L;
                    data.get(VillageDuties.MilitaryMeritService.SaveKey, out long merit, -1L);
                    return merit < 0 ? (long)Math.Max(0, data.kills) : merit;
                case "sect": return owner?.sect?.id ?? row?.SectId ?? -1;
                case "actor.lover":
                    long partner = owner?.Base.lover?.id ?? (owner != null ? SpouseOf(owner.Base.id) : row?.Spouse ?? 0L);
                    return partner > 0 ? partner : -1L;
                case "items": return Entity.IsNull ? 0 : Entity.GetRelations<InventoryRelation>().Length;
                case "skills":
                    return Entity.IsNull ? 0 : Entity.GetRelations<SkillMasterRelation>().Length;
                case "pupils": return Entity.IsNull ? 0 : Entity.GetIncomingLinks<MasterApprenticeRelation>().Count;
                case "master":
                    if (Entity.IsNull || Entity.GetRelations<MasterApprenticeRelation>().Length == 0) return PersonMissing.Absent;
                    return WorldObjectSaveService.PersonId(Entity.GetRelations<MasterApprenticeRelation>()[0].Master);
                case "talent":
                    if (owner != null) return owner.E.TryGetComponent(out ElementRoot root) ? root.GetStrength() : PersonMissing.Absent;
                    if (row?.Contents()?["character"]?["data"]?["ElementRoot"] is JArray array)
                        return array.Count == 8 ? Strength(array.ToObject<float[]>()) : PersonMissing.Invalid;
                    return data != null || row.Edition == 1 && row.Wakan == 0 && row.Person == 0 ? PersonMissing.Absent : null;
            }

            if (key.StartsWith("actor.", StringComparison.Ordinal))
            {
                if (!PersonRecords.Fields.ContainsKey(key)) return PersonMissing.Unknown;
                if (key == "actor.nutrition" && row?.Nutrition != null) return row.Level;
            if (data != null) return Scalar(PersonRecords.Native(data, key.Substring(6)));
                return key switch
                {
                    "actor.asset_id" => row.Species, "actor.subspecies" => row.Subspecies,
                    "actor.family" => row.Home > 0 ? row.Home : -1L, "actor.clan" => row.Clan > 0 ? row.Clan : -1L,
                    "actor.parent_id_1" or "actor.parent_id_2" when row.Ancestry != null => null,
                    "actor.parent_id_1" => row.Parent > 0 ? row.Parent : -1L, "actor.parent_id_2" => row.Other > 0 ? row.Other : -1L,
                    "actor.culture" => city?.culture?.id ?? -1L, "actor.language" => city?.language?.id ?? -1L,
                    "actor.religion" => city?.religion?.id ?? -1L, "actor.civ_kingdom_id" => city?.kingdom?.id ?? -1L,
                    "actor.sex" or "actor.head" or "actor.phenotype_index" or "actor.phenotype_shade" => null,
                    "actor.health" => Math.Max(1,100-row.Wounds), "actor.nutrition" => row.Level,
                    "actor.age_overgrowth" => age, "actor.saved_traits" or "actor.x" or "actor.y" => PersonMissing.Unknown,
                    _ => Scalar(PersonRecords.Native(defaults, key.Substring(6)))
                };
            }
            if (key.StartsWith("custom.", StringComparison.Ordinal)) return Custom(key);
            if (key.StartsWith("position.", StringComparison.Ordinal)) return PersonMissing.LiveOnly;
            int dot = key.IndexOf('.');
            if (dot <= 0) return PersonMissing.Unknown;
            if (key == "character.ElementRoot" && data == null && row.Contents()?["character"] == null) return null;
            string section = key.Substring(0, dot);
            JToken token;
            if (owner == null)
            {
                saved ??= row?.CurrentSections();
                if (row?.Invalid == true) return PersonMissing.Invalid;
                token = saved?[section]?["data"];
            }
            else
            {
                saved ??= new JObject();
                if (!saved.TryGetValue(section, out token))
                {
                    token = ModClass.I.WorldSaves.Actors.Project(owner, section) ?? (JToken)JValue.CreateNull();
                    saved.Add(section, token);
                }
            }
            return FieldValue(token, key.Substring(dot+1).Split('.'), 0, PersonRecords.Fields.ContainsKey(key));
        }

        internal static object FieldValue(JToken token, string[] parts, int position, bool known)
        {
            if (token == null || token.Type == JTokenType.Null) return known ? PersonMissing.Absent : PersonMissing.Unknown;
            if (position == parts.Length)
            {
                if (token is JArray values) return values.Select(item => Scalar((item as JValue)?.Value)).ToArray();
                if (token is JObject) return true;
                return Scalar((token as JValue)?.Value);
            }
            string part = parts[position];
            if (part == "count" && token is JContainer container) return container.Count;
            if (token is JArray list && part is "min" or "max")
            {
                if (list.Count == 0) return PersonMissing.Absent;
                var nums = list.Values<double>();
                return part == "min" ? nums.Min() : nums.Max();
            }
            if (token is not JObject obj) return PersonMissing.Unknown;
            if (!part.EndsWith("[]", StringComparison.Ordinal)) return FieldValue(obj[part], parts, position+1, known);
            var sequence = obj[part.Substring(0, part.Length-2)];
            if (sequence == null) return PersonMissing.Absent;
            var elements = sequence is JObject map ? map.Properties().Select(property => property.Value) : sequence.Children();
            return elements.Select(element => FieldValue(element, parts, position+1, known)).ToArray();
        }

        private static readonly ActorData defaults = new();
        private static object Scalar(object value) => value switch
        {
            null => PersonMissing.Absent,
            Enum v => v.ToString(),
            System.Collections.IList values => values.Cast<object>().ToArray(),
            _ => value
        };

        private object Custom(string field)
        {
            int split = field.IndexOf('.', 7);
            if (split < 0) return PersonMissing.Unknown;
            string key = field.Substring(split + 1);
            if (key == WorldSaveCoordinator.ActorDataKey || key.StartsWith("Cultiway.Residents.",StringComparison.Ordinal)) return PersonMissing.Unknown;
            if (data == null) return PersonMissing.Absent;
            return field.Substring(7,split-7) switch
            {
                "int" when data.custom_data_int?.TryGetValue(key,out var number) == true => number,
                "long" when data.custom_data_long?.TryGetValue(key,out var integer) == true => integer,
                "float" when data.custom_data_float?.TryGetValue(key,out var value) == true => value,
                "bool" when data.custom_data_bool?.TryGetValue(key,out var flag) == true => flag,
                "string" when data.custom_data_string?.TryGetValue(key,out var text) == true => text,
                _ => PersonMissing.Absent
            };
        }
    }
}
