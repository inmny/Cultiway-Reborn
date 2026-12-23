using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>在附体人物面板上方按页展示当前主动能力，并允许点击直选。</summary>
internal sealed class ControlledActiveAbilityBar : MonoBehaviour
{
    private const string RootName = "CultiwayControlledActiveAbilityBar";
    private const string HeaderFormatKey = "cultiway_control_ability_bar_format";
    private const string TooltipSummaryKey = "cultiway_control_ability_tooltip_summary";
    private const string TooltipDetailKey = "cultiway_control_ability_tooltip_detail";
    private const string UnknownAbilityKey = "cultiway_control_ability_unknown";
    private const int MaxColumns = 10;
    private const float FallbackBottom = 8f;
    private const float NameWidth = 244f;
    private const float HeaderHeight = 20f;
    private static ControlledActiveAbilityBar _instance;
    private readonly List<ActiveAbilityHandle> _abilities = new();
    private readonly ControlledActiveAbilitySlot[] _slots = new ControlledActiveAbilitySlot[MaxColumns];
    private Actor _actor;
    private RectTransform _rootRect;
    private Text _header;
    private Button previous, next;
    private ControlledQuickChoice[] groups;
    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private bool _visible;
    private int selectionVersion, selected, first, columns;
    private float refreshAt, nextLinks;
    private uint learnedRevision;
    private Item weapon;
    private readonly HashSet<ActiveAbilityHandle> links = new();
    private Image progress;
    private Text phase;
    internal static System.Func<Actor, float> ReadEffect;
    private ActorActionPhase? displayedPhase;
    private string language;
    internal static int Count => _instance != null && _instance._visible ? _instance._abilities.Count : 0;

    internal static void Ensure()
    {
        if (_instance != null) return;

        var root = new GameObject(RootName, typeof(RectTransform), typeof(CanvasGroup),
            typeof(ControlledActiveAbilityBar));
        Transform parent = CanvasMain.instance?.canvas_ui?.transform;
        if (parent != null) root.transform.SetParent(parent, false);
    }

    internal static bool ConsumesPointerInput()
    {
        if (_instance == null || !_instance._visible || _instance._rootRect == null) return false;
        Camera eventCamera = _instance._canvas != null &&
                             _instance._canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? _instance._canvas.worldCamera
            : null;
        return RectTransformUtility.RectangleContainsScreenPoint(
            _instance._rootRect,
            Input.mousePosition,
            eventCamera);
    }

    private void Awake()
    {
        _instance = this;
        _rootRect = GetComponent<RectTransform>();
        _canvasGroup = GetComponent<CanvasGroup>();
        ConfigureRootRect();
        SetVisible(false);
    }

    /// <summary>只在切换人物、翻页或定期核对清单时读取资料。施放入口仍按实时能力校验。</summary>
    private void Update()
    {
        if (ControlledPossessionInputGate.BlocksPossessionActions || ScrollWindow.isWindowActive() ||
            !ControlledCultivatorSkillControls.TryGetControlledActor(out var actor))
        {
            Hide();
            return;
        }
        if (_header == null)
        {
            Transform inner = PossessionUI.instance?.transform.Find("Inner");
            if (inner == null) return;
            transform.SetParent(inner, false);
            _canvas = GetComponentInParent<Canvas>();
            BuildVisuals();
        }
        int capacity = Mathf.Clamp((int)((((RectTransform)transform.parent).rect.width - 164) / 36), 1, MaxColumns);
        var caster = actor.GetExtend();
        if (_actor != actor || learnedRevision != caster.LearnedSkillRevision || weapon != actor.getWeapon() ||
            columns != capacity || Time.unscaledTime >= refreshAt ||
            selectionVersion != ControlledCultivatorSkillControls.SelectionVersion ||
            language != LocalizedTextManager.instance.language)
        {
            nextLinks = 0;
            learnedRevision = caster.LearnedSkillRevision;
            weapon = actor.getWeapon();
            _actor = actor;
            columns = capacity;
            selectionVersion = ControlledCultivatorSkillControls.SelectionVersion;
            language = LocalizedTextManager.instance.language;
            refreshAt = Time.unscaledTime + .25f;
            selected = ControlledCultivatorSkillControls.CollectSelectableAbilities(actor, _abilities);
            if (selected < 0)
            {
                foreach (var slot in _slots) slot.Clear();
                SetVisible(false);
            }
            else ShowPage();
        }
        if (!_visible) return;
        UpdateCast(actor);
        if (Time.unscaledTime >= nextLinks)
        {
            nextLinks = Time.unscaledTime + .075f;
            links.Clear();
            ControlledCultivatorSkillControls.ReadLinks?.Invoke(caster, links);
            bool left = false, right = false;
            foreach (var link in links)
            {
                int index = _abilities.IndexOf(link);
                left |= index >= 0 && index < first;
                right |= index >= first + columns;
            }
            UiJournal.Slice((Image)previous.targetGraphic, left ? UiInk.Red : UiInk.Pine);
            UiJournal.Slice((Image)next.targetGraphic, right ? UiInk.Red : UiInk.Pine);
        }
        for (int i = 0; i < columns && first + i < _abilities.Count; i++)
            _slots[i].Refresh(caster, links.Contains(_abilities[first + i]));
    }

