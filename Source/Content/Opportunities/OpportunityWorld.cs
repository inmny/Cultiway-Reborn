using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;
using Newtonsoft.Json;

namespace Cultiway.Content;

/// <summary>原物自身记载寄存地点，继续使用正式物件存档，不保存物件副本。</summary>
internal struct RelicSeal : IComponent
{
    public long Site;
    public bool Suspended;
}

/// <summary>由世界存档持有。沉寂时只有地点、来源、知识索引和一件可选原物。</summary>
internal sealed partial class OpportunityWorld
{
    internal sealed partial class Site
    {
        public long Id, Founder, Death, Space, Gate, Heir, Keeper;
        public string Name, Book, Spell;
        public int Tile, Element, Rank, Core;
        public double Retry;
        public long EndMonth;
        public float Mastery;
        public double Charge, Opening, Progress;
        public bool Prepared, Published, Closed, Remnant;
        public double NextSignal, LastWork, LastArrival;
        /// <summary>达到破禁和个人出力门槛后的共同应答截止时间。后到者不能续期。</summary>
        public double DecideAt;
        public int Participants, Reversals;
        public long Revealed;
        [JsonIgnore] public readonly List<long> Attending = new();
        [JsonIgnore] public readonly HashSet<long> Travelling = new();
        public Dictionary<long, double> Reports = new();
        public Dictionary<long, double> Visits = new();
        public Dictionary<long, double> Effort = new();
        [JsonIgnore] public readonly List<ActorExtend> Present = new();
        [JsonIgnore] public Entity Treasure;
        [JsonIgnore] public bool HasItem => !Treasure.IsNull && Treasure.TryGetComponent(out RelicSeal seal) && seal.Site == Id;
        [JsonIgnore] public WorldTile Ground => World.world.GetTile(Tile % MapBox.width, Tile / MapBox.width);
    }

    public long Sequence;
    public Dictionary<long, Site> Sites = new();
    internal static OpportunityWorld Current { get; private set; } = new();

    internal static void Initialize(WorldSaveCoordinator saves)
    {
        RegisterGroups();
        ActorExtend.RegisterActionOnDeath(owner =>
        {
            foreach (var work in Current.Works)
                if (work.Holder==owner.Base.id) { work.Holder=0; work.Offered=true; }
            if (owner.HasComponent<YuanshenTrueDeathState>()) Current.EndLink(owner.Base.id);
        });
        RegisterSigns();
        Core.SubWorlds.Runtime.SubWorldRuntime.StepCompleted += room => Current.AdvanceLocal(room);
        Core.SubWorlds.SubWorldManager.Removed += id =>
        {
            Current.Works.RemoveAll(w=>w.Space==id);
            Current.Domains.RemoveAll(d => d.Space == id);
            Current.Crossings.RemoveAll(c => c.Space == id);
            Current.Signs.RemoveAll(s => s.Source.Space == id);
        };
        ActorExtend.DamageSettled += (victim, source, lost, _, _) =>
        {
            if (source != null && source.isActor() && lost > 0)
                Current.SurfaceHit(source.a, victim.Base, (int)lost);
        };
        saves.WorldRestored += () => { Current.RestoreWorks(); Current.RestoreLifetimes(); Current.RestoreCrossings(); Current.RestoreDomains(); Current.RestoreBodies(); foreach (var site in Current.Sites.Values) if (!site.Finished) Current.Publish(site); };
        Events.ProductionLifecycle.RegisterCompleted(result =>
        {
            if (result.Producer?.Base?.data == null || result.Product.IsNull || result.OutputCount <= 0) return;
            Current.Contribute(result.Producer, FortuneUse.Craft);
            if (result.FinalLevel.Stage >= 2) Current.Record(result.Producer, false, result.FinalLevel.Stage);
        });
        saves.World.Register(new SaveSection<MapBox, OpportunityWorld>("opportunities", "天地机缘", 2,
            _ => Current, (_, value) => Current = value, value =>
            {
                value.ValidateWorks();
                value.ValidateCrossings();
                value.ValidateDomains();
                value.IndexLinks();
                value.ValidateSchools();
                if (value.Nominees.Count > 2048 || value.Regions.Values.Any(t => t.Roots != null &&
                    (t.Roots.Length != 8 || t.Roots.Any(x => !(x >= 0 && x <= 60)))))
                    throw new System.IO.InvalidDataException("地域相性或候选数量异常");
                if (value.Signs.Count > MaxSigns) throw new System.IO.InvalidDataException("在途异象过多");
                foreach (var sign in value.Signs) sign.Validate();
                if (value.Skies.Count > 3 || value.Finds.Count > 64 || value.Skies.Any(s => s.Rule == null || s.Plan.Count == 0 ||
                    s.Tile < 0 || s.Tile >= MapBox.width * MapBox.height || s.Hits < 0 || s.Hits > s.Count) ||
                    value.Finds.Any(f => f.Tile < 0 || f.Tile >= MapBox.width * MapBox.height || !f.Form.Valid || f.Need <= 0 || f.Left < 0))
                    throw new System.IO.InvalidDataException("天象或灵物资料无效");
                foreach (var pair in value.Sites)
                    if (pair.Key <= 0 || pair.Key > value.Sequence || pair.Value.Id != pair.Key ||
                        pair.Value.Element is < 0 or > 7 || pair.Value.Tile < 0 || !(pair.Value.Charge >= 0 && pair.Value.Charge <= 1) ||
                        !(pair.Value.Progress >= 0 && pair.Value.Progress <= 1))
                        throw new System.IO.InvalidDataException("无效遗址");
            }, migrations: new ISaveMigration[] { new LocalOwnership() })
        { BeforeActors = true });
        saves.WorldCleared += () => Current = new();
    }

