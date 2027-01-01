using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Utils;
using Cultiway.Core.Semantics;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content;

public enum MagicWebPublishStatus
{
    Added,
    Duplicate,
    Invalid,
    NotMana,
    Unavailable
}

public readonly struct MagicWebPublishResult
{
    public MagicWebPublishStatus Status { get; }
    public Entity Container { get; }
    public bool Success => Status is MagicWebPublishStatus.Added or MagicWebPublishStatus.Duplicate;

    public MagicWebPublishResult(MagicWebPublishStatus status, Entity container = default)
    {
        Status = status;
        Container = container;
    }
}

public sealed class MagicWebQuery
{
    public HashSet<SemanticAsset> RequiredSemantics { get; } = new();
    public HashSet<SemanticAsset> AnySemantics { get; } = new();
    public HashSet<SemanticAsset> ExcludedSemantics { get; } = new();
    public int MaxRing = 12;
    public int MaxResults = MagicSetting.MagicStudyQueryLimit;
    public int SelectionSeed;
    internal ActorExtend Reader;
}

public sealed class MagicWebEntryView
{
    public Entity Container { get; internal set; }
    public MagicSpellProfile Profile { get; internal set; }
    public IReadOnlyCollection<SemanticAsset> Semantics { get; internal set; }
    public bool IsDefault { get; internal set; }
    public string Signature { get; internal set; }
    public long PublisherActorId { get; internal set; }
    public string PublisherName { get; internal set; }
    public double PublishedWorldTime { get; internal set; }
    public double LastAccessWorldTime { get; internal set; }
}

/// <summary>
/// 管理当前世界的魔网实体、公开法术去重索引和语义倒排索引。
/// 被收录的法术容器视为不可变对象；改进法术必须先克隆，再上传新容器。
/// </summary>
[Dependency(typeof(SkillCastResources), typeof(LearnedSpellV4Abilities))]
public sealed partial class MagicWebManager : ICanInit, ICanReload
{
    private sealed class Entry
    {
        public Entity Container;
        public string Signature;
        public HashSet<SemanticAsset> Semantics;
        public MagicSpellProfile Profile;
        public double LastAccessWorldTime;
        public double PublishedWorldTime;
        public long PublisherActorId;
        public string PublisherName;
        public bool IsDefault;
        public bool Legacy;
        /// <summary>旧档未记录节点时保留公开范围。</summary>
        public long[] Nodes;
        public long Academy;
        public long Organization;
        public int Generation;
    }

    private readonly Dictionary<string, Entity> _containersBySignature = new(StringComparer.Ordinal);
    private readonly Dictionary<SemanticAsset, HashSet<Entity>> _containersBySemantic = new();
    private readonly Dictionary<int, Entry> _entriesByEntityId = new();
    private readonly List<Entity>[] _containersByRing = Enumerable.Range(0, 13)
        .Select(_ => new List<Entity>()).ToArray();

    private Entity _magicWebEntity;
    private bool _defaultsSeeded;
    private double _nextSweepWorldTime;

    public static MagicWebManager Instance { get; private set; }

    /// <summary>魔网条目集合或条目寿命发生变化时触发。</summary>
    public event Action Changed;

    public Entity MagicWebEntity => _magicWebEntity;
    public int Count => _entriesByEntityId.Values.Count(entry => TryGetEntry(entry.Container, out _));
    public int DefaultCount => _entriesByEntityId.Values.Count(entry =>
        entry.IsDefault && TryGetEntry(entry.Container, out _));

    /// <summary>保存公开法术的归属与历史，查询索引不进入存档。</summary>
    /// <param name="reference">把对象转换为存档编号的方法。</param>
    internal List<Persistence.MagicWebSaveEntry> CaptureWorldSave(Func<Entity, string> reference)
        => _entriesByEntityId.Values.Select(entry => new Persistence.MagicWebSaveEntry
        {
            Skill = reference(entry.Container), IsDefault = entry.IsDefault, Legacy = entry.Legacy,
            Nodes = entry.Nodes, Organization = entry.Organization, Academy = entry.Academy, Generation = entry.Generation,
            PublisherActorId = entry.PublisherActorId, PublisherName = entry.PublisherName,
            PublishedAt = entry.PublishedWorldTime, AccessedAt = entry.LastAccessWorldTime
        }).ToList();

