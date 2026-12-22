using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Persistence;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using UnityEngine;
using static Cultiway.Core.Chronicles.WorldChronicle;

namespace Cultiway.Content.Autonomy;

/// <summary>人物帧只保留可序列化的外观参数。纪念像附带原版站立帧以供资源变化时回看。</summary>
internal sealed class PortraitRecord
{
    public string Species, Dye, Weapon, Stage, Image;
    public int Head, Skin, Shade, Age, Version = 1;
    public ActorSex Sex;
    public bool Adult, King, Warrior, Wise, Scholar;
    public double Appeared;
    // 同一刻可以连续突破，记录留影前已经确认的最后一件事。
    public long Through = -1;
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public List<ActorChronicle.Moment> Legacy;

    internal static List<ActorChronicle.Moment> ReadLegacy(ActorData data)
    {
        var moments = ActorChronicle.Legacy(data);
        return moments.Count == 0 ? null : moments;
    }

    /// <summary>当时佩戴的实物与当时的装配分开保存，换件和易主都不会改写旧像。</summary>
    internal sealed class Ornament
    {
        public string Key, Name;
        public Components.ArtifactAppearance Shape;
    }

    internal static string[] CaptureEquipment(Actor actor)
    {
        return actor.TryReadExtend(out var owner) && owner.HasEquippedArtifacts()
            ? CaptureEquipment(owner.GetEquippedArtifacts()) : null;
    }

    internal static string[] CaptureEquipment(IEnumerable<Entity> equipped)
    {
        var records = new List<string>();
        foreach (var item in equipped)
        {
            if (item.IsNull || !item.TryGetComponent(out Components.ArtifactAppearance shape)) continue;
            records.Add(JsonConvert.SerializeObject(new Ornament
            {
                Key = WorldSaveIdentity.Key(item), Name = Cultiway.UI.CreatureInfoPages.InventoryPage.Name(item), Shape = shape
            }));
            if (records.Count == Cultiway.UI.CreatureInfoPages.ActorProfile.MaxArtifacts) break;
        }
        return records.Count == 0 ? null : records.ToArray();
    }

    /// <summary>从当前窗口实际使用的原版帧提取小图，不读取屏幕。</summary>
    internal static PortraitRecord Capture(Actor actor, string stage, bool pin)
    {
        var data = actor.data;
        var record = new PortraitRecord
        {
            Species = actor.asset.id,
            Head = data.head,
            Sex = data.sex,
            Skin = data.phenotype_index,
            Shade = data.phenotype_shade,
            Age = actor.getAge(),
            Adult = actor.isAdult(),
            Scholar = (actor.asset.id == strings.SA.human || actor.asset == Actors.EasternHuman) && actor.TryReadExtend(out var owner) && owner.HasCultisys<Components.Xian>(),
            King = actor.isKing(),
            Warrior = actor.isWarrior() && actor.equipment?.helmet?.isEmpty() == false,
            Wise = actor.hasTrait("wise"),
            Dye = actor.kingdom?.getColor()?.color_main,
            Stage = stage,
            Appeared = data.created_time,
            Weapon = actor.hasWeapon() ? actor.getWeaponAsset()?.id : null
        };
        if (pin || actor.subspecies?.mutation_skin_asset != null)
        {
            var sprite = ActorPortraitStage.Frame(actor);
            if (sprite != null && sprite.texture.isReadable && sprite.rect.width <= 128 && sprite.rect.height <= 128)
            {
                var r = sprite.rect;
                var small = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
                try
                {
                    // 大图集在帧尾才上传。刚生成的头像必须读同一批原版像素，不能强制刷新整张图集。
                    var atlas = DynamicSpritesLibrary.units.getAtlas();
                    if (atlas.texture == sprite.texture && atlas.dirty)
                    {
                        var pixels = new Color32[small.width * small.height];
                        for (int y = 0; y < small.height; y++)
                            Array.Copy(atlas.pixels, ((int)r.y + y) * sprite.texture.width + (int)r.x,
                                pixels, y * small.width, small.width);
                        small.SetPixels32(pixels);
                    }
                    else small.SetPixels(sprite.texture.GetPixels((int)r.x, (int)r.y, small.width, small.height));
                    if (!small.GetPixels32().Any(c => c.a > 0)) return record;
                    small.Apply();
                    record.Image = Convert.ToBase64String(small.EncodeToPNG());
                }
                finally { UnityEngine.Object.Destroy(small); }
            }
        }
        return record;
    }

