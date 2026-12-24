using System;
using System.Collections.Generic;
using Cultiway.UI.Components;
using Cultiway.Content.Combat.SkillV4;
using static Cultiway.UI.UiJournal;
using System.Linq;

using Cultiway.Const;
using Cultiway.Content;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Modifiers;
using Cultiway.Core.Semantics;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.api;
using UnityEngine;



namespace Cultiway.UI;

/// <summary>
/// 以纯查询方式浏览当前世界魔网。该窗口不会调用 Touch，也不提供学习、编辑或上传操作。
/// </summary>
public sealed class WindowMagicWebBrowser : AbstractWideWindow<WindowMagicWebBrowser>
{
    private enum GroupMode
    {
        Entity,
        Element,
        Ring,
        Source,
        Trajectory
    }

    private enum SortMode
    {
        Name,
        ItemLevel,
        ManaDemand,
        ModifierCount,
        Lifetime
    }

    private enum SourceFilter
    {
        All,
        Default,
        Uploaded
    }

    private enum SemanticFilterState
    {
        Required,
        Excluded
    }

    private sealed class EntryModel
    {
        public MagicWebEntryView Entry;
        public string Name;
        public string EntityId;
        public string EntityName;
        public int AnimationIndex;
        public string TrajectoryId;
        public string TrajectoryName;
        public string ItemLevelName;
        public int ItemLevelValue;
        public float ManaDemand;
        public string[] ModifierNames;
        public SemanticAsset[] Semantics;
        public string SearchText;
    }

    private sealed class MageContext
    {
        public ActorExtend Actor;
        public ElementRoot Root;
        public int MaxRing;
        public int Capacity;
        public int KnownCount;
        public HashSet<string> KnownFamilies;
    }

    private readonly struct Compatibility
    {
        public readonly float Affinity;
        public readonly bool RingAllowed;
        public readonly bool AffinityAllowed;
        public readonly bool KnownFamily;
        public readonly bool CapacityFull;

        public bool Understandable => RingAllowed && AffinityAllowed;

        public Compatibility(float affinity, bool ringAllowed, bool affinityAllowed, bool knownFamily,
            bool capacityFull)
        {
            Affinity = affinity;
            RingAllowed = ringAllowed;
            AffinityAllowed = affinityAllowed;
            KnownFamily = knownFamily;
            CapacityFull = capacityFull;
        }
    }

    public const string Id = "Cultiway.UI.WindowMagicWebBrowser";
    public static readonly Vector2 WindowSize = UiInk.Size(UiVolume.Catalog);

    private const int MaxItemLevel = 35;

    private static readonly SkillBlueprintExporter Exporter = new();
    private static readonly SemanticAsset[] ElementSemantics =
    {
        SkillSemantics.Element.Iron, SkillSemantics.Element.Wood, SkillSemantics.Element.Water,
        SkillSemantics.Element.Fire, SkillSemantics.Element.Earth, SkillSemantics.Element.Neg,
        SkillSemantics.Element.Pos, SkillSemantics.Element.Entropy, SkillSemantics.Element.Generic
    };

    private readonly List<EntryModel> _entries = new();
    private readonly HashSet<SemanticAsset> _elementFilters = new();
    private readonly Dictionary<SemanticAsset, SemanticFilterState> _semanticFilters = new();
    private UiJournalCatalog<EntryModel> catalog;
    private JournalInspection inspection;
    private UiOptionMenu menu;
    private Tab groups, sort, filters, reset, family, source;
    private MageContext mage;
    private string group;
    private string familySignature;
    private static string Web(string key) => ("Cultiway.MagicWeb.UI." + key).Localize();
    private static string T(string key) => JournalInspection.T(key);
    private GroupMode _groupMode;
    private SortMode _sortMode;
    private SourceFilter _sourceFilter;
    private bool _sortDescending;
    private bool _understandableOnly;
    private bool _hideKnown;
    private int _minItemLevel;
    private int _maxItemLevel = MaxItemLevel;
    private string _entityFilter;
    private string _trajectoryFilter;
    private string[] _entityIds = Array.Empty<string>();
    private string[] _trajectoryIds = Array.Empty<string>();
    private int _selectionVersion;
    private int _displayedWorldYear;
    private bool dirty;
    private static WindowMagicWebBrowser instance;