    internal void Connect(Entity item, RelicSeal seal)
    {
        if (!Sites.TryGetValue(seal.Site, out var site) || site.HasItem || item.GetIncomingLinks<InventoryRelation>().Entities.Any())
            throw new System.IO.InvalidDataException("遗物与遗址不一致");
        site.Treasure = item;
    }

    /// <summary>借物、消耗品、正在施放或加工的器物不得交付。</summary>
    internal static bool Transferable(Entity item) => !item.IsNull && item.HasComponent<Artifact>() &&
        !item.HasComponent<SectTreasureLoan>() && !item.HasComponent<RelicSeal>() &&
        !item.Tags.HasAny(Tags.Get<TagOccupied, TagConsumed, TagUncompleted, TagRecycle>()) &&
        !item.GetIncomingLinks<SectTreasureRelation>().Entities.Any();

    internal static int Element(ActorExtend actor)
    {
        int element = 0;
        if (actor.TryGetComponent(out ElementRoot root))
            for (int i = 1; i < 8; i++)
                if (Math.Abs(root[i]) > Math.Abs(root[element])) element = i;
        return element;
    }

    /// <summary>只在本人的暮年换工或真正死亡时交付。突死只留道，不与击杀者争夺随身物。</summary>
    internal Site Deposit(ActorExtend owner, bool living)
    {
        Actor actor = owner.Base;
        var ground = actor.current_tile;
        if (!living && Sites.Count > 0)
        {
            foreach (var record in Sites.Values)
                if (record.Founder == actor.id)
                {
                    if (record.Prepared)
                    {
                        record.Prepared = false;
                        record.Death = FortuneWorld.Current.Month;
                    }
                    return record;
                }
        }
        if (ground == null || !owner.TryGetComponent(out Xian xian) || xian.CurrLevel < XianLevels.XianBase) return null;
        if (living && (actor.has_attack_target || actor.stats[strings.S.lifespan] <= 0 ||
            actor.getAge() < actor.stats[strings.S.lifespan] * .9f)) return null;
        long person = actor.id;
        if (living)
            foreach (var record in Sites.Values)
                if (record.Founder == person) return record;
        if (Sites.Count >= 128 || ModClass.I.SubWorldManager?.IsAway(actor) == true) return null;
        var book = owner.GetMainCultibook();
        string spell = null;
        foreach (var skill in owner.GetLearnedSkillsInOrder())
            if (!skill.IsNull && skill.TryGetComponent(out SkillContainer record) &&
                LearnedSpellV4Abilities.IsRecipe(record.SkillEntityAssetID))
            {
                spell = record.SkillEntityAssetID;
                break;
            }
        Entity item = living ? owner.GetItems().FirstOrDefault(it => Transferable(it) &&
            !owner.GetOperatingArtifacts().Contains(it)) : default;
        if (item.IsNull && (xian.CurrLevel < XianLevels.Jindan || book == null && spell == null)) return null;
        var site = new Site
        {
            Id = ++Sequence,
            Founder = person,
            Name = actor.getName(),
            Prepared = living,
            Death = FortuneWorld.Current.Month,
            Tile = ground.tile_id,
            Element = Element(owner),
            Rank = xian.CurrLevel,
            Book = book?.id,
            Spell = spell,
            Mastery = book == null ? 0 : owner.GetMainCultibookMastery(),
            Treasure = item
        };
        Sites.Add(site.Id, site);
        if (!item.IsNull)
        {
            Seal(site, owner, item);
        }
        return site;
    }

    private static void Seal(Site site, ActorExtend owner, Entity item)
    {
        site.Treasure = item;
        var actor = owner.Base;
        if (owner.IsArtifactEquipped(item)) owner.UnequipArtifact(item, true);
        owner.ExtractSpecialItem(item);
        item.AddComponent(new RelicSeal { Site = site.Id, Suspended = item.Tags.Has<TagSuspendAliveTimeLimit>() });
        item.AddTag<TagSuspendAliveTimeLimit>();
        InventoryLifecycle.Commit(actor, item, "Seal");
    }

    /// <summary>只取出已托付的那件原物。重复申领和过时的读档引用都不能再发一份。</summary>
    internal static bool Deliver(Site site, ActorExtend recipient)
    {
        if (!site.HasItem || site.Keeper != 0 || !recipient.Base.isAlive()) return false;
        var item = site.Treasure;
        if (item.GetIncomingLinks<InventoryRelation>().Entities.Any()) return false;
        Take(site, recipient, "Inherit");
        site.Keeper = recipient.Base.id;
        return true;
    }

    private static void Take(Site site, ActorExtend recipient, string operation)
    {
        var item = site.Treasure;
        var seal = item.GetComponent<RelicSeal>();
        if (!seal.Suspended) item.RemoveTag<TagSuspendAliveTimeLimit>();
        item.RemoveComponent<RelicSeal>();
        item.AddComponent(new RelicOrigin { Site = site.Id });
        site.Carried = item;
        recipient.AddSpecialItem(item);
        site.Treasure = default;
        InventoryLifecycle.Commit(recipient.Base, item, operation);
    }
}