    /// <summary>执行器归还动作后立刻收起读条。避免用技能冷却反推蓄势。</summary>
    private void UpdateCast(Actor actor)
    {
        ActorActionPhase? current = null;
        if (ActorActions.TryRead(actor, World.world.getCurWorldTime(), out var action) && action.Driven &&
            action.Source == ActorActionSource.Ability && action.Phase is ActorActionPhase.Prepare or ActorActionPhase.Act)
        {
            current = action.Phase;
            progress.fillAmount = action.Progress;
        }
        else if (ReadEffect?.Invoke(actor) is float remaining && remaining > 0)
        {
            current = ActorActionPhase.Recover;
            progress.fillAmount = remaining;
        }
        if (displayedPhase == current) return;
        displayedPhase = current;
        phase.gameObject.SetActive(current.HasValue);
        if (!current.HasValue) return;
        bool preparing = current == ActorActionPhase.Prepare;
        progress.color = preparing ? UiJournal.Style.Gold : UiJournal.Style.Jade;
        phase.text = (current == ActorActionPhase.Recover ? "Cultiway.Hud.Lasting" : preparing ? "Cultiway.Hud.Prepare" : "Cultiway.Hud.Act").Localize();
    }

    /// <summary>上下页直接选中对应页首项，轮选和数字键继续使用原始全表顺序。</summary>
    private void Turn(int step)
    {
        int pages = (_abilities.Count + columns - 1) / columns;
        if (pages < 2) return;
        int page = (first / columns + step + pages) % pages;
        SelectAbility(_abilities[page * columns]);
    }

    private void BuildVisuals()
    {
        UiInkVolume.AttachHud((RectTransform)transform, UiPresentations.Knight);
        groups = [new(transform, ControlledQuickChoice.Group.Artifact, Choose),
            new(transform, ControlledQuickChoice.Group.Weapon, Choose), new(transform, ControlledQuickChoice.Group.Paper, Choose)];
        var plaque = UiJournal.Art(transform, "Selection", 0, 0, NameWidth, HeaderHeight, UiInk.Wash);
        _header = UiJournal.Label(plaque.transform, "CurrentAbility", 47, 0, NameWidth - 94, HeaderHeight, 9,
            UiJournal.Style.Gold, TextAnchor.MiddleCenter);
        phase = UiJournal.Label(plaque.transform, "Phase", 36, -18, 38, 16, 9, UiJournal.Style.Ivory, TextAnchor.MiddleCenter);
        var channel = UiJournal.Art(phase.transform, "Channel", 38, 1, 127, 14, UiInk.Folder + "meter");
        progress = UiJournal.Art(channel.transform, "Progress", 2, 2, 123, 10, UiInk.Folder + "fill");
        progress.type = Image.Type.Filled;
        progress.fillMethod = Image.FillMethod.Horizontal;
        phase.gameObject.SetActive(false);
        previous = Arrow(UiIcons.Previous, -1);
        next = Arrow(UiIcons.Next, 1);
        var template = ControlledActiveAbilitySlot.CreateTemplate(transform);
        for (int i = 0; i < MaxColumns; i++)
        {
            _slots[i] = i == 0 ? template : Instantiate(template, transform, false);
        }
        foreach (var slot in _slots)
        {
            slot.Initialize(SelectAbility);
            slot.gameObject.SetActive(false);
        }
    }

