using UnityEngine;

namespace Cultiway.UI;

/// <summary>原版国旗自带纹章、国色、倾斜和悬停。经营页的跳转交给现有导航，避免离开草稿。</summary>
internal sealed class UiKingdomBanner : MonoBehaviour
{
    private KingdomBanner banner;

    internal static UiKingdomBanner Create(Transform host, float x, float y, float size)
    {
        var root = UiNativeParts.Copy(UiNativeParts.Part.Kingdom, host);
        var item = root.gameObject.AddComponent<UiKingdomBanner>();
        item.banner = root.GetComponent<KingdomBanner>();
        item.banner.enable_default_click = false;
        UiJournal.Place(root, x, y, size, size);
        var tilt = (RectTransform)root.Find("TiltEffect");
        tilt.localScale = Vector3.one * (size / tilt.rect.width);
        return item;
    }

    internal void Show(Kingdom country)
    {
        gameObject.SetActive(country != null);
        if (country != null) banner.load(country);
    }

    private void OnDisable() => banner.setMetaObject(null);
}
