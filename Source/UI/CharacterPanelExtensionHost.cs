using System.Collections.Generic;
using Cultiway.Utils.Extension;
using Cultiway.Core;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>附体时将角色和对手放在战场上沿。复用人物志图件与原有资源登记。</summary>
internal sealed class CharacterPanelExtensionHost : MonoBehaviour
{
    private RectTransform root;
    private Transform original;
    private RectTransform hints;
    private Vector2 hintsPosition;
    private Canvas canvas;
    private static CharacterPanelExtensionHost instance;
    private Button bag;
    internal static bool HasOpponent => instance != null && instance.opponent?.Active == true;

    /// <summary>操作帮助和人物状态上的点击不传回战场。</summary>
    internal static bool ConsumesPointerInput()
    {
        if (instance == null || instance.controlled == null || instance.root == null) return false;
        var camera = instance.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : instance.canvas.worldCamera;
        if (instance.bag.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)instance.bag.transform, Input.mousePosition, camera)) return true;
        return instance.player.Contains(camera) || instance.opponent.Contains(camera) ||
               RectTransformUtility.RectangleContainsScreenPoint((RectTransform)instance.help.transform, Input.mousePosition, camera);
    }
    private bool showOriginal, showHints;
    private Button help;
    private Fighter player, opponent;
    private Actor controlled;
    private float nextRead;

    /// <summary>把隐藏的原版操作说明放回问号键，指令选取期间由指令窗口管理。</summary>
    private void Build(Transform inner)
    {
        original = inner.Find("Character Panel");
        hints = (RectTransform)inner.Find("Right");
        instance = this;
        canvas = inner.GetComponentInParent<Canvas>();
        root = new GameObject("BattleHud", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(inner, false);
        UiInkVolume.AttachHud(root);
        // 原版 Inner 仅是底部锚线，高度为零。上沿位置由实际画布给出。
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.right;
        root.pivot = new Vector2(.5f, 0);
        root.anchoredPosition = Vector2.zero;
        player = new Fighter(root, false);
        opponent = new Fighter(root, true);
        var key = Art(root, "ControlHelp", 0, 0, 24, 24, UiInk.Pine);
        key.rectTransform.anchorMax = key.rectTransform.anchorMin = Vector2.right;
        key.rectTransform.anchoredPosition = new Vector2(-21, 19);
        help = Action(key, () => hints.gameObject.SetActive(!hints.gameObject.activeSelf));
        Label(key.transform, "Help", 0, 0, 24, 24, 13, Style.Gold, TextAnchor.MiddleCenter).text = "?";
        var pocket = Art(root, "Inventory", 0, 0, 25, 25, UiInk.Pine);
        pocket.rectTransform.anchorMin = pocket.rectTransform.anchorMax = Vector2.zero;
        pocket.rectTransform.anchoredPosition = new Vector2(52, 23);
        Art(pocket.transform, "Bag", 4, 4, 17, 17, "ui/icons/iconFavoriteItems");
        bag = Action(pocket, () => WindowNewCreatureInfo.ShowControlledInventory(controlled));
        UiTooltip.Set(bag.gameObject, "Cultiway.Hud.Bag".Localize(), "Cultiway.Hud.BagHint".Localize());
        root.gameObject.SetActive(false);
    }

    /// <summary>血条随游戏帧更新，境界、资源和状态按较短间隔读取。</summary>
    private void LateUpdate()
    {
        var actor = ControllableUnit.isControllingUnit() ? ControllableUnit.getControllableUnit() : null;
        var inner = PossessionUI.instance?.transform.Find("Inner");
        if (actor == null || actor.isRekt() || !actor.isAlive() || inner == null || !inner.gameObject.activeInHierarchy)
        {
            Release();
            return;
        }
        if (root == null || root.parent != inner)
        {
            Release();
            if (root != null) Destroy(root.gameObject);
            Build(inner);
        }
        if (controlled == null)
        {
            showOriginal = original.gameObject.activeSelf;
            showHints = hints.gameObject.activeSelf;
            hintsPosition = hints.anchoredPosition;
            hints.anchoredPosition = hintsPosition + Vector2.up * 28;
            original.gameObject.SetActive(false);
            hints.gameObject.SetActive(false);
            root.gameObject.SetActive(true);
        }
        root.sizeDelta = new Vector2(0, ((RectTransform)canvas.rootCanvas.transform).rect.height);
        bool read = controlled != actor || Time.unscaledTime >= nextRead;
        if (read) nextRead = Time.unscaledTime + .1f;
        controlled = actor;
        bool free = !ControlledPossessionInputGate.BlocksPossessionActions && !ScrollWindow.isWindowActive();
        help.gameObject.SetActive(free);
        bag.gameObject.SetActive(free && ControllableUnit.count() == 1);
        var target = ControlledSkillTargetSelection.Focus ?? actor.attack_target as Actor;
        if (target == actor || target == null || target.isRekt() || !target.isAlive()) target = null;
        float scale = Mathf.Min(1, root.rect.width / 625f);
        player.Show(actor, read, scale);
        opponent.Show(target, read, scale);
    }

    /// <summary>恢复接管前的原版面板，并释放人物、状态和提示引用。</summary>
    private void Release()
    {
        if (controlled == null) return;
        controlled = null;
        if (root == null) return;
        player.Clear();
        opponent.Clear();
        root.gameObject.SetActive(false);
        if (original != null) original.gameObject.SetActive(showOriginal);
        if (hints != null)
        {
            hints.anchoredPosition = hintsPosition;
            hints.gameObject.SetActive(showHints);
        }
    }

    private void OnDisable() => Release();

    /// <summary>本人和目标共用肖像、生命、护盾和状态，资源扩展只向本人展示。</summary>
    private sealed class Fighter
    {
        private readonly bool enemy;
        private readonly RectTransform panel;
        private readonly Image portrait;
        private readonly Text name, realm, shield;
        private readonly Gauge health;
        private readonly List<Gauge> resources = new();
        private readonly PossessionStatusEffectsUi statuses;
        private Actor subject;
        internal bool Active => subject != null;
        private float nextIdentity;
        private int lastShield;

        internal Fighter(Transform parent, bool enemy)
        {
            this.enemy = enemy;
            panel = Art(parent, enemy ? "Opponent" : "Possessed", 0, 0, 204, 56, UiInk.Pine).rectTransform;
            panel.pivot = panel.anchorMin = panel.anchorMax = new Vector2(enemy ? .5f : 0, 1);
            panel.anchoredPosition = new Vector2(enemy ? 0 : 9, -12);
            Art(panel, "Seat", 5, 5, 45, 45, UiInk.Inset);
            portrait = Block(panel, "Portrait", 11, 9, 32, 36, Color.white);
            portrait.preserveAspect = true;
            name = Label(panel, "Name", 53, 3, 93, 17, 11, enemy ? Style.Health : Style.Gold);
            realm = Label(panel, "Realm", 145, 4, 51, 15, 9, Style.Jade, TextAnchor.MiddleRight);
            health = new Gauge(panel, 52, 20, 144);
            shield = Label(panel, "Shield", 6, 35, 44, 15, 9, Style.Mana, TextAnchor.MiddleCenter);
            OutlineText(shield);
            statuses = new PossessionStatusEffectsUi(panel);
            panel.gameObject.SetActive(false);
        }

        internal bool Contains(Camera camera) => subject != null &&
            (RectTransformUtility.RectangleContainsScreenPoint(panel, Input.mousePosition, camera) || statuses.Contains(camera));

        internal void Show(Actor actor, bool refresh, float scale)
        {
            if (actor == null) { Clear(); return; }
            panel.localScale = Vector3.one * scale;
            if (actor != subject)
            {
                subject = actor;
                panel.gameObject.SetActive(true);
                nextIdentity = 0;
                refresh = true;
            }
            health.Set(actor.getHealth(), actor.getMaxHealth(), Style.Health);
            if (!refresh) return;
            if (Time.unscaledTime >= nextIdentity)
            {
                nextIdentity = Time.unscaledTime + 1;
                name.text = actor.getName();
                realm.text = CharacterPanelExtensions.Realm(actor);
                portrait.sprite = ActorPortraitStage.Frame(actor) ?? actor.asset.getSpriteIcon();
                portrait.raycastTarget = true;
                UiTooltip.Set(portrait.gameObject, name.text, actor.kingdom?.name,
                    string.Format("Cultiway.Hud.Identity".Localize(), actor.getAge(), actor.level, actor.data.kills));
            }
            int remaining = Mathf.CeilToInt(CharacterPanelExtensions.Shield(actor));
            if (remaining != lastShield)
            {
                lastShield = remaining;
                shield.text = remaining > 0 ? $"+{remaining}" : "";
            }
            int count = enemy ? 0 : ReadResources(actor);
            float height = Mathf.Max(53, 42 + 15 * count);
            panel.sizeDelta = new Vector2(204, height);
            if (enemy || count == 0) health.Place(52, 25);
            else health.Place(52, 19);
            statuses.Show(actor, height);
        }

        /// <summary>按登记顺序紧凑排放，兼修时为每种可见资源保留独立读数。</summary>
        private int ReadResources(Actor actor)
        {
            int index = 0;
            foreach (var registration in CharacterPanelExtensions.RegisteredEntries)
            {
                if (!registration.IsVisible(actor)) continue;
                if (index == resources.Count) resources.Add(new Gauge(panel, 52, 35 + index * 15, 144));
                resources[index++].Read(registration, actor);
            }
            for (int i = index; i < resources.Count; i++) resources[i].Hide();
            return index;
        }

        internal void Clear()
        {
            if (subject == null) return;
            subject = null;
            portrait.sprite = null;
            statuses.Clear();
            panel.gameObject.SetActive(false);
        }
    }

    /// <summary>共用卷册两端有玉扣的槽，按实际余量裁切中间液面。</summary>
    private sealed class Gauge
    {
        private readonly Image track, fill, icon;
        private readonly Text amount;
        private string iconPath, detail, title;
        private int current = -1, maximum = -1;

        internal Gauge(Transform parent, float x, float y, float width)
        {
            track = Art(parent, "Channel", x, y, width, 15, UiInk.Folder + "meter");
            fill = Art(track.transform, "Liquid", 2, 2, width - 4, 11, UiInk.Folder + "fill");
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            icon = Block(track.transform, "Source", -3, 0, 15, 15, Color.white);
            icon.enabled = false;
            amount = Label(track.transform, "Amount", 12, 0, width - 24, 15, 9, Style.Ivory, TextAnchor.MiddleCenter);
            OutlineText(amount);
        }

        internal void Place(float x, float y) => UiJournal.Place(track.rectTransform, x, y, 144, 15);
        internal void Hide() => track.gameObject.SetActive(false);

        internal void Set(float value, float max, Color color)
        {
            fill.fillAmount = max > 0 ? Mathf.Clamp01(value / max) : 0;
            fill.color = color;
            int now = Mathf.CeilToInt(value), limit = Mathf.CeilToInt(max);
            if (now == current && limit == maximum) return;
            current = now;
            maximum = limit;
            amount.text = max > 0 ? $"{now} / {limit}" : now.ToString();
        }

        internal void Read(CharacterPanelRegistration entry, Actor actor)
        {
            track.gameObject.SetActive(true);
            if (entry.Kind == CharacterPanelEntryKind.IconValue)
            {
                var value = entry.ReadIconValue(actor);
                amount.text = value.Text;
                amount.color = value.TextColor ?? Style.Ivory;
                current = maximum = -1;
                fill.fillAmount = 0;
                Bind(value.IconPath, value.TooltipTitle, value.TooltipDescription, value.TooltipDetail);
                return;
            }
            var state = entry.ReadProgressBar(actor);
            amount.color = Style.Ivory;
            Set(state.Value, state.Max, state.FillColor ?? Style.Energy);
            Bind(state.IconPath, state.TooltipTitle, state.TooltipDescription, state.TooltipDetail);
        }

        private void Bind(string path, string label, string description, string text)
        {
            if (iconPath != path)
            {
                iconPath = path;
                icon.sprite = string.IsNullOrEmpty(path) ? null : UiResources.GetSprite(path);
                icon.enabled = icon.sprite != null;
            }
            if (title == label && detail == text) return;
            title = label;
            detail = text;
            track.raycastTarget = true;
            UiTooltip.Set(track.gameObject, label, description, text);
        }
    }

    /// <summary>明亮液面与人物帧上保留一像素暗边。</summary>
    private static void OutlineText(Text text)
    {
        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = Style.Dusk;
        outline.effectDistance = new Vector2(1, -1);
    }
}
