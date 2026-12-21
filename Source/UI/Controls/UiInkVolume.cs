using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>纸面、画心、固定轴头和卷内切换动画共用同一个实例。原版保留开关窗和导航。</summary>
internal sealed class UiInkVolume : MonoBehaviour
{
    /// <summary>当前卷的内容根节点。</summary>
    internal RectTransform Paper { get; private set; }
    /// <summary>景深层与换页动效只在当前窗口可见时推进。</summary>
    private RectTransform sky, turning;
    /// <summary>场景与正文在纸面上的静止位置。</summary>
    private Vector2 skyOrigin, turnOrigin;
    /// <summary>动画起点和方向。</summary>
    private float began, direction;
    /// <summary>翻页的局部透明度独立于整窗的模态交互状态。</summary>
    private CanvasGroup fade;
    /// <summary>开卷只改变可见区域。轴头跟随裁边移动，画面与按钮保持原比例。</summary>
    private RectMask2D reveal;
    private RectTransform leftAxis, rightAxis;
    private float opened;
    /// <summary>卷内飞鸟的飞行位置。</summary>
    private readonly RectTransform[] birds = new RectTransform[3];

    /// <summary>初始化使用原版层级的窗口，纸面宽高来自布局规格。</summary>
    internal static UiInkVolume Open(UiWindowContext context, UiVolume volume)
    {
        var self = context.Background.gameObject.AddComponent<UiInkVolume>();
        var size = UiInk.Size(volume);
        string material = volume == UiVolume.Portrait ? "actor" : "spells";
        bool book = volume == UiVolume.Register;
        var paper = Block(context.Background, "Journal", 0, 0, size.x, size.y, Color.clear).rectTransform;
        self.Paper = paper;
        paper.gameObject.AddComponent<UiJournalScope>();
        if (book) Art(paper, "Binding", 0, -2, size.x, size.y + 10, UiInk.Folder + "book");
        else
        {
            Art(paper, "Paper", 0, 0, size.x, size.y, UiInk.Folder + material + "_paper");
            self.Landscape(volume, material);
            var axis = UiInk.Folder + material + "_axis";
            self.reveal = paper.gameObject.AddComponent<RectMask2D>();
            self.leftAxis = Art(context.Background, "LeftAxis", -12, -12, 28, size.y + 24, axis).rectTransform;
            self.rightAxis = Art(context.Background, "RightAxis", size.x - 16, -12, 28, size.y + 24, axis).rectTransform;
            self.rightAxis.localScale = new Vector3(-1, 1, 1);
        }
        context.ApplyJournalFrame(true);
        return self;
    }

    /// <summary>横向裁画，固定石台高度。远山视差和飞鸟在近景松竹之后。</summary>
    private void Landscape(UiVolume volume, string material)
    {
        bool portrait = volume == UiVolume.Portrait;
        int w = portrait ? 338 : 428;
        int crop = portrait ? 0 : 36;
        var area = Block(Paper, "Landscape", portrait ? 6 : Paper.rect.width - w - 6 + crop, 7, w - crop, 270, Color.clear).rectTransform;
        area.gameObject.AddComponent<RectMask2D>();
        string prefix = UiInk.Folder + material;
        sky = Art(area, "Sky", -crop, 0, w, 270, prefix + "_sky").rectTransform;
        skyOrigin = sky.anchoredPosition;
        for (int i = 0; i < birds.Length; i++)
        {
            birds[i] = Block(area, "Bird", 0, 0, 1, 1, UiTheme.Current.Ink.Ivory).rectTransform;
            for (int wing = -1; wing <= 1; wing += 2)
                Block(birds[i], "Wing", wing < 0 ? -2 : 1, -1, 2, 1, UiTheme.Current.Ink.Ivory);
        }
        Art(area, "Near", -crop, 0, w, 270, prefix + "_front");
    }

    /// <summary>切换目录或详情时只推动当前页，快速重选先归还上一次的偏移。</summary>
    internal static void Turn(RectTransform page, bool backward = false)
    {
        var volume = page.GetComponentInParent<UiInkVolume>(true);
        if (volume == null || !page.gameObject.activeInHierarchy) return;
        volume.Finish();
        volume.turning = page;
        volume.turnOrigin = page.anchoredPosition;
        volume.direction = backward ? -1 : 1;
        volume.fade = page.TryGetComponent<CanvasGroup>(out var group) ? group : page.gameObject.AddComponent<CanvasGroup>();
        volume.began = Time.unscaledTime;
        volume.Animate();
    }

