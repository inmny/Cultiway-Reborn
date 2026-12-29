using System.Collections.Generic;
using Cultiway.Utils.Extension;
using Cultiway.Content.Crafting;
using Cultiway.Content.Systems.Render;
using Cultiway.Content.YaoBeasts;
using Cultiway.Content.Visuals.Nature;
using Friflo.Engine.ECS;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>独立的原版人物展示区，只在可见时推进光点与随身法宝，不改动地图单位。</summary>
internal sealed partial class ActorPortraitStage : MonoBehaviour
{
    /// <summary>月下山谷站台在展示区内的位置。</summary>
    private const float FootLevel = .746f;
    /// <summary>原版身体与真实结契的灵兽。两者都只在展示区内加载。</summary>
    private UnitAvatarLoader avatar, pet;
    private Actor owner, companion;
    private bool compact;
    private Image petSpot;
    /// <summary>与地图共用形体和颜料，前后两层夹住本人。</summary>
    private readonly RealmDisplayRenderSystem.Portrait realm = new();
    private RawImage behind, above;
    private float nextFrame;
    /// <summary>直接重开到某一章时，也要先绑定实际装备。</summary>
    internal bool EquipmentBound { get; private set; }
    private RawImage specimen;
    private Actor plant;
    private int plantState;
    private Text nameplate;
    private Image inscription, shadow;
    private RectTransform holder;
    private readonly Image[] stars = new Image[18];
    private readonly Image[] treasures = new Image[CreatureInfoPages.ActorProfile.MaxArtifacts];
    private float width, height;
    private int count;

    /// <summary>背景与人物、持物、器物分层，所有子图裁在同一展示区域内。</summary>
    internal void Setup()
    {
        var frame = (RectTransform)transform;
        width = frame.rect.width;
        height = frame.rect.height;
        frame.gameObject.AddComponent<RectMask2D>();
        shadow = UiJournal.Art(frame, "FootShadow", width / 2 - 36, height * FootLevel - 6, 72, 14, UiResources.Shadow);
        CreateMotes(frame, stars);
        holder = UiJournal.Block(frame, "Portrait", 0, 0, width, height, Color.clear).rectTransform;
        behind = Layer("RealmBack");
        above = Layer("RealmFront");
        petSpot = UiJournal.Block(holder, "Companion", width / 2 + 32, height * FootLevel - 53, 65, 60, Color.clear);
        UiJournal.Action(petSpot, VisitCompanion);
        SetupAttendants(frame);
        petSpot.gameObject.SetActive(false);
        for (int i = 0; i < treasures.Length; i++)
        {
            var icon = UiJournal.Block(frame, "Equipped", 0, 0, 52, 52, Color.white);
            icon.preserveAspect = true;
            icon.gameObject.AddComponent<Button>().targetGraphic = icon;
            icon.raycastTarget = true;
            treasures[i] = icon;
        }
        inscription = UiJournal.Art(frame, "Inscription", 0, height - 37, width, 29, UiResources.Inscription);
        float inset = inscription.sprite.border.x / inscription.pixelsPerUnit;
        nameplate = UiJournal.Label(frame, "ActorName", inset, height - 36, width - 2 * inset, 27,
            UiJournalStyle.Body, UiJournal.Style.Ivory, TextAnchor.MiddleCenter);
        nameplate.color = UiJournal.Style.Ivory;
    }

    /// <summary>用原版肖像的着色与动画容器读取本人整身帧，暂停世界时同样有效。</summary>
    internal static Sprite Frame(Actor actor)
    {
        if (actor.asset == Content.Actors.Plant && PlantHarvest.Form(actor) is { Valid: true } form)
            return NaturalPictures.Icon(form, NaturalView.Whole);
        if (CarrierFrame?.Invoke(actor, null, 0) is { } body) return body;
        if (actor.kingdom == null || actor.asset.has_override_sprite || actor.asset.is_boat) return null;
        var data = new ActorAvatarData();
        data.setData(actor);
        return Frame(data);
    }