    /// <summary>从已恢复法术重建公开索引，不再次生成默认法术或刷新寿命。</summary>
    /// <param name="records">当前操作使用的资料。</param>
    /// <param name="resolve">从存档编号取得当前对象的方法。</param>
    /// <param name="report">本次读取的转换与跳过报告。</param>
    internal void RestoreWorldSave(List<Persistence.MagicWebSaveEntry> records,
        Func<string, Entity> resolve, Core.Persistence.SaveLoadReport report)
    {
        Clear();
        _magicWebEntity = ModClass.I.W.CreateEntity(new MagicWeb());
        foreach (var record in records)
        {
            try
            {
                Entity container = resolve(record.Skill);
                var result = Register(container, record.IsDefault);
                if (!result.Success) throw new System.IO.InvalidDataException("法术已不符合魔网要求");
                _defaultsSeeded |= record.IsDefault;
                Entry entry = _entriesByEntityId[result.Container.Id];
                entry.PublisherActorId = record.PublisherActorId;
                entry.Legacy = record.Legacy;
                entry.Nodes = record.Nodes;
                entry.Academy = record.Academy;
                entry.Organization = record.Organization;
                entry.Generation = record.Generation;
                entry.PublisherName = record.PublisherName;
                entry.PublishedWorldTime = record.PublishedAt;
                entry.LastAccessWorldTime = record.AccessedAt;
            }
            catch (System.IO.InvalidDataException error) { report.Skip("魔网", record.Skill, error.Message); }
        }
        // 旧档的默认集可能早于新学派。按基础配方补缺，保留上传人、学院权限和访问历史。
        _defaultsSeeded = false;
        Changed?.Invoke();
    }

    public void Init()
    {
        Instance = this;
        ModClass.I.GeneralLogicSystems.Add(new MagicWebUpdateSystem(this));
        Tick();
    }

    public void OnReload()
    {
        Clear();
    }

    /// <summary>
    /// 上传一个资源需求中包含 mana 的法术。重复结构返回魔网中的规范容器，不接管上传容器。
    /// </summary>
    public MagicWebPublishResult TryPublish(Entity container, ActorExtend publisher = null)
    {
        if (!EnsureReady()) return new MagicWebPublishResult(MagicWebPublishStatus.Unavailable);
        var result = Register(container, false, publisher);
        if (result.Success) Changed?.Invoke();
        return result;
    }

    /// <summary>
    /// 按结构签名查找公开法术，不更新访问时间。
    /// </summary>
    public bool TryFindBySignature(string signature, out Entity container)
    {
        if (string.IsNullOrEmpty(signature))
        {
            container = default;
            return false;
        }

        if (_containersBySignature.TryGetValue(signature, out container) && TryGetEntry(container, out _)) return true;
        container = default;
        return false;
    }

    /// <summary>
    /// 按结构签名访问公开法术，并更新其最后访问时间。
    /// </summary>
    public bool TryAccessBySignature(string signature, out Entity container)
    {
        if (!TryFindBySignature(signature, out container)) return false;
        Touch(container);
        return true;
    }

    /// <summary>
    /// 判断容器当前是否仍是魔网中的公开条目。
    /// </summary>
    public bool Contains(Entity container)
    {
        return TryGetEntry(container, out _);
    }

    /// <summary>
    /// 获取魔网收录时计算的法术档案。
    /// </summary>
    public bool TryGetProfile(Entity container, out MagicSpellProfile profile)
    {
        if (TryGetEntry(container, out var entry))
        {
            profile = entry.Profile;
            return true;
        }

        profile = null;
        return false;
    }