    /// <summary>优先使用冻结的像素。只把本次新建的纹理交给窗口回收。</summary>
    internal Sprite Render(long id, out Texture2D owned)
    {
        owned = null;
        if (!string.IsNullOrEmpty(Image))
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            bool decoded;
            try { decoded = tex.LoadImage(Convert.FromBase64String(Image)); }
            catch (FormatException) { decoded = false; }
            if (decoded && tex.GetPixels32().Any(c => c.a > 0))
            {
                owned = tex;
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f));
            }
            UnityEngine.Object.Destroy(tex);
        }
        var asset = Species == null ? null : AssetManager.actor_library.get(Species);
        if (asset == null) return null;
        if (Version != 1) return null;
        if (asset.has_override_sprite || asset.is_boat || asset.texture_asset == null) return asset.getSpriteIcon();
        var dye = string.IsNullOrEmpty(Dye) ? null : ColorAsset.getExistingColorAsset(Dye);
        dye ??= ColorAsset.getAllColorsList().FirstOrDefault();
        if (dye == null) return asset.getSpriteIcon();
        var data = new ActorAvatarData
        {
            asset = asset,
            sex = Sex,
            actor_id = id,
            head_id = Head,
            phenotype_index = Skin,
            phenotype_skin_shade = Shade,
            kingdom_color = dye,
            is_adult = Adult,
            is_king = King,
            is_warrior = Warrior,
            is_wise = Wise
        };
        try { return ActorPortraitStage.Frame(data) ?? asset.getSpriteIcon(); }
        catch (IndexOutOfRangeException) { return asset.getSpriteIcon(); }
    }
}

public static partial class People
{
    /// <summary>本次原版死亡开始时的值，在确认死亡时提交。被取消的死亡不会留在人口档案里。</summary>
    internal sealed class LastView
    {
        internal Chronicle World;
        internal Fact Person;
        internal readonly List<Fact> Relations = new();
        internal Chronicle.Retention Priority;
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Actor, LastView> pending = new();

    /// <summary>只取当时已知的名称，灭国或文化消失后仍可读。</summary>
    private static List<Witness> PortraitContext(Actor actor)
    {
        var people = Context(actor);
        if (actor.kingdom?.isCiv() == true) people.Add(new Witness("kingdom:" + actor.kingdom.id, actor.kingdom.name, "kingdom"));
        if (actor.culture?.data != null) people.Add(new Witness("culture:" + actor.culture.id, actor.culture.name, "culture"));
        return people;
    }

    /// <summary>用历史键记录人物变化，独立于地图上是否还存在本人。</summary>
    public static void Remember(Actor actor, string stage, bool pin = false)
    {
        if (!CanWrite(actor) || !actor.isAlive()) return;
        var tier = pin || actor.isFavorite() || WorldChronicle.Book.Watching(Person(actor.id)) ? Chronicle.Retention.Pinned : Chronicle.Retention.Life;
        var image = PortraitRecord.Capture(actor, stage, tier == Chronicle.Retention.Pinned);
        image.Through = WorldChronicle.Book.Total;
        WorldChronicle.Book.Remember(new Fact(Stamp(actor), "Portrait", PortraitContext(actor).ToArray(), JsonConvert.SerializeObject(image))
            { Attachments = PortraitRecord.CaptureEquipment(actor) }, tier);
    }

