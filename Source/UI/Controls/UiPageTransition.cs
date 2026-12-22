using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>动效只操作显示层。整窗裁边、内容翻动各有时钟，能在同一帧起动。</summary>
internal sealed class UiPageTransition
{
    private RectTransform turning, stamp, left, right;
    private Vector2 origin, offset;
    private Vector3 stampScale;
    private float began, duration, opened, opacity;
    private CanvasGroup fade, openingFade;
    private RectMask2D mask;
    private UiMotion motion;

    internal void Open(UiMotion settings, RectMask2D reveal, RectTransform leftAxis, RectTransform rightAxis)
    {
        motion = settings;
        mask = reveal;
        left = leftAxis;
        right = rightAxis;
        opened = Time.unscaledTime;
        if (!motion.Unroll && motion.Opening > 0 && openingFade == null)
            openingFade = mask.TryGetComponent<CanvasGroup>(out var group) ? group : mask.gameObject.AddComponent<CanvasGroup>();
        DrawOpening(opened);
    }

    private void DrawOpening(float time)
    {
        float remaining = motion.Opening > 0 ? 1 - Mathf.Clamp01((time - opened) / motion.Opening) : 0;
        float width = mask.rectTransform.rect.width;
        float inset = motion.Unroll ? Mathf.Round((width / 2 - 20) * remaining * remaining * remaining) : 0;
        mask.padding = new Vector4(inset, -8, inset, 0);
        left.anchoredPosition = new Vector2(2 + inset, -mask.rectTransform.rect.height / 2);
        right.anchoredPosition = new Vector2(width - 2 - inset, left.anchoredPosition.y);
        if (openingFade != null)
        {
            openingFade.alpha = motion.Unroll ? 1 : 1 - remaining * remaining;
            left.GetComponent<CanvasRenderer>().SetAlpha(openingFade.alpha);
            right.GetComponent<CanvasRenderer>().SetAlpha(openingFade.alpha);
        }
        if (remaining <= 0) mask = null;
    }

    internal void Turn(RectTransform page, bool backward, UiMotion settings)
    {
        EndPage();
        if (settings.Page <= 0) return;
        turning = page;
        origin = page.anchoredPosition;
        offset = settings.Offset * (backward ? -1 : 1);
        fade = page.TryGetComponent<CanvasGroup>(out var group) ? group : page.gameObject.AddComponent<CanvasGroup>();
        opacity = fade.alpha;
        began = Time.unscaledTime;
        duration = settings.Page;
        Tick(began);
    }

    internal void Impress(RectTransform seal, UiMotion settings)
    {
        EndPage();
        if (settings.Stamp <= 0) return;
        stamp = seal;
        stampScale = seal.localScale;
        began = Time.unscaledTime;
        duration = settings.Stamp;
    }

    internal void Tick(float time)
    {
        if (mask != null) DrawOpening(time);
        if (turning == null && stamp == null) return;
        float t = Mathf.Clamp01((time - began) / duration);
        if (t >= 1) { EndPage(); return; }
        if (stamp != null) stamp.localScale = stampScale * (1 + (1 - t) * .75f * Mathf.Cos(5 * t));
        if (turning == null) return;
        float remaining = (1 - t) * (1 - t);
        turning.anchoredPosition = origin + new Vector2(Mathf.Round(offset.x * remaining), Mathf.Round(offset.y * remaining));
        fade.alpha = opacity * (1 - remaining * .72f);
    }

    private void EndPage()
    {
        if (turning != null) turning.anchoredPosition = origin;
        if (fade != null) fade.alpha = opacity;
        if (stamp != null) stamp.localScale = stampScale;
        stamp = null;
        turning = null;
        fade = null;
    }

    internal void Finish()
    {
        EndPage();
        if (mask != null) DrawOpening(opened + motion.Opening + 1);
    }
}
