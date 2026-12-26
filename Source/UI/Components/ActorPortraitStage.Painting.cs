using Cultiway.Content;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Utils.Extension;
using strings;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>人族修士在卷中用分帧丹青，点击可切回本人的原版装束与状态。</summary>
internal sealed partial class ActorPortraitStage
{
    /// <summary>当前人物专用的着色图集，站立与打坐各十六帧。</summary>
    private RawImage painting;
    /// <summary>持物从原版装备读取。切换形象不干预地图装备。</summary>
    private Image brushWeapon;
    /// <summary>切换肖像的命中范围。</summary>
    private Button switchAppearance;
    /// <summary>当前姿态与原版肖像的显示偏好。</summary>
    private bool sitting, showNative, preferAvatar;
    private Actor portraitOwner;
    private UiUnitAvatarElement framed;
    private bool compact;

    /// <summary>原版头像沿用人物所在地块与旗帜。紧凑栏按原尺寸显示。</summary>
    internal void SetCompact(bool value)
    {
        compact = value;
        UiJournal.Place(holder, value ? 30 - width / 2 : 0, value ? 34 - height / 2 : 0, width, height);
        foreach (var star in stars) star.enabled = !value;
        shadow.enabled = !value;
        UiJournal.Place(inscription.rectTransform, value ? 61 : 0, value ? 34 : height - 37,
            value ? 98 : width, value ? 23 : 29);
        UiJournal.Place(nameplate.rectTransform, value ? 66 : 12, value ? 34 : height - 36,
            value ? 88 : width - 24, value ? 23 : 27);
        if (specimen != null)
        {
            specimen.rectTransform.localScale = Vector3.one * (value ? .25f : 1);
            specimen.rectTransform.anchoredPosition = value ? Vector2.zero : Vector2.up * 17;
        }
        if (portraitOwner != null) DisplayAppearance();
    }

    /// <summary>默认形象随整窗切换。仍可点击人物在原身与立绘间切换。</summary>
    internal void PreferAvatar(bool prefer)
    {
        if (prefer == preferAvatar) return;
        preferAvatar = prefer;
        showNative = prefer;
        if (portraitOwner != null) DisplayAppearance();
    }
    /// <summary>最近一次提交的图集帧号。</summary>
    private int paintedFrame = -1;

    /// <summary>纸面人物只在初次建立舞台时创建控件。</summary>
    private void SetupPainting()
    {
        var node = new GameObject("PortraitArt", typeof(RectTransform), typeof(RawImage));
        node.transform.SetParent(holder, false);
        painting = node.GetComponent<RawImage>();
        painting.raycastTarget = false;
        UiJournal.Place(painting.rectTransform, width / 2 - 95, height * FootLevel - 132, 160, 140);
        brushWeapon = UiJournal.Block(holder, "Weapon", width / 2 + 14, height * FootLevel - 100, 77, 77, Color.white);
        brushWeapon.preserveAspect = true;
        var hit = UiJournal.Block(holder, "Appearance", width / 2 - 46, height * FootLevel - 120, 92, 122, Color.clear);
        switchAppearance = UiJournal.Action(hit, () => { showNative = !showNative; DisplayAppearance(); });
        switchAppearance.gameObject.SetActive(false);
        painting.enabled = brushWeapon.enabled = false;
    }

    /// <summary>按肤色与当前国色为本人着色。保留幼体、变形、负伤姿态与特种生物的原版表现。</summary>
    private void BindPainting(Actor actor)
    {
        if ((actor.asset.id != SA.human && actor.asset != Actors.EasternHuman) || !actor.isAdult() || actor.kingdom == null ||
            !actor.isAlive() || actor.isLying() || actor.isTouchingLiquid() || actor.subspecies?.mutation_skin_asset != null ||
            !actor.GetExtend().HasCultisys<Xian>()) return;
        var texture = Paint(actor.isSexFemale(), actor.data.phenotype_index, actor.data.phenotype_shade,
            actor.kingdom.getColor().getColorMainSecond());
        if (texture == null) return;
        showNative = preferAvatar;
        painting.texture = texture;
        BindWeapon(brushWeapon, actor.hasWeapon() ? actor.getWeaponAsset() : null, actor.kingdom.getColor());
        switchAppearance.gameObject.SetActive(true);
        DisplayAppearance();
    }

