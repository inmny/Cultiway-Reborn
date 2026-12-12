using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>独立的原版人物展示区，只在可见时推进光点与随身法宝，不改动地图单位。</summary>
internal sealed class ActorPortraitStage : MonoBehaviour
{
    private UnitAvatarLoader avatar;
    private Text nameplate;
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
        var art = UiJournal.Block(frame, "MoonPass", 0, 0, width, height, Color.white);
        art.sprite = UiResources.GetSprite("cultiway/ui/moon_pass");
        art.enabled = art.sprite != null;
        for (int i = 0; i < stars.Length; i++)
            stars[i] = UiJournal.Block(frame, "Firefly", 0, 0, i % 3 == 0 ? 2 : 1, 1, UiJournal.Style.Gold);
        holder = UiJournal.Block(frame, "Portrait", 0, 0, width, height, Color.clear).rectTransform;
        for (int i = 0; i < treasures.Length; i++)
        {
            var icon = UiJournal.Block(frame, "Equipped", 0, 0, 43, 43, Color.white);
            icon.preserveAspect = true;
            treasures[i] = icon;
        }
        UiJournal.Block(frame, "Shade", 2, height - 35, width - 4, 33, new Color(.02f, .08f, .11f, .82f));
        nameplate = UiJournal.Label(frame, "ActorName", 12, height - 34, width - 24, 30,
            UiJournalStyle.Title, UiJournal.Style.Ivory, TextAnchor.MiddleCenter);
        UiJournal.Trim(frame, width, height, UiJournal.Style.Bronze);
    }

    /// <summary>原版肖像组件负责肤色、武器、逐帧挂点和状态图层。</summary>
    internal void Bind(Actor actor)
    {
        nameplate.text = actor.getName();
        avatar = Instantiate(Resources.Load<UnitAvatarLoader>(UiResources.UnitAvatar), holder, false);
        avatar.avatarSize = 3.3f;
        avatar.load(actor);
        ((RectTransform)avatar.transform).anchoredPosition = new Vector2(0, -height * .29f + 7 * avatar.transform.localScale.y);
        foreach (Graphic graphic in avatar.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
    }

    /// <summary>仅展示已有器物。切回总览时刷新，原版肖像保留动画进度。</summary>
    internal void SetArtifacts(IReadOnlyList<Sprite> icons)
    {
        count = Mathf.Min(icons.Count, treasures.Length);
        for (int i = 0; i < treasures.Length; i++)
        {
            treasures[i].enabled = i < count;
            treasures[i].sprite = i < count ? icons[i] : null;
        }
    }

    /// <summary>原版加载器持有单位强引用，关闭时连同其临时动画池一起释放。</summary>
    internal void Clear()
    {
        if (avatar != null)
        {
            avatar.gameObject.SetActive(false);
            Destroy(avatar.gameObject);
            avatar = null;
        }
        count = 0;
        foreach (var icon in treasures)
        {
            icon.enabled = false;
            icon.sprite = null;
        }
        nameplate.text = "";
    }

    /// <summary>窗口使用真实时间，暂停世界也能观察；不在每帧重新取装备。</summary>
    private void Update()
    {
        float time = Time.unscaledTime;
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
        for (int i = 0; i < count; i++)
        {
            float phase = i * 2.1f + time;
            treasures[i].rectTransform.anchoredPosition = new Vector2(
                width * (i == 1 ? .78f : .22f) + 6 * Mathf.Sin(phase), -height * (.46f + i * .105f) + 5 * Mathf.Cos(phase));
        }
    }
}