    /// <summary>当前小人和历史人物都由相同的原版容器染色。</summary>
    internal static Sprite Frame(ActorAvatarData data)
    {
        var animation = DynamicActorSpriteCreatorUI.getContainerForUI(data.asset, data.is_adult,
            data.getTextureAsset(), data.mutation_skin_asset, data.is_egg, data.egg_asset);
        return animation?.walking?.frames is { Length: > 0 } frames ? data.getColoredSprite(frames[0], animation) : null;
    }

    /// <summary>原版肖像组件负责肤色、武器、逐帧挂点和状态图层。</summary>
    internal void Bind(Actor actor)
    {
        nameplate.text = actor.getName();
        if (actor.asset == Content.Actors.Plant && PlantHarvest.Form(actor).Valid)
        {
            plant = actor;
            if (actor.getName() == actor.asset.getLocalizedName()) nameplate.text = PlantHarvest.Form(actor).Name;
            var node = new GameObject("Specimen", typeof(RectTransform), typeof(RawImage));
            node.transform.SetParent(holder, false);
            specimen = node.GetComponent<RawImage>();
            var examine = node.AddComponent<Button>();
            examine.targetGraphic = specimen;
            examine.onClick.AddListener(() =>
            {
                if (plant != null && !plant.isRekt()) WindowNewCreatureInfo.Inspection.ShowBody(plant);
            });
            specimen.rectTransform.sizeDelta = Vector2.one * Mathf.Min(width, height - 39);
            specimen.rectTransform.anchoredPosition = Vector2.up * 17;
            specimen.texture = NaturalPictures.Texture(144);
            plantState = 0;
            DrawPlant();
            SetCompact(compact);
            return;
        }
        owner = actor;
        if (CarrierFrame?.Invoke(actor, null, 0) is { } body)
        {
            carrier.sprite = body;
            carrier.enabled = true;
            carrier.gameObject.SetActive(true);
            SetCompact(compact);
            return;
        }
        avatar = LoadAvatar(actor, holder, 2.75f);
        var rect = (RectTransform)avatar.transform;
        rect.anchoredPosition = new Vector2(0, height * (.5f - FootLevel) + rect.rect.height * .5f * rect.localScale.y);
        rect.SetSiblingIndex(behind.transform.GetSiblingIndex() + 1);
        SetCompact(compact);
    }