    /// <summary>故人与在场人物用同一图集、肤色和衣染，贴图由当前页面持有。</summary>
    internal static Texture2D Paint(bool female, int phenotypeIndex, int shade, Color dye)
    {
        var pixels = PaintPixels(female,phenotypeIndex,shade,dye);
        if (pixels == null) return null;
        var texture = new Texture2D(512, 224, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>卷内整幅或世界中单帧投影共用衣染，不为单帧上传临时纹理。</summary>
    internal static Color32[] PaintPixels(bool female, int phenotypeIndex, int shade, Color dye)
    {
        var figure = UiResources.GetSprite(UiInk.Folder + (female ? "scholar_f" : "scholar_m"));
        var phenotype = AssetManager.phenotype_library.getAssetByPhenotypeIndex(phenotypeIndex);
        if (figure == null || phenotype == null) return null;
        Color32 skin = phenotype.colors[Mathf.Clamp(shade, 0, phenotype.colors.Length - 1)];
        // 读取整幅图集，透明边缘也属于帧。Unity 会裁短 sprite.textureRect。
        var source = figure.texture;
        if (!source.isReadable || source.width != 512 || source.height != 224) return null;
        var pixels = source.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            if (pixel.a == 0) continue;
            int tone = pixel.r << 16 | pixel.g << 8 | pixel.b;
            if (tone is 0xffd195 or 0xffbb83 or 0xffdfac or 0xbd704f or 0xffc58c)
                pixels[i] = Color32.Lerp(pixel, skin, tone == 0xbd704f ? .35f : .76f);
            if (tone is 0x217374 or 0x6ba295 or 0x154758 or 0x85bcb3)
                pixels[i] = Color32.Lerp(pixel, dye, .34f);
        }
        return pixels;
    }

    /// <summary>修炼页展示静坐姿态，离开时恢复站立。</summary>
    internal void SetPractice(bool practice)
    {
        sitting = practice;
        if (painting.texture != null) DisplayAppearance();
    }

    /// <summary>两种表现共用姓名、脚点与随身法宝。</summary>
    private void DisplayAppearance()
    {
        bool painted = painting.texture != null && !showNative && !compact;
        bool useFrame = !painted && (compact || preferAvatar) && portraitOwner != null && !portraitOwner.isRekt();
        if (useFrame && framed == null)
        {
            var rect = UiNativeParts.Copy(UiNativeParts.Part.Avatar, holder);
            framed = rect.GetComponent<UiUnitAvatarElement>();
            UiNativeParts.DisplayOnly(rect);
            rect.gameObject.SetActive(true);
            framed.show(portraitOwner);
        }
        if (framed != null)
        {
            var rect = (RectTransform)framed.transform;
            rect.gameObject.SetActive(useFrame);
            UiJournal.Place(rect, width / 2 - 24, height / 2 - 24, 48, 48);
            rect.localScale = Vector3.one * (compact ? 1 : 2);
        }
        avatar.gameObject.SetActive(!painted && !useFrame);
        painting.enabled = painted;
        brushWeapon.enabled = painted && !sitting && brushWeapon.sprite != null;
        if (painting.texture == null) return;
        switchAppearance.gameObject.SetActive(!compact);
        UiTooltip.Set(switchAppearance.gameObject, "Cultiway.Profile.Portrait", showNative ? "Cultiway.Profile.Painting" : "Cultiway.Profile.Costume");
        switchAppearance.GetComponent<TipButton>().showOnClick = false;
        PaintPose(Time.unscaledTime);
    }

    /// <summary>卷内人物图复用本人已染色图集，不创建另一份贴图。</summary>
    internal Texture Painting => showNative ? null : painting.texture;

    /// <summary>旧像与原身共用装备帧、染色和握持角度。</summary>
    internal static void BindWeapon(Image target, EquipmentAsset asset, ColorAsset color)
    {
        target.sprite = EquippedWeaponVisualService.ResolveSprite(asset, color);
        target.enabled = target.sprite != null;
        if (target.enabled)
            target.rectTransform.localRotation = Quaternion.Euler(0, 0, 65 + EquippedWeaponVisualService.ResolveSpriteAngle(target.sprite));
    }

    /// <summary>站立与盘坐各占图集两行。</summary>
    internal static Rect PoseFrame(int frame) => new(frame % 8 / 8f, (3 - frame / 8) / 4f, 1 / 8f, 1 / 4f);

    /// <summary>按真实时间切帧，静止帧不重复刷新网格。</summary>
    private void PaintPose(float time) => PaintPose(painting, time, sitting, ref paintedFrame);

    internal static void PaintPose(RawImage painting, float time, bool sitting, ref int paintedFrame)
    {
        if (!painting.enabled) return;
        int frame = Mathf.FloorToInt(time * 5) % 16 + (sitting ? 16 : 0);
        if (frame == paintedFrame) return;
        paintedFrame = frame;
        painting.uvRect = PoseFrame(frame);
    }

    /// <summary>释放当前人的临时染色图，保留公共未着色图集。</summary>
    private void ClearPainting()
    {
        portraitOwner = null;
        if (framed != null)
        {
            framed.gameObject.SetActive(false);
            Destroy(framed.gameObject);
            framed = null;
        }
        if (painting.texture != null) Destroy(painting.texture);
        painting.texture = null;
        brushWeapon.sprite = null;
        painting.enabled = brushWeapon.enabled = showNative = sitting = false;
        paintedFrame = -1;
        UiTooltip.Clear(switchAppearance.gameObject);
        switchAppearance.gameObject.SetActive(false);
    }
}