    internal static void ClearWorldState()
    {
        if (instance == null) return;
        instance.menu.Clear();
        instance.inspection.Close();
        instance.catalog.Clear(true);
        instance.group = instance.familySignature = null;
        instance.mage = null;
        instance._entries.Clear();
    }

    protected override void Init()
    {
        instance = this;
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(BackgroundTransform);
        var journal = new UiJournal(context, UiVolume.Catalog, UiPresentations.Magic, UiFamily.Magic);
        menu = journal.Menu(context);
        inspection = JournalInspection.Build(journal);
        catalog = new UiJournalCatalog<EntryModel>(journal.Details, "Magic", item => item.Entry.Signature, Describe,
            Refresh, item => Show(item, false), item => Show(item, true), inspection.Close);
        groups = journal.Link(0, "Group", UiIcons.Options, ShowGroups);
        sort = journal.Link(1, "Sort", UiIcons.Sort, ShowSort);
        source = journal.Link(2, "Source", UiIcons.World, () =>
        {
            _sourceFilter = (SourceFilter)(((int)_sourceFilter + 1) % 3);
            catalog.Restart();
        });
        filters = journal.Link(3, "Filters", UiIcons.Search, ShowFilters);
        family = journal.Link(4, "Family", UiIcons.Spell, () =>
        {
            if (familySignature != null) familySignature = null;
            else familySignature = _entries.FirstOrDefault(item => item.Entry.Signature == catalog.Selected)?.Entry.Profile.FamilySignature;
            group = null;
            catalog.Reset();
        });
        reset = journal.Link(5, "Reset", UiIcons.Reset, ResetView);
    }

    public override void OnNormalEnable()
    {
        MagicWebManager.Instance.Changed += HandleMagicWebChanged;
        ReloadEntries();
    }

    public override void OnNormalDisable()
    {
        MagicWebManager.Instance.Changed -= HandleMagicWebChanged;
        menu.Clear();
        inspection.Close();
        catalog.Clear();
        _entries.Clear();
        mage = null;
    }

    private void OnDestroy()
    {
        if (MagicWebManager.Instance != null) MagicWebManager.Instance.Changed -= HandleMagicWebChanged;
    }

    private void HandleMagicWebChanged() => dirty = true;

    private void Update()
    {
        if (dirty) ReloadEntries();
        else if (_selectionVersion != SelectedUnit.getSelectionVersion() || _displayedWorldYear != GetWorldYear()) Refresh();
    }

    private void ReloadEntries()
    {
        _entries.Clear();
        var manager = MagicWebManager.Instance;
        if (manager != null)
        {
            var query = new MagicWebQuery { MaxRing = 12, MaxResults = int.MaxValue };
            foreach (var entry in manager.Query(query))
            {
                if (entry.Container.IsNull || !entry.Container.HasComponent<SkillContainer>()) continue;
                _entries.Add(BuildEntryModel(entry));
            }
        }

        RefreshFilterAssets();
        if (group != null && !_entries.Any(item => GetGroupKey(item) == group)) group = null;
        if (familySignature != null && !_entries.Any(item => item.Entry.Profile.FamilySignature == familySignature)) familySignature = null;
        dirty = false;
        _displayedWorldYear = GetWorldYear();
        Refresh();
    }

    private static EntryModel BuildEntryModel(MagicWebEntryView entry)
    {
        var container = entry.Container;
        var skill = container.GetComponent<SkillContainer>();
        var entityId = skill.SkillEntityAssetID;
        var trajectoryId = SkillBlueprintTrajectory.ResolveEffectiveId(container);
        string entityName = SpellV4Catalog.TryGet(entityId, out var spell)
            ? LMTools.GetOrKey(spell.Label) : LMTools.GetOrKey(entityId);
        var name = container.HasName ? container.Name.value : string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            var exported = Exporter.Export(container, new SkillBlueprintExportOptions
            {
                PreserveContainerNameAsCustom = true
            });
            name = exported.Blueprint == null
                ? entityName
                : exported.Blueprint.GetDisplayName();
        }