    /// <summary>使用原版加载器读取发色、服装、武器挂点和状态。图像不抢占法宝与灵兽的点击。</summary>
    private static UnitAvatarLoader LoadAvatar(Actor unit, RectTransform parent, float size)
    {
        var loader = Instantiate(Resources.Load<UnitAvatarLoader>(UiResources.UnitAvatar), parent, false);
        loader.avatarSize = size;
        loader.load(unit);
        foreach (Graphic graphic in loader.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        return loader;
    }

    /// <summary>切换布局时共用同一套在场人物和画布。</summary>
    internal void SetCompact(bool value)
    {
        compact = value;
        UiJournal.Place(nextAttendant.Button.image.rectTransform, value ? 170 : 13, value ? 6 : height * FootLevel + 3, 65, 22);
        UiJournal.Place(holder, value ? 30 - width / 2 : 0, value ? 34 - height / 2 : 0, width, height);
        holder.localScale = Vector3.one * (value ? .245f : 1);
        foreach (var star in stars) star.enabled = !value;
        shadow.enabled = !value && plant == null;
        UiJournal.Place(inscription.rectTransform, value ? 61 : 0, value ? 34 : height - 37,
            value ? 98 : width, value ? 23 : 29);
        UiJournal.Place(nameplate.rectTransform, value ? 66 : 12, value ? 34 : height - 36,
            value ? 88 : width - 24, value ? 23 : 27);
    }

    /// <summary>境界气象与原版人物共用脚点，单独显示，不借地图相机。</summary>
    private RawImage Layer(string label)
    {
        var layer = new GameObject(label, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        layer.transform.SetParent(holder, false);
        UiJournal.Place(layer.rectTransform, 0, 0, width, height);
        layer.raycastTarget = false;
        layer.enabled = false;
        return layer;
    }

    /// <summary>只取本人当前的境界和契约，普通生物没有额外画层。</summary>
    private void RefreshAppearance()
    {
        if (owner == null || owner.isRekt()) return;
        RefreshAttendants();
        bool paint = realm.Bind(owner.GetExtend());
        if (!paint) realm.Clear();
        behind.texture = realm.Behind;
        above.texture = realm.Above;
        behind.enabled = above.enabled = paint;
        nextFrame = 0;
        var animal = SpiritBond.IsKeeper(owner) ? SpiritBond.Other(owner) : null;
        if (companion == animal) return;
        ClearCompanion();
        if (animal == null) return;
        companion = animal;
        petSpot.gameObject.SetActive(true);
        pet = LoadAvatar(animal, petSpot.rectTransform, 1.6f);
        var rect = (RectTransform)pet.transform;
        rect.anchoredPosition = Vector2.up * (rect.rect.height * .5f * rect.localScale.y - 24);
        UiTooltip.Set(petSpot.gameObject, "Cultiway.Profile.SpiritCompanion", animal.getName());
        petSpot.GetComponent<TipButton>().showOnClick = false;
    }

    /// <summary>沿原有阅读历史进入灵兽人物志，点击时复核契约。</summary>
    private void VisitCompanion()
    {
        if (owner != null && !owner.isRekt() && companion != null && SpiritBond.Other(owner) == companion)
            WindowNewCreatureInfo.Visit(companion);
    }

    private void ClearCompanion()
    {
        if (pet != null)
        {
            pet.gameObject.SetActive(false);
            Destroy(pet.gameObject);
            pet = null;
        }
        companion = null;
        UiTooltip.Clear(petSpot.gameObject);
        petSpot.gameObject.SetActive(false);
    }

    /// <summary>仅展示已有器物。切回总览时刷新，原版肖像保留动画进度。</summary>
    internal void SetArtifacts(Actor owner, IReadOnlyList<(Entity Item, Sprite Icon)> icons)
    {
        RefreshAppearance();
        EquipmentBound = true;
        count = Mathf.Min(icons.Count, treasures.Length);
        if (plant == null)
        {
            // 移动器物使用机身的名字，隐藏承载它的原版物种。
            string label = carrier.gameObject.activeSelf ? owner.getName() : owner.asset.getLocalizedName();
            nameplate.text = count == 0 ? label : string.Format(
                "Cultiway.Profile.Worn".Localize(), string.Join(" · ", Names()));
        }
        IEnumerable<string> Names()
        {
            for (int i = 0; i < count; i++) yield return CreatureInfoPages.InventoryPage.Name(icons[i].Item);
        }
        for (int i = 0; i < treasures.Length; i++)
        {
            var button = treasures[i].GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            treasures[i].gameObject.SetActive(i < count);
            treasures[i].sprite = i < count ? icons[i].Icon : null;
            if (i >= count) continue;
            var item = icons[i].Item;
            button.onClick.AddListener(() => WindowNewCreatureInfo.Inspection.ShowItem(item, owner));
        }
    }

    /// <summary>原版加载器持有单位强引用，关闭时连同其临时动画池一起释放。</summary>
    internal void Clear()
    {
        owner = null;
        EquipmentBound = false;
        ClearCompanion();
        ClearAttendants();
        behind.enabled = above.enabled = false;
        behind.texture = above.texture = null;
        realm.Clear();
        if (specimen != null)
        {
            Destroy(specimen.texture);
            Destroy(specimen.gameObject);
            specimen = null;
            plant = null;
        }
        if (avatar != null)
        {
            avatar.gameObject.SetActive(false);
            Destroy(avatar.gameObject);
            avatar = null;
        }
        count = 0;
        foreach (var icon in treasures)
        {
            icon.GetComponent<Button>().onClick.RemoveAllListeners();
            icon.gameObject.SetActive(false);
            icon.sprite = null;
        }
        nameplate.text = "";
    }

    /// <summary>成长、分化和剪叶后刷新本人。叶形与地图取同一构造。</summary>
    private void DrawPlant()
    {
        if (plant == null || plant.isRekt() || specimen == null) return;
        var form = PlantHarvest.Form(plant);
        int stage = PlantHarvest.GrowthFrame(plant);
        bool cut = stage == 7 && !PlantHarvest.SideAvailable(plant);
        int state = form.Code | stage << 27 | (cut ? 1 << 30 : 0);
        if (plantState == state) return;
        plantState = state;
        new NaturalModel(form, NaturalView.Whole, false, stage, cut).Paint((Texture2D)specimen.texture, 0, false);
    }

    /// <summary>窗口使用真实时间，暂停世界也能观察；不在每帧重新取装备。</summary>
    private void Update()
    {
        if (plant != null) DrawPlant();
        float time = Time.unscaledTime;
        DrawAttendants(time);
        if (behind.enabled && time >= nextFrame)
        {
            nextFrame = time + 1f / 24;
            const float unit = 42f;
            realm.Draw(time % 4096, new Rect(-width * .5f / unit, -height * (1 - FootLevel) / unit,
                width / unit, height / unit));
        }
        if (compact)
        {
            for (int i = 0; i < count; i++)
            {
                var rect = treasures[i].rectTransform;
                rect.anchoredPosition = new Vector2(175 + i * 27, -46);
                rect.localScale = Vector3.one * .55f;
            }
            return;
        }

        Drift(stars, time, width, height);
        FloatEquipment(treasures, count, time, width, height, holder, companion != null, attendants.Count > 0);
    }

    private void OnDestroy() => realm.Clear();

    internal static void CreateMotes(RectTransform frame, Image[] stars)
    {
        for (int i = 0; i < stars.Length; i++)
            stars[i] = UiJournal.Block(frame, "Firefly", 0, 0, i % 3 == 0 ? 2 : 1, 1, UiJournal.Style.Gold);
    }

    internal static void Drift(Image[] stars, float time, float width, float height)
    {
        for (int i = 0; i < stars.Length; i++)
        {
            float phase = Mathf.Repeat(i * .618f + time * (.07f + i % 4 * .016f), 1);
            stars[i].rectTransform.anchoredPosition = new Vector2(
                Mathf.Round(13 + (i * 47) % (int)(width - 26) + 6 * Mathf.Sin(phase * 6 + i)),
                -Mathf.Round(height * (.81f - phase * .55f)));
            Color tint = i % 3 == 2 ? UiJournal.Style.Jade : UiJournal.Style.Gold;
            tint.a = Mathf.Sin(phase * Mathf.PI);
            stars[i].color = tint;
        }
    }

    /// <summary>在面部高度从背后经过，在衣摆高度转到近处。只在交界时调换图层。</summary>
    internal static void FloatEquipment(Image[] icons, int count, float time, float width, float height, RectTransform figure,
        bool hasCompanion = false, bool hasAttendant = false)
    {
        for (int i = 0; i < count; i++)
        {
            float phase = i * (2 * Mathf.PI / count) + time * .85f;
            float depth = Mathf.Sin(phase);
            float side = Mathf.Cos(phase);
            // 两侧有随侍时从肩上掠过，只在本人身前降到衣摆，避开两边的点击位置。
            float y = hasAttendant ? .345f + .155f * depth + .21f * Mathf.Pow(Mathf.Max(0, depth), 5)
                : hasCompanion ? .46f + .23f * depth - .18f * side : .49f + .25f * depth;
            var rect = icons[i].rectTransform;
            rect.anchoredPosition = new Vector2(Mathf.Round(width * (.5f + .34f * side)),
                -Mathf.Round(height * y + 4 * Mathf.Sin(phase * 3)));
            rect.localScale = Vector3.one * (.92f + .12f * depth);
            int plane = figure.GetSiblingIndex();
            if ((rect.GetSiblingIndex() < plane) != (depth < 0)) rect.SetSiblingIndex(plane);
        }
    }
}
