using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Persistence;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Newtonsoft.Json;
using static Cultiway.Core.Chronicles.WorldChronicle;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>同批居民共用外形、姓名词库和出生版本。保留单户已经固定的姓名和颜色。</summary>
    private sealed class FormerHouse
    {
        public string Species, Name, Dye, Weapon;
        public bool Scholar;
        public Form[] Forms;
        public List<ActorChronicle.Moment> Legacy;
        public long Subspecies;
        public int Age, Edition, Adult;
        public uint Seed;
    }

    /// <summary>除名以后仅在查看时还原一位。消失的物种缺少名称来源时保留编号。</summary>
    internal static (string Name, PortraitRecord Portrait) PastPortrait(long id, Fact record)
    {
        var house = JsonConvert.DeserializeObject<FormerHouse>(record.Subject);
        var row = new Cohort
        {
            Species = house.Species,
            Subspecies = house.Subspecies,
            Edition = house.Edition,
            Forms = house.Forms,
            Seed = house.Seed,
            People = 1,
            Person = id
        };
        var form = row.AppearanceFor(id);
        string name = house.Name;
        if (string.IsNullOrEmpty(name) && (AssetManager.actor_library.get(row.Species) != null ||
            form?.Vocabulary != null && Words().ContainsKey(form.Vocabulary))) name = NameFor(row, id, null);
        return (name ?? "#" + id, new PortraitRecord
        {
            Species = row.Species,
            Age = house.Age,
            Adult = house.Age >= house.Adult,
            Sex = form?.Sex ?? (row.PersonalSeed(id) % 2 == 0 ? ActorSex.Female : ActorSex.Male),
            Skin = form?.Skin ?? 0,
            Shade = form?.Shade ?? 0,
            Head = form?.Head ?? -1,
            Dye = house.Dye,
            Scholar = house.Scholar,
            Weapon = house.Weapon,
            Legacy = house.Legacy,
            Appeared = -1
        });
    }

    /// <summary>在所有权回收前使用实际交出的区间。剔除已迁出或幸存的编号。</summary>
    private static void ArchiveLoss(Cohort row, AttackType cause)
    {
        if (!Active || row.People <= 0) return;
        double now = World.world.getCurWorldTime();
        long space = row.Clock == null ? 0 : ModClass.I.SubWorldManager.Worlds.FirstOrDefault(w => w.Clock == row.Clock)?.InstanceId ?? 0;
        var at = new HistoryStamp(now, WorldCalendar.Year(now), space, row.LocalTime);
        var data = row.Original();
        var house = new FormerHouse
        {
            Species = row.Species,
            Subspecies = row.Subspecies,
            Edition = row.Edition,
            Age = Math.Max(0, WorldCalendar.Year(row.LocalTime) - row.Year),
            Adult = row.Adult,
            Forms = row.Forms,
            Seed = row.People == 1 ? row.PersonalSeed(row.IdAt(0)) : 0,
            Name = data?.name
        };
        if (data != null)
        {
            house.Forms = new[] { new Form { Head = data.head, Sex = data.sex, Skin = data.phenotype_index, Shade = data.phenotype_shade } };
            data.get(DyeKey, out house.Dye);
            house.Legacy = PortraitRecord.ReadLegacy(data);
            house.Scholar = (row.Species == strings.SA.human || row.Species == Actors.EasternHuman.id) &&
                row.Contents()?["cultivation"]?["data"]?["Xian"] is Newtonsoft.Json.Linq.JObject;
            if (data.saved_items != null)
                foreach (long item in data.saved_items)
                    if (World.world.items.get(item)?.asset is { equipment_type: EquipmentType.Weapon } weapon)
                    {
                        house.Weapon = weapon.id;
                        break;
                    }
        }
        string shape = JsonConvert.SerializeObject(house, Compact);
        var tier = data == null ? Chronicle.Retention.Population : Chronicle.Retention.Lineage;
        int cursor = 0;
        foreach (var run in row.Units)
        {
            var who = new Witness(Person(run.First), house.Name);
            var holder = data == null ? default : WorldObjectSaveService.Holder(run.First);
            WorldChronicle.Book.Remember(new Fact(at, "Departed", new[] { who }, shape, run.Length, "residents", reason: cause.ToString())
            {
                Attachments = holder.IsNull ? null : PortraitRecord.CaptureEquipment(WorldObjectSaveService.StoredArtifacts(holder))
            }, tier);
            if (row.Ancestry == null)
                Lineage(at, run.First, row.Parent, row.Other, run.Length, false);
            else
            {
                while (cursor < row.Ancestry.Length && row.Ancestry[cursor].First + row.Ancestry[cursor].Length <= run.First) cursor++;
                for (int i = cursor; i < row.Ancestry.Length && row.Ancestry[i].First < run.End; i++)
                {
                    var birth = row.Ancestry[i];
                    long start = Math.Max(run.First, birth.First), offset = start - birth.First;
                    Lineage(at, start, birth.Father + offset, birth.Mother + offset, (int)(Math.Min(run.End, birth.First + birth.Length) - start), true);
                }
            }
            if (data == null) continue;
            Ancestry.Retire(run.First);
            if (row.Spouse > 0) WorldChronicle.Book.Remember(new Fact(at, "Kin", new[] { who, new Witness(Person(row.Spouse), "", "Partner") }), tier);
            if (row.Partner > 0) WorldChronicle.Book.Remember(new Fact(at, "Kin", new[] { who, new Witness(Person(row.Partner), "", "SpiritCompanion") }), tier);
            var ties = new List<Fact>();
            People.CollectTeachers(holder, who, at, ties);
            foreach (var tie in ties) WorldChronicle.Book.Remember(tie, tier);
        }
    }

    /// <summary>同户多名孩子可共用父母，成批出生的父母则按编号依次对应。</summary>
    internal static void Lineage(HistoryStamp at, long first, long father, long mother, int count, bool aligned)
    {
        if (!Active || first <= 0 || father <= 0 && mother <= 0 || count <= 0) return;
        var parties = new List<Witness> { new(Person(first), "") };
        if (father > 0) parties.Add(new Witness(Person(father), "", "parent"));
        if (mother > 0 && mother != father) parties.Add(new Witness(Person(mother), "", "parent"));
        WorldChronicle.Book.Remember(new Fact(at, "Descent", parties.ToArray(), value: count, process: aligned ? "paired" : "house"), Chronicle.Retention.Lineage);
    }
}