        var itemLevel = container.TryGetComponent(out ItemLevel resolvedLevel)
            ? resolvedLevel
            : ItemLevel.FromValue(0);
        var modifierNames = container.GetComponentTypes()
            .Where(type => typeof(IModifier).IsAssignableFrom(type) && type != typeof(Trajectory))
            .Select(type => (IModifier)container.GetComponent(type))
            .Where(modifier => modifier.ModifierAsset != null && !modifier.ModifierAsset.EditorDerived)
            .OrderBy(modifier => modifier.ModifierAsset.id, StringComparer.Ordinal)
            .Select(modifier => string.IsNullOrWhiteSpace(modifier.GetValue())
                ? modifier.GetKey()
                : $"{modifier.GetKey()}: {modifier.GetValue()}")
            .ToArray();
        var semantics = entry.Semantics.OrderBy(semantic => semantic.id, StringComparer.Ordinal).ToArray();
        if (spell != null)
        {
            var summary = new SpellV4Summary(entityId);
            var traits = summary.Affixes?.Values.AsEnumerable() ?? Enumerable.Empty<string>();
            modifierNames = modifierNames.Concat(traits).Distinct().ToArray();
            if (string.IsNullOrWhiteSpace(name) || name == entityId) name = LMTools.GetOrKey(spell.Label);
        }
        var trajectoryName = LMTools.GetOrFallback(trajectoryId, Web("State.None"));
        var searchParts = new List<string>
        {
            name, entityId, entityName, trajectoryId, trajectoryName
        };
        if (spell != null) searchParts.Add(SkillReading.Spell(entityId).Search);
        searchParts.AddRange(modifierNames);
        searchParts.AddRange(semantics.Select(semantic => semantic.id));
        searchParts.AddRange(semantics.Select(semantic => semantic.GetName()));

