using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Content.Persistence;
using NeoModLoader.utils;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>按亚种保留出生时可用的体貌。取样只带走原版外观参数，不引用原人物。</summary>
    private sealed class Form
    {
        public ActorSex Sex;
        public int Head, Skin, Shade;
        public string Style, Vocabulary;

        internal static Form From(Actor model) => new()
        {
            Sex = model.data.sex, Head = model.data.head, Skin = model.data.phenotype_index,
            Shade = model.data.phenotype_shade, Style = Patch.PatchNameGenerator.ResidentStyle(model)
        };
    }

    private sealed partial class Cohort
    {
        /// <summary>同户共用少量表型。搬迁时随原户移动，已取得姓名与衣着的快照优先。</summary>
        public Form[] Forms;
        internal Form AppearanceFor(long id) => Forms is { Length: > 0 } ? Forms[PersonalSeed(id) % Forms.Length] : null;
    }

    /// <summary>只在新建人口块时取样。每个城市的同亚种复用同一个原型池。</summary>
    private static void PrepareForms(Census book, City city)
    {
        Dictionary<long, Form[]> pools = null;
        foreach (var row in book.Residents)
        {
            if (row.Forms != null || row.Identity != null) continue;
            pools ??= new Dictionary<long, Form[]>();
            if (!pools.TryGetValue(row.Subspecies, out var forms))
            {
                forms = city.units.Where(a => a.isAlive() && a.subspecies?.id == row.Subspecies && a.asset.id == row.Species)
                    .OrderBy(a => a.id).Take(12).Select(Form.From).ToArray();
                if (forms.Length == 0) continue;
                foreach (var form in forms)
                    form.Vocabulary = VocabularyFor(city.units.First(a => a.isAlive() && a.subspecies?.id == row.Subspecies), form.Style);
                pools.Add(row.Subspecies, forms);
            }
            row.Forms = row.People == 1 && row.Person != 0 ? new[] { forms[row.Seed % forms.Length] } : forms;
            book.Dirty = true;
        }
    }

    /// <summary>按原版编号还原独立副本。已保存的人物含原版自定义数据及全部已登记的人物存档段。</summary>
    private static ActorData Describe(Cohort row, long id, Actor model, int year, City city, WorldTile tile)
    {
        if (!row.Contains(id)) return null;
        ActorData data;
        if (!string.IsNullOrEmpty(row.Identity))
        {
            data = JsonConvert.DeserializeObject<ActorData>(row.Identity, JsonHelper.read_settings);
            if (data.id != id) return null;
            if (row.Nutrition.HasValue) data.nutrition = row.Level;
            data.lover = row.Spouse > 0 ? row.Spouse : -1;
            data.set("Cultiway.Bond.Partner", row.Partner);
            if (row.CurrentSections() is { } current && !ReferenceEquals(row.Contents(), current))
                data.set(WorldSaveCoordinator.ActorDataKey, SaveSectionRegistry<ActorExtend>.Pack(current, ModClass.I.GetDeclaration().Version));
            row.Progress?.Restore(data, WorldCalendar.Today, WorldCalendar.DaySeconds);
            data.age_overgrowth = year - row.Year - Date.getYearsSince(data.created_time);
        }
        else
        {
            var species = World.world.subspecies.get(row.Subspecies);
            if (species == null) return null;
            var form = row.AppearanceFor(id) ?? (model == null ? null : Form.From(model));
            var seed = row.PersonalSeed(id);
            var parents = row.Parents(id);
            var sex = form?.Sex ?? (seed % 2 == 0 ? ActorSex.Female : ActorSex.Male);
            data = new ActorData
            {
                id = id, asset_id = row.Species, subspecies = row.Subspecies,
                created_time = World.world.getCurWorldTime(), age_overgrowth = Math.Max(0, year - row.Year),
                name = NameFor(row, id, model), sex = sex, head = form?.Head ?? -1,
                phenotype_index = form?.Skin ?? 0, phenotype_shade = form?.Shade ?? 0,
                saved_traits = species.getActorBirthTraits().getTraitsAsStrings(),
                culture = city?.culture?.id ?? -1, religion = city?.religion?.id ?? -1, language = city?.language?.id ?? -1,
                parent_id_1 = parents.Father > 0 ? parents.Father : -1, parent_id_2 = parents.Mother > 0 ? parents.Mother : -1,
                clan = row.Clan > 0 ? row.Clan : -1, family = row.Home > 0 ? row.Home : -1,
                health = Math.Max(1, 100 - row.Wounds), nutrition = row.Level
            };
            if (row.BirthAffinity > 0) data.set(ExternalPotions.PotionAffinity.Blood, (int)row.BirthAffinity);
            string basis = row.Sections;
            if (row.CurrentSections() is { } timed && !ReferenceEquals(row.Contents(), timed))
                basis = SaveSectionRegistry<ActorExtend>.Pack(timed, ModClass.I.GetDeclaration().Version);
            if (basis != null) data.set(WorldSaveCoordinator.ActorDataKey, basis);
            if (row.Wakan > 0 || row.Discipline == nameof(Components.Magic) && row.Study >= 6 || seed % 2048 == 0)
            {
                var talent = new CharacterSaveData { ElementRoot = Affinity(seed) };
                var packed = ModClass.I.WorldSaves.Actors.PackSection("character", talent, ModClass.I.GetDeclaration().Version);
                if (basis != null)
                {
                    var sections = Newtonsoft.Json.Linq.JObject.Parse(basis);
                    sections["sections"]["character"] ??= Newtonsoft.Json.Linq.JObject.Parse(packed)["sections"]["character"];
                    packed = sections.ToString(Formatting.None);
                }
                data.set(WorldSaveCoordinator.ActorDataKey, packed);
            }
            // 出生和成年特质只按本人的种子抽取，查询与加载顺序无关。
            data.saved_traits = data.saved_traits?.ToList() ?? new List<string>();
            var asset = AssetManager.actor_library.get(row.Species);
            Develop(AssetManager.traits.pot_traits_birth, (int)(seed % (species.getMaxRandomMutations() + 1)));
            if (year - row.Year >= row.Adult) Develop(AssetManager.traits.pot_traits_growup, (int)(seed % 3));
            void Develop(List<ActorTrait> pool, int count)
            {
                for (int i = 0; i < count && pool.Count > 0; i++)
                {
                    seed = Mix(seed, id, i);
                    var trait = pool[(int)(seed % pool.Count)];
                    if (asset.traits_ignore?.Contains(trait.id) == true || data.saved_traits.Contains(trait.id) ||
                        trait.acquire_grow_up_sapient_only && !asset.civ) continue;
                    data.saved_traits.Add(trait.id);
                }
            }
        }
        Overlay(data);
        data.set(BirthKey, row.Year);
        data.set(LifeKey, row.Lifespan);
        data.cityID = city?.id ?? -1;
        data.civ_kingdom_id = city?.kingdom?.id ?? -1;
        data.x = tile?.x ?? 0;
        data.y = tile?.y ?? 0;
        return data;
    }

    /// <summary>和读取资料共用 ActorData。进入原版后由原版计算上限，恢复已存数值时不重新发放属性。</summary>
    private static Actor CreateResident(Cohort row, WorldTile tile, int year, Kingdom kingdom, City city = null,
        long id = 0, Actor model = null)
    {
        if (id == 0) id = row.IdAt(row.People - 1);
        if (World.world.units.get(id) != null) return null;
        row.Contents();
        if (row.Invalid) return null;
        model ??= ModelFor(city, row);
        var data = Describe(row, id, model, year, city, tile);
        if (data == null) return null;
        if (data.saved_items?.Any(item => World.world.items.get(item) is not { shouldbe_removed: false } current ||
            current.hasCity() || current.hasActor() || !equipmentOwners.TryGetValue(item, out long held) || held != id) == true) return null;
        data.cityID = data.homeBuildingID = -1;
        data.civ_kingdom_id = kingdom?.id ?? -1;
        // 父母、家庭和氏族交给 RestorePerson 双向登记。
        data.family = data.clan = -1;
        if (row.Identity == null && Look(model, row.PersonalSeed(id), year - row.Year < row.Adult,
                row.AppearanceFor(id), id) is { } outfit)
        {
            if (outfit.Clothing >= 0) data.set(ClothingKey, outfit.Clothing);
            if (!string.IsNullOrEmpty(outfit.Dye)) data.set(DyeKey, outfit.Dye);
        }
        var actor = World.world.units.loadObject(data);
        if (actor == null) return null;
        if (row.Identity != null)
        {
            WorldObjectSaveService.Resume(actor.GetExtend());
            return actor;
        }
        actor.updateStats();
        actor.setHealth(actor.getMaxHealth());
        actor.setStamina(actor.getMaxStamina());
        actor.setMana(actor.getMaxMana());
        actor.setNutrition(row.Level);
        actor.timer_action = 0;
        return actor;
    }

    /// <summary>原版种族提供命名资源，个人身份不依赖样本演员编号。</summary>
    private static Actor ModelFor(City city, Cohort row) => city?.units.FirstOrDefault(a =>
        a.isAlive() && a.asset.id == row.Species && a.subspecies?.id == row.Subspecies);
}