    private Button Arrow(string icon, int step)
    {
        var key = UiJournal.Art(transform, step < 0 ? "Previous" : "Next", 0, 0, 22, 22, UiInk.Pine);
        UiJournal.Art(key.transform, "Arrow", 4, 4, 14, 14, icon);
        return UiJournal.Action(key, () => Turn(step));
    }

    /// <summary>始终只有一行。能力增加时把剩余项目放到下一页。</summary>
    private void ShowPage()
    {
        first = selected / columns * columns;
        int count = Mathf.Min(columns, _abilities.Count - first);
        float row = count * 36 - 3;
        bool paged = _abilities.Count > columns;
        foreach (var group in groups) group.Reset();
        for (int i = 0; i < _abilities.Count; i++)
        {
            var kind = ControlledQuickChoice.Classify(_abilities[i]);
            if (kind != ControlledQuickChoice.Group.None) groups[(int)kind - 1].Include(i, i == selected);
        }
        float inner = row + (paged ? 54 : 0);
        float width = Mathf.Max(NameWidth, inner + 148);
        _rootRect.localScale = Vector3.one * Mathf.Min(1, (((RectTransform)transform.parent).rect.width - 144) / width);
        _rootRect.sizeDelta = new Vector2(width, 56);
        UiJournal.Place((RectTransform)_header.transform.parent, (width - NameWidth) / 2, 0, NameWidth, HeaderHeight);
        previous.gameObject.SetActive(paged);
        next.gameObject.SetActive(paged);
        float left = (width - inner) / 2, right = left + inner;
        UiJournal.Place((RectTransform)previous.transform, left, 28, 22, 22);
        UiJournal.Place((RectTransform)next.transform, right - 22, 28, 22, 22);
        float edge = left - 40;
        if (groups[0].Show(_actor, _abilities, selected, edge)) edge -= 33;
        groups[1].Show(_actor, _abilities, selected, edge);
        groups[2].Show(_actor, _abilities, selected, right + 10);
        var caster = _actor.GetExtend();
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (i >= count) { slot.Clear(); continue; }
            int index = first + i;
            var handle = _abilities[index];
            var descriptor = ActiveAbilityService.Describe(caster, handle);
            bool current = index == selected;
            UiJournal.Place((RectTransform)slot.transform, (width - row) / 2 + i * 36, current ? 19 : 23, 33, 33);
            slot.Bind(handle, descriptor, ResolveShortcutLabel(index), current, BuildTooltipSummary(caster, handle, descriptor));
            if (current)
                _header.text = string.Format(HeaderFormatKey.Localize(), index + 1, _abilities.Count, ResolveAbilityName(descriptor));
        }
        SetVisible(true);
    }

    private void Choose(int index)
    {
        if (index >= 0 && index < _abilities.Count) SelectAbility(_abilities[index]);
    }

    private void SelectAbility(ActiveAbilityHandle handle)
    {
        if (_actor != null) ControlledCultivatorSkillControls.SelectAbility(_actor, handle);
    }

    internal static string BuildTooltipSummary(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        ActiveAbilityDescriptor descriptor)
    {
        string relation = ResolveTargetRelation(descriptor.TargetRelation);
        string targetMode = ResolveTargetMode(descriptor.TargetMode);
        float range = ActiveAbilityService.ResolveRange(caster, handle);
        string rangeText = descriptor.TargetRelation == SkillUseTargetRelation.Self
            ? "cultiway_control_ability_range_self".Localize()
            : range > 0f
                ? string.Format("cultiway_control_ability_range_format".Localize(), range)
                : "cultiway_control_ability_range_unlimited".Localize();
        return string.Format(TooltipSummaryKey.Localize(), relation, targetMode, rangeText);
    }

    internal static string BuildTooltipDetail(
        ActiveAbilityDescriptor descriptor,
        ActiveAbilityControlState controlState,
        string shortcut)
    {
        string castHotkey = WorldboxGame.Hotkeys.GetHotkeyText(WorldboxGame.Hotkeys.CastControlledSkill, "R");
        string cycleHotkey = WorldboxGame.Hotkeys.GetHotkeyText(WorldboxGame.Hotkeys.CycleControlledSkill, "E");
        string detail = string.Format(TooltipDetailKey.Localize(), ResolveActivationMode(descriptor.ActivationMode),
            castHotkey, cycleHotkey);
        detail += "\n" + string.Format(
            "cultiway_control_ability_tooltip_status".Localize(),
            ResolveControlState(controlState));
        if (!string.IsNullOrEmpty(shortcut))
        {
            detail += " · " + string.Format(
                "cultiway_control_ability_tooltip_shortcut".Localize(),
                shortcut);
        }
        return detail;
    }

    private static string ResolveShortcutLabel(int index)
    {
        return index switch
        {
            >= 0 and < 9 => (index + 1).ToString(),
            9 => "0",
            _ => string.Empty,
        };
    }

    internal static string ResolveControlState(ActiveAbilityControlState state)
    {
        if (state.IsActive) return "cultiway_control_ability_state_active".Localize();
        return state.BlockReason switch
        {
            ActiveAbilityControlBlockReason.Cooldown => string.Format(
                "cultiway_control_ability_state_cooldown".Localize(),
                Mathf.CeilToInt(state.CooldownRemaining)),
            ActiveAbilityControlBlockReason.InsufficientResource =>
                "cultiway_control_ability_state_resource".Localize(),
            ActiveAbilityControlBlockReason.Unavailable =>
                "cultiway_control_ability_state_unavailable".Localize(),
            _ => "cultiway_control_ability_state_ready".Localize(),
        };
    }

    private static string ResolveAbilityName(ActiveAbilityDescriptor descriptor)
    {
        return string.IsNullOrWhiteSpace(descriptor.Name) ? UnknownAbilityKey.Localize() : descriptor.Name;
    }

    private static string ResolveTargetRelation(SkillUseTargetRelation relation)
    {
        return relation switch
        {
            SkillUseTargetRelation.Friendly => "cultiway_control_ability_relation_friendly".Localize(),
            SkillUseTargetRelation.Self => "cultiway_control_ability_relation_self".Localize(),
            SkillUseTargetRelation.WorldTile => "cultiway_control_ability_relation_world".Localize(),
            _ => "cultiway_control_ability_relation_hostile".Localize(),
        };
    }

    private static string ResolveTargetMode(ActiveAbilityTargetMode mode)
    {
        return mode switch
        {
            ActiveAbilityTargetMode.Self => "cultiway_control_ability_target_self".Localize(),
            ActiveAbilityTargetMode.Object => "cultiway_control_ability_target_object".Localize(),
            ActiveAbilityTargetMode.Point => "cultiway_control_ability_target_point".Localize(),
            ActiveAbilityTargetMode.ObjectOrPoint => "cultiway_control_ability_target_object_or_point".Localize(),
            ActiveAbilityTargetMode.Area => "cultiway_control_ability_target_area".Localize(),
            _ => "cultiway_control_ability_target_none".Localize(),
        };
    }

    internal static string ResolveActivationMode(ActiveAbilityActivationMode mode)
    {
        return mode switch
        {
            ActiveAbilityActivationMode.Sustained => "cultiway_control_ability_activation_sustained".Localize(),
            ActiveAbilityActivationMode.Toggle => "cultiway_control_ability_activation_toggle".Localize(),
            _ => "cultiway_control_ability_activation_instant".Localize(),
        };
    }

    private void ConfigureRootRect()
    {
        if (_rootRect == null) return;
        _rootRect.anchorMin = _rootRect.anchorMax = new Vector2(0.5f, 0f);
        _rootRect.pivot = new Vector2(0.5f, 0f);
        _rootRect.anchoredPosition = new Vector2(0f, FallbackBottom);
        _rootRect.sizeDelta = new Vector2(NameWidth, HeaderHeight + UiTheme.Current.Metrics.ControlLarge);
    }

    private void OnDisable() => Hide();

    private void Hide()
    {
        _actor = null;
        weapon = null;
        links.Clear();
        _abilities.Clear();
        if (_visible) foreach (var slot in _slots) slot.Clear();
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        if (_visible == visible && _canvasGroup != null && _canvasGroup.alpha == (visible ? 1f : 0f)) return;
        _visible = visible;
        if (_canvasGroup == null) return;
        _canvasGroup.alpha = visible ? 1f : 0f;
        _canvasGroup.interactable = visible;
        _canvasGroup.blocksRaycasts = visible;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }
}