        return new EntryModel
        {
            Entry = entry,
            Name = name,
            EntityId = entityId,
            EntityName = entityName,
            AnimationIndex = skill.AnimationIndex,
            TrajectoryId = trajectoryId,
            TrajectoryName = trajectoryName,
            ItemLevelName = FormatMagicItemLevel(itemLevel),
            ItemLevelValue = itemLevel,
            ManaDemand = SkillCastCost.CalculateStepDemand(container),
            ModifierNames = modifierNames,
            Semantics = semantics,
            SearchText = string.Join("\n", searchParts),
        };
    }

    private void Refresh()
    {
        _selectionVersion = SelectedUnit.getSelectionVersion();
        _displayedWorldYear = GetWorldYear();
        mage = BuildMageContext();
        var matches = _entries.Where(item => MatchesFilters(item, mage)).GroupBy(GetGroupKey)
            .OrderBy(items => GetGroupOrder(items.First()), StringComparer.Ordinal)
            .ThenBy(items => GetGroupName(items.First()), StringComparer.Ordinal).SelectMany(SortEntries);
        groups.Text.text = group == null ? Web("Group." + _groupMode) :
            GetGroupName(_entries.First(item => GetGroupKey(item) == group));
        groups.Select(group != null);
        source.Text.text = Web("Filter.Source." + _sourceFilter);
        source.Select(_sourceFilter != SourceFilter.All);
        sort.Text.text = Web("Sort." + _sortMode);
        UiCommandFace.Sort(sort.Button, _sortDescending);
        int active = (_entityFilter == null ? 0 : 1) + (_trajectoryFilter == null ? 0 : 1) +
            (_minItemLevel == 0 && _maxItemLevel == MaxItemLevel ? 0 : 1) + _elementFilters.Count + _semanticFilters.Count +
            (mage != null && _understandableOnly ? 1 : 0) + (mage != null && _hideKnown ? 1 : 0);
        filters.Text.text = string.Format(Web("Format.FilterCount"), active);
        filters.Select(active > 0);
        reset.Text.text = T("Reset");
        family.Text.text = T("Family");
        catalog.Bind(matches, Web("Placeholder.Search"), _entries.Count == 0 ? T("EmptyWeb") : Web("State.NoResults"));
        family.Select(familySignature != null, familySignature != null || catalog.Selected != null);
    }

    private static string Ring(EntryModel item) => string.Format(Web("Format.Ring"), item.Entry.Profile.Ring);

    private UiJournalCatalog<EntryModel>.Face Describe(EntryModel item)
    {
        var skill = item.Entry.Container.GetComponent<SkillContainer>();
        string summary = $"{Ring(item)} · {item.ManaDemand:0.##} {SkillCastResources.Mana.id.Localize()}";
        if (_sortMode == SortMode.Lifetime) summary = Lifetime(item);
        if (_sortMode == SortMode.ItemLevel) summary = item.ItemLevelName;
        if (_sortMode == SortMode.ModifierCount) summary = Web("Sort.ModifierCount") + " " + item.ModifierNames.Length;
        return new(SkillTooltip.DisplayIcon(skill,catalog.IconSize), item.Name, summary, item.Entry.IsDefault ? null : "+");
    }

    private static string Lifetime(EntryModel item) => item.Entry.IsDefault ? Web("Lifetime.Permanent") :
        string.Format(Web("Format.RemainingYears"), GetRemainingYears(item).ToString("0.0"));

    /// <summary>查看只取查询结果，不延长魔网存续时间，也不改变角色掌握记录。</summary>
    private void Show(EntryModel item, bool docked)
    {
        var entry = item.Entry;
        if (entry.Container.IsNull)
        {
            dirty = true;
            return;
        }
        inspection.SelectEntry((item, _selectionVersion, _displayedWorldYear), docked, () => ReadResearch(item));
    }

    private void ReadResearch(EntryModel item)
    {
        var entry = item.Entry;
        string publisher = entry.IsDefault ? Web("Source.Native") :
            string.IsNullOrWhiteSpace(entry.PublisherName) ? Web("Source.UnknownPublisher") : entry.PublisherName;
        var facts = new List<(string, string)>
        {
            (T("Source"), publisher), (T("Lifetime"), Lifetime(item)),
            (T("Ring"), Ring(item) + " · " + entry.Profile.PrimaryElement.GetName())
        };
        if (mage != null)
        {
            var match = ResolveCompatibility(item, mage);
            facts.Add((mage.Actor.Base.getName(), Web(match.Understandable ? "Compatibility.Understandable" : "Compatibility.NotUnderstandable")));
            facts.Add((T("AffinityNeed"), $"{match.Affinity:0.000} / {MagicSetting.MagicStudyAffinityThreshold:0.000}"));
            facts.Add((T("RingLimit"), $"{entry.Profile.Ring} / {mage.MaxRing}"));
            facts.Add((T("Known"), Web(match.KnownFamily ? "State.Yes" : "State.No")));
            facts.Add((T("Capacity"), $"{mage.KnownCount} / {mage.Capacity}" + (match.CapacityFull ? " · " + T("Full") : "")));
        }
        else facts.Add((T("Study"), T("SelectMage")));
        if (!entry.IsDefault) facts.Add((T("Published"), $"{(int)(entry.PublishedWorldTime / TimeScales.SecPerYear)} · #{entry.PublisherActorId}"));
        facts.Add((Web("Filter.ItemLevel"), item.ItemLevelName));
        facts.Add((Web("Sort.ManaDemand"), item.ManaDemand.ToString("0.##")));
        facts.Add((T("Motion"), item.EntityName + " · " + item.TrajectoryName));
        facts.Add((T("Tags"), string.Join(" · ", item.Semantics.Select(tag => tag.GetName()))));
        foreach (string modifier in item.ModifierNames) facts.Add((T("Traits"), modifier));
        inspection.ShowSkill(entry.Container);
        inspection.Prepend(facts);
    }

    private bool MatchesFilters(EntryModel entry, MageContext mage)
    {
        if (!catalog.Matches(entry.SearchText)) return false;
        if (group != null && group != GetGroupKey(entry)) return false;
        if (familySignature != null && familySignature != entry.Entry.Profile.FamilySignature) return false;
        if (entry.ItemLevelValue < _minItemLevel || entry.ItemLevelValue > _maxItemLevel) return false;
        if (_sourceFilter == SourceFilter.Default && !entry.Entry.IsDefault) return false;
        if (_sourceFilter == SourceFilter.Uploaded && entry.Entry.IsDefault) return false;
        if (_entityFilter != null && entry.EntityId != _entityFilter) return false;
        if (_trajectoryFilter != null && entry.TrajectoryId != _trajectoryFilter) return false;
        if (_elementFilters.Count > 0 && !_elementFilters.Any(entry.Semantics.Contains)) return false;
        foreach (var (semantic, state) in _semanticFilters)
        {
            if (state == SemanticFilterState.Required && !entry.Semantics.Contains(semantic)) return false;
            if (state == SemanticFilterState.Excluded && entry.Semantics.Contains(semantic)) return false;
        }

        if (mage == null) return true;
        var compatibility = ResolveCompatibility(entry, mage);
        if (_understandableOnly && !compatibility.Understandable) return false;
        if (_hideKnown && compatibility.KnownFamily) return false;
        return true;
    }

    private string GetGroupKey(EntryModel entry)
    {
        return _groupMode switch
        {
            GroupMode.Entity => $"entity:{entry.EntityId}:{entry.AnimationIndex}",
            GroupMode.Element => $"element:{entry.Entry.Profile.PrimaryElement.id}",
            GroupMode.Ring => $"ring:{entry.Entry.Profile.Ring}",
            GroupMode.Source => entry.Entry.IsDefault ? "source:default" : "source:uploaded",
            GroupMode.Trajectory => $"trajectory:{entry.TrajectoryId}",
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private string GetGroupName(EntryModel entry)
    {
        return _groupMode switch
        {
            GroupMode.Entity => string.Format("Cultiway.MagicWeb.UI.Format.EntityGroup".Localize(),
                entry.EntityName, entry.AnimationIndex + 1),
            GroupMode.Element => entry.Entry.Profile.PrimaryElement.GetName(),
            GroupMode.Ring => string.Format("Cultiway.MagicWeb.UI.Format.Ring".Localize(), entry.Entry.Profile.Ring),
            GroupMode.Source => entry.Entry.IsDefault
                ? "Cultiway.MagicWeb.UI.Source.Native".Localize()
                : "Cultiway.MagicWeb.UI.Source.Uploaded".Localize(),
            GroupMode.Trajectory => entry.TrajectoryName,
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private string GetGroupOrder(EntryModel entry)
    {
        return _groupMode switch
        {
            GroupMode.Entity => $"{entry.EntityName}\u0001{entry.AnimationIndex:D3}",
            GroupMode.Element => Array.IndexOf(ElementSemantics, entry.Entry.Profile.PrimaryElement).ToString("D2"),
            GroupMode.Ring => entry.Entry.Profile.Ring.ToString("D2"),
            GroupMode.Source => entry.Entry.IsDefault ? "00" : "01",
            GroupMode.Trajectory => entry.TrajectoryName,
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private IEnumerable<EntryModel> SortEntries(IEnumerable<EntryModel> entries)
    {
        IOrderedEnumerable<EntryModel> ordered = _sortMode switch
        {
            SortMode.Name => _sortDescending
                ? entries.OrderByDescending(entry => entry.Name, StringComparer.Ordinal)
                : entries.OrderBy(entry => entry.Name, StringComparer.Ordinal),
            SortMode.ItemLevel => _sortDescending
                ? entries.OrderByDescending(entry => entry.ItemLevelValue)
                : entries.OrderBy(entry => entry.ItemLevelValue),
            SortMode.ManaDemand => _sortDescending
                ? entries.OrderByDescending(entry => entry.ManaDemand)
                : entries.OrderBy(entry => entry.ManaDemand),
            SortMode.ModifierCount => _sortDescending
                ? entries.OrderByDescending(entry => entry.ModifierNames.Length)
                : entries.OrderBy(entry => entry.ModifierNames.Length),
            SortMode.Lifetime => _sortDescending
                ? entries.OrderByDescending(GetRemainingYears)
                : entries.OrderBy(GetRemainingYears),
            _ => throw new ArgumentOutOfRangeException()
        };
        return ordered.ThenBy(entry => entry.Name, StringComparer.Ordinal)
            .ThenBy(entry => entry.Entry.Container.Id);
    }

    private static MageContext BuildMageContext()
    {
        if (!SelectedUnit.isSet()) return null;
        var actor = SelectedUnit.unit;
        if (actor.isRekt()) return null;
        var actorExtend = actor.GetExtend();
        if (!actorExtend.HasCultisys<Magic>() || !actorExtend.HasElementRoot()) return null;

        ref var magic = ref actorExtend.GetCultisys<Magic>();
        var context = new MageContext
        {
            Actor = actorExtend,
            Root = actorExtend.GetElementRoot(),
            MaxRing = Cultisyses.GetMaxSpellRing(magic.CurrLevel),
            Capacity = Cultisyses.GetKnownSpellCapacity(magic.CurrLevel),
            KnownFamilies = new HashSet<string>(StringComparer.Ordinal)
        };
        foreach (var skill in actorExtend.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Mana)) continue;
            var profile = MagicSpellProfile.Resolve(skill);
            if (profile == null) continue;
            context.KnownCount++;
            context.KnownFamilies.Add(profile.FamilySignature);
        }
        return context;
    }

    private static Compatibility ResolveCompatibility(EntryModel entry, MageContext mage)
    {
        var profile = entry.Entry.Profile;
        var affinity = ElementRootAffinityResolver.Resolve(
            mage.Root,
            profile.ElementRequirement,
            profile.Semantics).Combined;
        return new Compatibility(affinity, entry.Entry.Profile.Ring <= mage.MaxRing,
            affinity >= MagicSetting.MagicStudyAffinityThreshold,
            mage.KnownFamilies.Contains(entry.Entry.Profile.FamilySignature),
            mage.KnownCount >= mage.Capacity);
    }

    private void RefreshFilterAssets()
    {
        _entityIds = _entries.Select(entry => entry.EntityId).Distinct(StringComparer.Ordinal)
            .OrderBy(AssetLabel, StringComparer.Ordinal).ToArray();
        _trajectoryIds = _entries.Select(entry => entry.TrajectoryId).Distinct(StringComparer.Ordinal)
            .OrderBy(AssetLabel, StringComparer.Ordinal).ToArray();
        if (_entityFilter != null && !_entityIds.Contains(_entityFilter, StringComparer.Ordinal))
            _entityFilter = null;
        if (_trajectoryFilter != null && !_trajectoryIds.Contains(_trajectoryFilter, StringComparer.Ordinal))
            _trajectoryFilter = null;

        var presentSemantics = new HashSet<SemanticAsset>(_entries.SelectMany(entry => entry.Semantics));
        _elementFilters.RemoveWhere(semantic => !presentSemantics.Contains(semantic));
        foreach (var semantic in _semanticFilters.Keys
                     .Where(semantic => !presentSemantics.Contains(semantic)).ToArray())
            _semanticFilters.Remove(semantic);
    }

    private static UiOptionMenuOption Option(string label, Action action, bool selected = false) =>
        new() { Label = label, Select = action, Selected = selected };

    private void Options(string title, IEnumerable<UiOptionMenuOption> choices, bool searchable = false)
    {
        if (inspection.gameObject.activeSelf) inspection.Browse();
        menu.Show(title, choices.ToArray(), searchable);
    }

    private void ShowGroups() => Options(Web("Tooltip.Group.Title"), Enum.GetValues(typeof(GroupMode)).Cast<GroupMode>()
        .Select(mode => Option(Web("Group." + mode), () =>
        {
            _groupMode = mode;
            group = null;
            catalog.Restart();
            var choices = new List<UiOptionMenuOption> { Option(T("All"), catalog.Restart, true) };
            foreach (var set in _entries.GroupBy(GetGroupKey).OrderBy(set => GetGroupOrder(set.First())))
                choices.Add(Option($"{GetGroupName(set.First())} · {set.Count()}", () =>
                {
                    group = set.Key;
                    catalog.Restart();
                }));
            Options(Web("Group." + mode), choices, true);
        }, mode == _groupMode)));

    private void ShowSort()
    {
        var choices = Enum.GetValues(typeof(SortMode)).Cast<SortMode>().Select(mode =>
            Option(Web("Sort." + mode), () => { _sortMode = mode; Refresh(); }, mode == _sortMode)).ToList();
        choices.Add(Option(T(_sortDescending ? "Ascending" : "Descending"), () => { _sortDescending = !_sortDescending; Refresh(); }));
        Options(Web("Tooltip.Sort.Title"), choices);
    }

    private void ShowFilters()
    {
        var options = new List<UiOptionMenuOption>
        {
            Option(_entityFilter == null ? Web("Filter.AllEntities") : AssetLabel(_entityFilter), () => AssetFilter(true)),
            Option(_trajectoryFilter == null ? Web("Filter.AllTrajectories") : AssetLabel(_trajectoryFilter), () => AssetFilter(false)),
            Option(T("MinLevel") + " · " + FormatMagicItemLevel(ItemLevel.FromValue(_minItemLevel)), () => Grade(true)),
            Option(T("MaxLevel") + " · " + FormatMagicItemLevel(ItemLevel.FromValue(_maxItemLevel)), () => Grade(false)),
            Option(Web("TagCategory.Element"), () => Semantics(true)),
            Option(T("Tags"), () => Semantics(false))
        };
        if (mage != null)
        {
            options.Add(Option(Web("Filter.UnderstandableOnly"), () => { _understandableOnly = !_understandableOnly; catalog.Restart(); }, _understandableOnly));
            options.Add(Option(Web("Filter.HideKnown"), () => { _hideKnown = !_hideKnown; catalog.Restart(); }, _hideKnown));
        }
        Options(Web("Tooltip.Filters.Title"), options);
    }

    private void Grade(bool minimum)
    {
        int low = minimum ? 0 : _minItemLevel;
        int high = minimum ? _maxItemLevel : MaxItemLevel;
        Options(T(minimum ? "MinLevel" : "MaxLevel"), Enumerable.Range(low, high - low + 1).Select(value =>
            Option(FormatMagicItemLevel(ItemLevel.FromValue(value)), () =>
            {
                if (minimum) _minItemLevel = value;
                else _maxItemLevel = value;
                catalog.Restart();
            }, value == (minimum ? _minItemLevel : _maxItemLevel))), true);
    }

    private string AssetLabel(string id)
    {
        if (SpellV4Catalog.TryGet(id, out var spell)) return LMTools.GetOrKey(spell.Label);
        return LMTools.GetOrFallback(id, Web("State.None"));
    }

    private void AssetFilter(bool entity)
    {
        var ids = entity ? _entityIds : _trajectoryIds;
        string title = Web(entity ? "Filter.AllEntities" : "Filter.AllTrajectories");
        Options(title, ids.Prepend(null).Select(id => Option(id == null ? title : AssetLabel(id), () =>
        {
            if (entity) _entityFilter = id;
            else _trajectoryFilter = id;
            catalog.Restart();
        }, id == (entity ? _entityFilter : _trajectoryFilter))), true);
    }

    private void Semantics(bool elements)
    {
        var tags = _entries.SelectMany(entry => entry.Semantics).Distinct()
            .Where(tag => (tag.Facet.id == "element") == elements).OrderBy(tag => tag.GetName());
        var choices = new List<UiOptionMenuOption>();
        foreach (var tag in tags)
        {
            bool active = elements ? _elementFilters.Contains(tag) : _semanticFilters.ContainsKey(tag);
            string label = tag.GetName();
            if (!elements && active) label = (_semanticFilters[tag] == SemanticFilterState.Required ? "+ " : "− ") + label;
            choices.Add(Option(label, () =>
            {
                if (elements)
                {
                    if (!_elementFilters.Add(tag)) _elementFilters.Remove(tag);
                }
                else if (!active) _semanticFilters[tag] = SemanticFilterState.Required;
                else if (_semanticFilters[tag] == SemanticFilterState.Required) _semanticFilters[tag] = SemanticFilterState.Excluded;
                else _semanticFilters.Remove(tag);
                catalog.Restart();
                Semantics(elements);
            }, active));
        }
        Options(elements ? Web("Filter.Elements") : T("TagHelp"), choices, true);
    }

    private static string FormatMagicItemLevel(ItemLevel itemLevel) => SkillCastResources.Mana.ItemLevelFormatter(itemLevel);

    private void ResetView()
    {
        _groupMode = GroupMode.Entity;
        _sortMode = SortMode.Name;
        _sortDescending = false;
        _sourceFilter = SourceFilter.All;
        _minItemLevel = 0;
        _maxItemLevel = MaxItemLevel;
        group = familySignature = _entityFilter = _trajectoryFilter = null;
        _elementFilters.Clear();
        _semanticFilters.Clear();
        _understandableOnly = _hideKnown = false;
        catalog.Reset();
    }

    private static double GetRemainingYears(EntryModel entry)
    {
        if (entry.Entry.IsDefault) return double.PositiveInfinity;
        var elapsed = GetWorldTime() - entry.Entry.LastAccessWorldTime;
        return Math.Max(0d, MagicSetting.MagicWebExpirationYears - elapsed / TimeScales.SecPerYear);
    }

    private static double GetWorldTime()
    {
        return World.world?.map_stats?.world_time ?? 0d;
    }

    private static int GetWorldYear()
    {
        return Mathf.FloorToInt((float)(GetWorldTime() / TimeScales.SecPerYear));
    }

}
