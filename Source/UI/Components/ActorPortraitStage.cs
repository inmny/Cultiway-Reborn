using System.Collections.Generic;
using Cultiway.Utils.Extension;
using Cultiway.Content.Crafting;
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
    private UnitAvatarLoader avatar;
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
        SetupPainting();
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
        if (actor.kingdom == null || actor.asset.has_override_sprite || actor.asset.is_boat) return null;
        var data = new ActorAvatarData();
        data.setData(actor);
        return Frame(data);
    }

    /// <summary>当前立绘和历史人物都由相同的原版容器染色。</summary>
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
        avatar = Instantiate(Resources.Load<UnitAvatarLoader>(UiResources.UnitAvatar), holder, false);
        avatar.avatarSize = 4.65f;
        // 带个人衣料的居民需要由原版人物读取本人的贴图路径，通用姿态重载只会取第一套衣服。
        actor.data.get(Content.Autonomy.PopulationRegister.ClothingKey, out int clothing, -1);
        if (clothing < 0 && actor.isAlive() && !actor.asset.has_override_sprite && !actor.asset.has_override_avatar_frames &&
            !actor.asset.is_boat && !actor.isHovering() && !actor.isTouchingLiquid() && !actor.isLying() &&
            !(actor.getStatusesDict()?.Count > 0))
        {
            var pose = new ActorAvatarData();
            pose.setData(actor);
            pose.is_stop_idle_animation = true;
            avatar.load(pose);
        }
        else avatar.load(actor);
        ((RectTransform)avatar.transform).anchoredPosition = new Vector2(0, height * (.5f - FootLevel) + 7 * avatar.transform.localScale.y);
        foreach (Graphic graphic in avatar.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        portraitOwner = actor;
        BindPainting(actor);
        if (painting.texture == null) DisplayAppearance();
    }

    /// <summary>仅展示已有器物。切回总览时刷新，原版肖像保留动画进度。</summary>
    internal void SetArtifacts(Actor owner, IReadOnlyList<(Entity Item, Sprite Icon)> icons)
    {
        count = Mathf.Min(icons.Count, treasures.Length);
        if (plant == null)
        {
            nameplate.text = count == 0 ? owner.asset.getLocalizedName() : string.Format(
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
        ClearPainting();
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
        float time = Time.unscaledTime;
        PaintPose(time);
        Drift(stars, time, width, height);
        FloatEquipment(treasures, count, time, width, height, holder);
    }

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
    internal static void FloatEquipment(Image[] icons, int count, float time, float width, float height, RectTransform figure)
    {
        for (int i = 0; i < count; i++)
        {
            float phase = i * (2 * Mathf.PI / count) + time * .85f;
            float depth = Mathf.Sin(phase);
            var rect = icons[i].rectTransform;
            rect.anchoredPosition = new Vector2(Mathf.Round(width * (.5f + .34f * Mathf.Cos(phase))),
                -Mathf.Round(height * (.49f + .25f * depth) + 4 * Mathf.Sin(phase * 3)));
            rect.localScale = Vector3.one * (.92f + .12f * depth);
            int plane = figure.GetSiblingIndex();
            if ((rect.GetSiblingIndex() < plane) != (depth < 0)) rect.SetSiblingIndex(plane);
        }
    }
}