/// <summary>能力带中的固定尺寸图标槽。</summary>
internal sealed class ControlledActiveAbilitySlot : MonoBehaviour
{
    private ActiveAbilityDescriptor descriptor;
    private string summary, shortcut;
    private float cooldownStart;
    private int seconds;
    private ActiveAbilityControlState last;
    private bool dirty;
    private Image link;

    private ActiveAbilityHandle _handle;
    private Action<ActiveAbilityHandle> _select;
    private Button _button;
    private Image _icon;
    private Image _cooldownOverlay;
    private Text _cooldownText;
    private Image _activeMarker;
    private Text _resourceMarker;
    private Text _shortcutLabel;
    private Sprite _displayedIcon;
    private string _tooltipTitle;
    private string _tooltipSummary;
    private string _tooltipDetail;
    private bool _initialized;
    private bool _selected;

    internal static ControlledActiveAbilitySlot CreateTemplate(Transform parent)
    {
        GameObject root = new("AbilitySlotTemplate", typeof(RectTransform), typeof(Image), typeof(Button),
            typeof(TipButton), typeof(ControlledActiveAbilitySlot));
        root.transform.SetParent(parent, false);
        RectTransform rootRect = root.GetComponent<RectTransform>();
        UiMetrics metrics = UiTheme.Current.Metrics;
        float size = metrics.ControlLarge;
        rootRect.sizeDelta = new Vector2(size, size);

        Image background = root.GetComponent<Image>();
        UiJournal.Slice(background, UiInk.Pine);
        Button button = root.GetComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        GameObject iconObject = new("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(root.transform, false);
        Image icon = iconObject.GetComponent<Image>();
        UiLayout.Stretch(icon.rectTransform, UiTheme.Current.Metrics.SpacingSm,
            UiTheme.Current.Metrics.SpacingSm, UiTheme.Current.Metrics.SpacingSm,
            UiTheme.Current.Metrics.SpacingSm);
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        GameObject cooldownOverlayObject = new("CooldownOverlay", typeof(RectTransform), typeof(Image));
        cooldownOverlayObject.transform.SetParent(root.transform, false);
        Image cooldownOverlay = cooldownOverlayObject.GetComponent<Image>();
        UiLayout.Stretch(cooldownOverlay.rectTransform, metrics.SpacingXs, metrics.SpacingXs,
            metrics.SpacingXs, metrics.SpacingXs);
        UiPaperArt.Bind(cooldownOverlay, UiInk.Pine);
        cooldownOverlay.type = Image.Type.Filled;
        cooldownOverlay.fillMethod = Image.FillMethod.Radial360;
        cooldownOverlay.color = new Color(0f, 0f, 0f, 0.58f);
        cooldownOverlay.raycastTarget = false;
        cooldownOverlayObject.SetActive(false);

        Text cooldownText = CreateOverlayText(root.transform, "CooldownText", 9, TextAnchor.MiddleCenter);
        UiLayout.Stretch(cooldownText.rectTransform);
        cooldownText.gameObject.SetActive(false);

        GameObject activeMarkerObject = new("ActiveMarker", typeof(RectTransform), typeof(Image));
        activeMarkerObject.transform.SetParent(root.transform, false);
        Image activeMarker = activeMarkerObject.GetComponent<Image>();
        RectTransform activeMarkerRect = activeMarker.rectTransform;
        activeMarkerRect.anchorMin = activeMarkerRect.anchorMax = Vector2.one;
        activeMarkerRect.pivot = Vector2.one;
        activeMarkerRect.anchoredPosition = new Vector2(-1f, -1f);
        activeMarkerRect.sizeDelta = new Vector2(9f, 9f);
        UiResources.SetImage(activeMarker, UiIcons.ToggleOn);
        activeMarker.color = UiTheme.Current.Palette.Success;
        activeMarker.raycastTarget = false;
        activeMarkerObject.SetActive(false);

        Text resourceMarker = CreateOverlayText(root.transform, "ResourceMarker", 10, TextAnchor.MiddleCenter);
        RectTransform resourceMarkerRect = resourceMarker.rectTransform;
        resourceMarkerRect.anchorMin = resourceMarkerRect.anchorMax = Vector2.one;
        resourceMarkerRect.pivot = Vector2.one;
        resourceMarkerRect.anchoredPosition = new Vector2(-1f, -1f);
        resourceMarkerRect.sizeDelta = new Vector2(9f, 9f);
        resourceMarker.text = "!";
        resourceMarker.color = UiTheme.Current.Palette.Error;
        resourceMarker.gameObject.SetActive(false);

        Text shortcutLabel = CreateOverlayText(root.transform, "Shortcut", 9, TextAnchor.MiddleCenter);
        RectTransform shortcutRect = shortcutLabel.rectTransform;
        shortcutRect.anchorMin = shortcutRect.anchorMax = Vector2.zero;
        shortcutRect.pivot = Vector2.zero;
        shortcutRect.anchoredPosition = new Vector2(0, -2f);
        shortcutRect.sizeDelta = new Vector2(12f, 14f);
        shortcutLabel.color = UiJournal.Style.Gold;
        Outline shortcutOutline = shortcutLabel.gameObject.AddComponent<Outline>();
        shortcutOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shortcutOutline.effectDistance = new Vector2(1f, -1f);

        return root.GetComponent<ControlledActiveAbilitySlot>();
    }

    private static Text CreateOverlayText(
        Transform parent,
        string name,
        int fontSize,
        TextAnchor alignment)
    {
        GameObject textObject = new(name, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        Text text = textObject.GetComponent<Text>();
        text.font = UiTheme.Current.Font;
        text.fontSize = fontSize;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.color = UiTheme.Current.Palette.PrimaryText;
        text.raycastTarget = false;
        return text;
    }

    internal void Initialize(Action<ActiveAbilityHandle> select)
    {
        _select = select;
        if (_initialized) return;
        _button = GetComponent<Button>();
        // 追击沿用金色包角，亮玉底与当前选中的金角区分开。
        link = UiJournal.Art(transform, "Link", -1, -1, 35, 35, UiResources.SampleSelected);
        link.transform.SetSiblingIndex(0);
        link.gameObject.SetActive(false);
        _icon = transform.Find("Icon").GetComponent<Image>();
        _cooldownOverlay = transform.Find("CooldownOverlay").GetComponent<Image>();
        _cooldownText = transform.Find("CooldownText").GetComponent<Text>();
        _activeMarker = transform.Find("ActiveMarker").GetComponent<Image>();
        _resourceMarker = transform.Find("ResourceMarker").GetComponent<Text>();
        _shortcutLabel = transform.Find("Shortcut").GetComponent<Text>();
        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(Select);
        _initialized = true;
    }

    /// <summary>翻页、换招或文字变化时才重绑提示和图标。</summary>
    internal void Bind(ActiveAbilityHandle handle, ActiveAbilityDescriptor data, string key, bool selected, string info)
    {
        bool changed = _handle != handle || !gameObject.activeSelf;
        if (changed) cooldownStart = 0;
        dirty |= changed || descriptor.Name != data.Name || descriptor.ActivationMode != data.ActivationMode ||
                 summary != info || shortcut != key || Tooltip.isShowingFor(gameObject);
        _handle = handle;
        descriptor = data;
        summary = info;
        shortcut = key;
        gameObject.SetActive(true);
        Sprite icon = data.Icon ?? LoadFallbackIcon();
        if (_displayedIcon != icon) _icon.sprite = _displayedIcon = icon;
        if (changed || _selected != selected)
        {
            _selected = selected;
            UiJournal.Slice((Image)_button.targetGraphic, selected ? UiInk.Red : UiInk.Pine);
        }
    }

    /// <summary>当前页的冷却按真实剩余时间收回，状态或倒数秒数变化时才更换文字。</summary>
    internal void Refresh(ActorExtend caster, bool available)
    {
        var controlState = ActiveAbilityService.ResolveControlState(caster, _handle);
        bool linked = available && controlState.CanUse;
        if (linked != link.gameObject.activeSelf) link.gameObject.SetActive(linked);
        if (linked)
            link.color = Color.Lerp(UiJournal.Style.Jade, new Color(.25f, 1.4f, 1.5f), Mathf.PingPong(Time.unscaledTime * 5, 1));
        int remaining = Mathf.CeilToInt(controlState.CooldownRemaining);
        cooldownStart = Mathf.Max(cooldownStart, controlState.CooldownRemaining);
        if (cooldownStart > 0) _cooldownOverlay.fillAmount = controlState.CooldownRemaining / cooldownStart;
        if (remaining <= 0) cooldownStart = 0;
        if (!dirty && remaining == seconds && last.BlockReason == controlState.BlockReason &&
            last.IsActive == controlState.IsActive) return;
        last = controlState;
        seconds = remaining;
        dirty = false;
        string tooltipSummary = summary;
        string tooltipDetail = ControlledActiveAbilityBar.BuildTooltipDetail(descriptor, controlState, shortcut);
        bool cooldown = !controlState.IsActive &&
                        controlState.BlockReason == ActiveAbilityControlBlockReason.Cooldown &&
                        controlState.CooldownRemaining > 0f;
        bool resourceMissing = !controlState.IsActive &&
                               controlState.BlockReason == ActiveAbilityControlBlockReason.InsufficientResource;
        bool unavailable = !controlState.IsActive &&
                           controlState.BlockReason == ActiveAbilityControlBlockReason.Unavailable;
        _icon.color = resourceMissing || unavailable
            ? UiTheme.Current.Palette.Disabled
            : UiTheme.Current.Palette.PrimaryText;
        _cooldownOverlay.gameObject.SetActive(cooldown);
        _cooldownText.gameObject.SetActive(cooldown);
        if (cooldown) _cooldownText.text = Mathf.CeilToInt(controlState.CooldownRemaining).ToString();
        _activeMarker.gameObject.SetActive(controlState.IsActive);
        _resourceMarker.gameObject.SetActive(resourceMissing);
        _shortcutLabel.text = shortcut;
        _shortcutLabel.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));

        string title = string.IsNullOrWhiteSpace(descriptor.Name)
            ? "cultiway_control_ability_unknown".Localize()
            : descriptor.Name;
        if (_tooltipTitle != title || _tooltipSummary != tooltipSummary || _tooltipDetail != tooltipDetail)
        {
            _tooltipTitle = title;
            _tooltipSummary = tooltipSummary;
            _tooltipDetail = tooltipDetail;
            UiTooltip.Set(gameObject, title, tooltipSummary, tooltipDetail);
            if (Tooltip.isShowingFor(gameObject) &&
                Tooltip.findActive(tip => tip.asset == WorldboxGame.Tooltips.RawTip) is { } visible)
            {
                visible.data.tip_name = title;
                visible.data.tip_description = tooltipSummary;
                visible.data.tip_description_2 = tooltipDetail;
                visible.showTooltip(gameObject, WorldboxGame.Tooltips.RawTip.id);
            }
        }

    }

    internal void Clear()
    {
        if (!gameObject.activeSelf) return;
        _handle = default;
        descriptor = default;
        gameObject.SetActive(false);
    }

    private void Select()
    {
        _select?.Invoke(_handle);
    }

    private static Sprite LoadFallbackIcon()
    {
        return SpriteTextureLoader.getSprite("ui/icons/iconDamage")
               ?? SpriteTextureLoader.getSprite("ui/icons/iconMana");
    }
}