    /// <summary>
    /// 按环级以及必选、任选、排除语义执行有界查询，查询本身不刷新访问时间。
    /// </summary>
    public IReadOnlyList<MagicWebEntryView> Query(MagicWebQuery query)
    {
        if (query == null || query.MaxResults <= 0) return Array.Empty<MagicWebEntryView>();

        var maxRing = Math.Clamp(query.MaxRing, 0, 12);
        HashSet<Entity> candidates = query.Reader == null ? null : Sample(maxRing, query.SelectionSeed);
        foreach (var semantic in query.RequiredSemantics)
        {
            if (!_containersBySemantic.TryGetValue(semantic, out var matched))
                return Array.Empty<MagicWebEntryView>();
            if (query.Reader == null && (candidates == null || matched.Count < candidates.Count)) candidates = matched;
        }

        HashSet<Entity> ownedCandidates = null;
        if (candidates == null && query.AnySemantics.Count > 0)
        {
            ownedCandidates = new HashSet<Entity>();
            foreach (var semantic in query.AnySemantics)
            {
                if (_containersBySemantic.TryGetValue(semantic, out var matched)) ownedCandidates.UnionWith(matched);
            }
            candidates = ownedCandidates;
        }

        if (candidates == null)
        {
            ownedCandidates = new HashSet<Entity>();
            for (var ring = 0; ring <= maxRing; ring++) ownedCandidates.UnionWith(_containersByRing[ring]);
            candidates = ownedCandidates;
        }

        var result = new List<MagicWebEntryView>(Math.Min(candidates.Count, query.MaxResults));
        foreach (var container in candidates
                     .OrderBy(entity => ResolveQueryOrder(entity.Id, query.SelectionSeed))
                     .ThenBy(entity => entity.Id))
        {
            if (!TryGetEntry(container, out var entry)) continue;
            if (entry.Profile.Ring > maxRing) continue;
            if (query.Reader != null && !Readable(query.Reader, entry)) continue;
            if (query.RequiredSemantics.Any(semantic => !entry.Semantics.Contains(semantic))) continue;
            if (query.AnySemantics.Count > 0 && !query.AnySemantics.Any(entry.Semantics.Contains)) continue;
            if (query.ExcludedSemantics.Any(entry.Semantics.Contains)) continue;

            result.Add(new MagicWebEntryView
            {
                Container = container,
                Profile = entry.Profile,
                Semantics = entry.Semantics.OrderBy(semantic => semantic.id, StringComparer.Ordinal).ToArray(),
                IsDefault = entry.IsDefault,
                Signature = entry.Signature,
                PublisherActorId = entry.PublisherActorId,
                PublisherName = entry.PublisherName,
                PublishedWorldTime = entry.PublishedWorldTime,
                LastAccessWorldTime = entry.LastAccessWorldTime
            });
            if (result.Count >= query.MaxResults) break;
        }

        return result;
    }

    private static int ResolveQueryOrder(int entityId, int selectionSeed)
    {
        unchecked
        {
            var value = (uint)(entityId ^ selectionSeed);
            value ^= value >> 16;
            value *= 0x7feb352d;
            value ^= value >> 15;
            value *= 0x846ca68b;
            value ^= value >> 16;
            return (int)(value & 0x7fffffff);
        }
    }

    /// <summary>
    /// 获取同时拥有全部指定语义的法术。候选查询本身不计为访问。
    /// </summary>
    public IReadOnlyList<Entity> QueryBySemantics(
        IEnumerable<SemanticAsset> requiredSemantics,
        int maxResults = int.MaxValue)
    {
        var query = new MagicWebQuery { MaxResults = maxResults };
        if (requiredSemantics != null)
        {
            query.RequiredSemantics.UnionWith(requiredSemantics);
        }
        return Query(query).Select(entry => entry.Container).ToArray();
    }

    /// <summary>
    /// 返回法术在魔网中的语义副本。
    /// </summary>
    public IReadOnlyCollection<SemanticAsset> GetSemantics(Entity container)
    {
        return TryGetEntry(container, out var entry)
            ? entry.Semantics.OrderBy(semantic => semantic.id, StringComparer.Ordinal).ToArray()
            : Array.Empty<SemanticAsset>();
    }