    /// <summary>原版释放装备、伴侣与师徒之前只取必要的值。</summary>
    internal static void BeforeDeath(Actor actor)
    {
        if (!CanWrite(actor) || !actor.isAlive()) return;
        pending.Remove(actor);
        bool protect = actor.isFavorite() || WorldChronicle.Book.Watching(Person(actor.id));
        if (!protect && !actor.asset.civ && !YaoBeasts.SpiritBond.Bound(actor)) return;
        var at = Stamp(actor);
        var witnesses = PortraitContext(actor);
        var who = witnesses[0];
        var snapshot = new LastView
        {
            World = WorldChronicle.Book,
            Priority = protect ? Chronicle.Retention.Pinned :
            actor.isKing() || actor.HasSect() ? Chronicle.Retention.Life : Chronicle.Retention.Lineage
        };
        var picture = PortraitRecord.Capture(actor, null, protect || actor.isKing());
        picture.Legacy = PortraitRecord.ReadLegacy(actor.data);
        snapshot.Person = new Fact(at, "Departed", witnesses.ToArray(), JsonConvert.SerializeObject(picture), 1)
            { Attachments = PortraitRecord.CaptureEquipment(actor) };
        void Link(long id, string role)
        {
            if (id <= 0 || id == actor.id) return;
            var other = World.world.units.get(id);
            var party = new Witness(Person(id), other?.data?.name, role);
            snapshot.Relations.Add(new Fact(at, "Kin", new[] { who, party }));
        }
        Link(actor.data.parent_id_1, "Parent");
        Link(actor.data.parent_id_2, "Parent");
        Link(actor.lover?.id ?? PopulationRegister.SpouseOf(actor.id), "Partner");
        if (YaoBeasts.SpiritBond.Other(actor) is { } companion)
            Link(companion.id, YaoBeasts.SpiritBond.IsKeeper(actor) ? "SpiritCompanion" : "SpiritKeeper");
        if (actor.TryReadExtend(out var owner)) CollectTeachers(owner.E, who, at, snapshot.Relations);
        pending.Add(actor, snapshot);
    }

    /// <summary>包含师父和未出师的弟子，取出师以前的实际拜师时间。</summary>
    internal static void CollectTeachers(Entity entity, Witness who, HistoryStamp at, List<Fact> records)
    {
        if (entity.IsNull) return;
        var masters = entity.GetRelations<MasterApprenticeRelation>();
        for (int i = 0; i < masters.Length; i++) Record(masters[i].Master, "Teacher", masters[i]);
        foreach (var pupil in entity.GetIncomingLinks<MasterApprenticeRelation>().Entities)
            if (pupil.TryGetRelation<MasterApprenticeRelation, Entity>(entity, out var link))
                Record(pupil, link.IsSuccessor ? "Successor" : "Student", link);
        void Record(Entity other, string role, MasterApprenticeRelation link)
        {
            if (other.IsNull) return;
            long id = WorldObjectSaveService.PersonId(other);
            if (id <= 0) return;
            var party = new Witness(Person(id), World.world.units.get(id)?.data?.name, role);
            var since = link.ApprenticeTime > 0 ? new HistoryStamp(link.ApprenticeTime, WorldCalendar.Year(link.ApprenticeTime)) : at;
            records.Add(new Fact(since, "Kin", new[] { who, party }));
        }
    }

    /// <summary>与原版计数使用同一确认时点。死因来自最终受击记录。</summary>
    internal static void ConfirmDeath(Actor actor, AttackType cause)
    {
        Ancestry.Retire(actor.id);
        if (!pending.TryGetValue(actor, out var record)) return;
        pending.Remove(actor);
        if (WorldChronicle.Book != record.World) return;
        var item = record.Person;
        WorldChronicle.Book.Remember(new Fact(item.At, item.Kind, item.Parties.ToArray(), item.Subject, 1, reason: cause.ToString())
            { Attachments = item.Attachments }, record.Priority);
        foreach (var link in record.Relations) WorldChronicle.Book.Remember(link, record.Priority);
    }

    /// <summary>城册区间只展开被点中的一个编号。与活人资料共用同一人物键。</summary>
    internal static Fact Departure(long id, int year = int.MaxValue) => WorldChronicle.Book.Memories(id, year)
        .FirstOrDefault(f => f.Kind == "Departed" && id >= Chronicle.PersonId(f.Lead) && id - Chronicle.PersonId(f.Lead) < f.Value);

    internal static PortraitRecord Portrait(long id, Fact item) => item.Process == "residents" ?
        PopulationRegister.PastPortrait(id, item).Portrait : JsonConvert.DeserializeObject<PortraitRecord>(item.Subject);

    internal static string PastName(long id, Fact entry) => entry.Process == "residents" ?
        PopulationRegister.PastPortrait(id, entry).Name : entry.Lead.Name;
}