    /// <summary>扩展页中从旧预制体借来的行在绑定时一次性换色。保留领域专有颜色与图标。</summary>
    internal static void BindPage(Transform page)
    {
        if (!UiInk.OnPaper(page)) return;
        foreach (var label in page.GetComponentsInChildren<Text>(false))
        {
            var background = label.transform.parent.GetComponent<Image>();
            if (background != null && (background.sprite == UiResources.GetSprite(UiInk.Red) ||
                background.sprite == UiResources.GetSprite(UiInk.Row) && background.color.a > .5f))
            {
                label.color = Style.Ivory;
                continue;
            }
            label.color = Style.OnPaper(label.color);
        }
    }

    /// <summary>正式命令成功后让印鉴从近处落定。</summary>
    internal static void Impress(RectTransform seal)
    {
        var volume = seal.GetComponentInParent<UiInkVolume>(true);
        volume.Finish();
        volume.stamp = seal;
        volume.began = Time.unscaledTime;
    }

    /// <summary>当前盖印的图件。与换页共用单个时钟。</summary>
    private RectTransform stamp;

    /// <summary>关闭、切换或动画结束都恢复布局原点。</summary>
    private void Finish()
    {
        if (turning != null) turning.anchoredPosition = turnOrigin;
        if (fade != null) fade.alpha = 1;
        if (stamp != null) stamp.localScale = Vector3.one;
        stamp = null;
        turning = null;
        fade = null;
    }

    /// <summary>以整格位移淡入，暂停模拟时仍可翻页。</summary>
    private void Animate()
    {
        float t = Mathf.Clamp01((Time.unscaledTime - began) / .19f);
        if (t >= 1) { Finish(); return; }
        float left = (1 - t) * (1 - t);
        turning.anchoredPosition = turnOrigin + Vector2.right * Mathf.Round(7 * direction * left);
        fade.alpha = 1 - left * .72f;
    }

    /// <summary>卷轴随着原版开窗展开，线装书在原版过渡中直接显示对页。</summary>
    private void OnEnable() => opened = Time.unscaledTime;

    /// <summary>保持卷轴两端的边距，正文不参与压缩。</summary>
    private void Unroll(float time)
    {
        float remaining = 1 - Mathf.Clamp01((time - opened) / .34f);
        float inset = Mathf.Round((Paper.rect.width / 2 - 20) * remaining * remaining * remaining);
        reveal.padding = new Vector4(inset, -8, inset, 0);
        leftAxis.anchoredPosition = new Vector2(2 + inset, -Paper.rect.height / 2);
        rightAxis.anchoredPosition = new Vector2(Paper.rect.width - 2 - inset, -Paper.rect.height / 2);
        if (remaining <= 0) opened = -1;
    }

    /// <summary>移动图层，沿用同一份静态像素画。</summary>
    private void Update()
    {
        if (turning != null) Animate();
        if (stamp != null)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - began) / .27f);
            stamp.localScale = Vector3.one * (1 + (1 - t) * .75f * Mathf.Cos(5 * t));
            if (t >= 1) Finish();
        }
        if (sky == null) return;
        float time = Time.unscaledTime;
        if (opened >= 0) Unroll(time);
        sky.anchoredPosition = skyOrigin + Vector2.right * Mathf.Round(2 * Mathf.Sin(time * .33f));
        for (int i = 0; i < birds.Length; i++)
        {
            float phase = Mathf.Repeat(time * .041f + .21f, 1);
            float offset = Mathf.Sin(time * 5 + i);
            birds[i].anchoredPosition = new Vector2(Mathf.Round(phase * (sky.rect.width + 42) - 10 - i * 8),
                -Mathf.Round(50 + 11 * Mathf.Cos(phase * 5) + i * 4 + offset));
            birds[i].localScale = new Vector3(1, offset > .25f ? -1 : 1, 1);
        }
    }

    /// <summary>被原版窗口回收时结束尚未播完的换页。</summary>
    private void OnDisable() => Finish();
}