    /// <summary>
    /// 记录一次对魔网法术的明确访问。候选扫描和普通施法不应调用此方法。
    /// </summary>
    public bool Touch(Entity container)
    {
        if (!TryGetEntry(container, out var entry)) return false;
        entry.LastAccessWorldTime = GetWorldTime();
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// 让魔法体系单位直接学习魔网中的规范容器，并记录访问时间。
    /// </summary>
    public SkillOwnershipResult Learn(ActorExtend learner, Entity container)
    {
        if (learner == null || !learner.HasCultisys<Magic>()) return SkillOwnershipResult.Invalid;
        if (!CanRead(learner, container)) return SkillOwnershipResult.Invalid;

        var result = SkillOwnershipService.Learn(learner, container);
        if (result is SkillOwnershipResult.Added or SkillOwnershipResult.Duplicate) Touch(container);
        return result;
    }

    /// <summary>
    /// 清除当前世界的魔网根实体和全部运行时索引。
    /// </summary>
    internal void ClearWorldState()
    {
        Clear();
    }

    internal void Tick()
    {
        if (!EnsureReady()) return;

        var now = GetWorldTime();
        if (now < _nextSweepWorldTime) return;
        _nextSweepWorldTime = now + MagicSetting.MagicWebSweepIntervalYears * TimeScales.SecPerYear;
        SweepExpired(now);
    }

    private bool EnsureReady()
    {
        if (World.world?.map_stats == null) return false;

        if (_magicWebEntity.IsNull)
        {
            _magicWebEntity = ModClass.I.W.CreateEntity(new MagicWeb());
            _defaultsSeeded = false;
            _nextSweepWorldTime = GetWorldTime();
        }

        if (!_defaultsSeeded)
        {
            SeedDefaults();
        }

        return true;
    }

    private readonly Dictionary<string,Entity> textbooks=new(StringComparer.Ordinal);
    /// <summary>只交出同一世界、本人能读的公版教材。借阅时再走正式研习检查。</summary>
    internal bool Textbook(ActorExtend reader,string key,out MagicStudyState page)
    {
        page=default;
        if(!textbooks.TryGetValue(key,out var entity)||entity.IsNull||reader==null||!reader.HasCultisys<Magic>())return false;
        page.Candidate=entity;
        return MagicWebStudyPlanner.TryResolve(reader,page,out var profile,out _,out _) &&
            profile.Ring<=Cultisyses.GetMaxSpellRing(reader.GetCultisys<Magic>().CurrLevel);
    }

    private void SeedDefaults()
    {
        if (SkillCastResources.Mana == null) return;

        var added = 0;
        foreach (string id in LearnedSpellV4Abilities.MagicRecipes())
        {
            if (textbooks.ContainsKey(id)) continue;
            Entity container = LearnedSpellV4Abilities.CreateMagicRecipe(id);
            if (Register(container, true).Status == MagicWebPublishStatus.Added) added++;
            else SkillBlueprintCompiler.Recycle(container);
        }

        _defaultsSeeded = true;
        if (added > 0) Changed?.Invoke();
        ModClass.LogInfo($"魔网已生成 {added} 个默认 mana 法术");
    }

    private MagicWebPublishResult Register(Entity container, bool isDefault, ActorExtend publisher = null)
    {
        if (container.IsNull || !container.HasComponent<SkillContainer>())
        {
            return new MagicWebPublishResult(MagicWebPublishStatus.Invalid);
        }

        ref var skill = ref container.GetComponent<SkillContainer>();
        if (skill.CastResourceRequirement?.ResourceAssetIds == null ||
            !skill.CastResourceRequirement.ResourceAssetIds.Contains(SkillCastResources.Mana.id,
                StringComparer.Ordinal))
        {
            return new MagicWebPublishResult(MagicWebPublishStatus.NotMana);
        }

        if (skill.Asset == null || !LearnedSpellV4Abilities.IsRecipe(skill.Asset.id))
            return new MagicWebPublishResult(MagicWebPublishStatus.Invalid);

        var signature = SkillContainerSignature.Build(container);
        if (string.IsNullOrEmpty(signature)) return new MagicWebPublishResult(MagicWebPublishStatus.Invalid);

        if (_containersBySignature.TryGetValue(signature, out var duplicate))
        {
            if (TryGetEntry(duplicate, out var duplicateEntry))
            {
                if(isDefault)textbooks[skill.SkillEntityAssetID]=duplicate;
                duplicateEntry.IsDefault |= isDefault;
                duplicateEntry.LastAccessWorldTime = GetWorldTime();
            }
            return new MagicWebPublishResult(MagicWebPublishStatus.Duplicate, duplicate);
        }

        var semantics = SkillSemanticCollector.NewSet();
        SkillSemanticCollector.CollectAssetSemantics(skill.Asset, semantics);
        SkillSemanticCollector.CollectModifierSemantics(container, semantics);
        SkillSemanticCollector.CollectTrajectorySemantics(skill.Asset, container, semantics);
        var profile = MagicSpellProfile.Evaluate(container);
        if (profile == null || string.IsNullOrEmpty(profile.FamilySignature))
            return new MagicWebPublishResult(MagicWebPublishStatus.Invalid);

        if (container.Tags.Has<TagOccupied>()) container.RemoveTag<TagOccupied>();
        if (container.Tags.Has<TagRecycle>()) container.RemoveTag<TagRecycle>();

        _magicWebEntity.AddRelation(new SkillMasterRelation { SkillContainer = container });
        var now = GetWorldTime();
        var publisherActor = publisher?.Base;
        var entry = new Entry
        {
            Container = container,
            Signature = signature,
            Semantics = semantics,
            Profile = profile,
            LastAccessWorldTime = now,
            PublishedWorldTime = now,
            Legacy = publisher != null && publisher.TryGetComponent(out Magic author) && author.level >= 9,
            PublisherActorId = !isDefault && !publisherActor.isRekt() ? publisherActor.data.id : -1L,
            PublisherName = !isDefault && !publisherActor.isRekt() ? publisherActor.getName() : string.Empty,
            IsDefault = isDefault
        };
        if (!isDefault && publisherActor?.data != null)
        {
            entry.Nodes = [Node(publisherActor)];
            if (!entry.Legacy && !publisherActor.hasTrait(ActorTraits.OpenSource))
                entry.Organization = Organizations.Registry.Current.Publisher(publisherActor);
            if (entry.Organization==0 && !entry.Legacy && profile.Ring > 2 && !publisherActor.hasTrait(ActorTraits.OpenSource) &&
                Society.Academy.Office(publisher) != null)
            {
                var school = publisher.GetCultisys<Magic>().school;
                entry.Academy = school.Nation;
                entry.Generation = school.Generation;
            }
        }
        if(isDefault)textbooks[skill.SkillEntityAssetID]=container;
        _entriesByEntityId[container.Id] = entry;
        _containersBySignature[signature] = container;
        _containersByRing[profile.Ring].Add(container);
        foreach (var semantic in semantics)
        {
            if (!_containersBySemantic.TryGetValue(semantic, out var matched))
            {
                matched = new HashSet<Entity>();
                _containersBySemantic[semantic] = matched;
            }
            matched.Add(container);
        }

        return new MagicWebPublishResult(MagicWebPublishStatus.Added, container);
    }

    private void SweepExpired(double now)
    {
        var expiration = MagicSetting.MagicWebExpirationYears * TimeScales.SecPerYear;
        var expired = _entriesByEntityId.Values
            .Where(entry => !entry.IsDefault && !entry.Legacy && now - entry.LastAccessWorldTime >= expiration)
            .ToArray();

        foreach (var entry in expired)
        {
            RemoveEntry(entry);
        }
        if (expired.Length > 0) Changed?.Invoke();
    }

    private void RemoveEntry(Entry entry)
    {
        _entriesByEntityId.Remove(entry.Container.Id);
        _containersBySignature.Remove(entry.Signature);
        _containersByRing[entry.Profile.Ring].Remove(entry.Container);
        foreach (var semantic in entry.Semantics)
        {
            if (!_containersBySemantic.TryGetValue(semantic, out var matched)) continue;
            matched.Remove(entry.Container);
            if (matched.Count == 0) _containersBySemantic.Remove(semantic);
        }

        if (entry.Container.IsNull) return;
        if (!_magicWebEntity.IsNull) _magicWebEntity.RemoveRelation<SkillMasterRelation>(entry.Container);
    }

    private bool TryGetEntry(Entity container, out Entry entry)
    {
        if (!container.IsNull && _entriesByEntityId.TryGetValue(container.Id, out entry) &&
            entry.Container == container && container.HasComponent<SkillContainer>())
        {
            return true;
        }

        entry = null;
        return false;
    }

    private void Clear()
    {
        foreach (var entry in _entriesByEntityId.Values.ToArray())
        {
            RemoveEntry(entry);
        }

        textbooks.Clear();
        _entriesByEntityId.Clear();
        _containersBySignature.Clear();
        _containersBySemantic.Clear();
        foreach (var ring in _containersByRing) ring.Clear();
        if (!_magicWebEntity.IsNull) _magicWebEntity.DeleteEntity();
        _magicWebEntity = default;
        _defaultsSeeded = false;
        _nextSweepWorldTime = 0d;
        Changed?.Invoke();
    }

    private static double GetWorldTime()
    {
        return World.world?.map_stats?.world_time ?? 0d;
    }
}

internal sealed class MagicWebUpdateSystem : BaseSystem, IWorldStateClearable
{
    private readonly MagicWebManager _manager;

    public MagicWebUpdateSystem(MagicWebManager manager)
    {
        _manager = manager;
    }

    void IWorldStateClearable.ClearWorldState()
    {
        _manager.ClearWorldState();
    }

    protected override void OnUpdateGroup()
    {
        base.OnUpdateGroup();
        _manager.Tick();
    }
}
