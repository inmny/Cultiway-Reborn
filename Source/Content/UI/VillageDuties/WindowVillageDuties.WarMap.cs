using System;
using System.Collections.Generic;
using Cultiway.Content.Exploration;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>战争地图只读当前国家的记忆和可见军情，玩家点击只改变下一次探索方向。</summary>
public sealed partial class WindowVillageDuties
{
    /// <summary>可点选的国家地图。</summary>
    private SurveyChart chart;
    /// <summary>探索进度与人员。</summary>
    private Text surveyStatus;
    /// <summary>视野、标记和点击操作说明。</summary>
    private Text sightLegend;
    /// <summary>分页显示的接触名单。</summary>
    private Text contacts;
    /// <summary>当前名单页。</summary>
    private int contactPage;
    /// <summary>接触名单翻页。</summary>
    private Button backContacts, moreContacts;

    /// <summary>地图和信息栏在同一个原版滚动窗口中。</summary>
    private void BuildWarMap()
    {
        var m = UiTheme.Current.Metrics;
        var row = UiLayout.Create(pages[6].transform, "Atlas", true, 500, 184, m.SpacingLg);
        var area = UiLayout.Create(row.transform, "MapArea", true, 248, 184, 0, TextAnchor.MiddleCenter);
        var surface = new GameObject("Sight", typeof(RectTransform), typeof(CanvasRenderer), typeof(SurveyChart));
        surface.transform.SetParent(area.transform, false);
        chart = surface.GetComponent<SurveyChart>();
        chart.Select = DirectSurvey;
        var panel = UiLayout.Create(row.transform, "Reports", false, 240, 184, m.SpacingSm);
        surveyStatus = UiElements.CreateText(panel.transform, "Status", "", 240, 46, 9, TextAnchor.MiddleLeft);
        sightLegend = UiElements.CreateText(panel.transform, "Legend", "", 240, 42, 8, TextAnchor.MiddleLeft);
        contacts = UiElements.CreateText(panel.transform, "Known", "", 240, 46, 8, TextAnchor.MiddleLeft);
        var actions = UiLayout.Create(panel.transform, "Controls", true, 240, m.ControlMedium, m.SpacingSm);
        backContacts = Button(actions.transform, "Sight.Back", 54, () => { contactPage--; Refresh(); });
        moreContacts = Button(actions.transform, "Sight.More", 54, () => { contactPage++; Refresh(); });
        Button(actions.transform, "Sight.Auto", 120, () => DirectSurvey(-1));
    }

    /// <summary>村庄易主或切换存档后，旧画布不能给新国家下令。</summary>
    private void DirectSurvey(int id)
    {
        var country = City?.kingdom;
        if (country == null || country.id != draftKingdomId || page != 6) return;
        var map = SightSystem.For(country);
        if (id >= map.Terrain.Length) return;
        if (id >= 0 && map.Terrain[id] != 0)
        {
            WorldTip.showNowTop(T("Sight.Explored"), false);
            return;
        }
        map.Expedition.Direct(map, id);
        RefreshWarMap(country);
    }

    /// <summary>隐藏失去视野的部队，保留已接触国家名单。</summary>
    private void RefreshWarMap(Kingdom country)
    {
        var map = SightSystem.For(country);
        var scout = map.Expedition.Scout == 0 ? null : World.world.units.get(map.Expedition.Scout);
        var names = new List<string>();
        foreach (var other in World.world.kingdoms)
            if (other != country && other.isAlive() && SightSystem.Known(country, other)) names.Add(other.name);
        int count = Math.Max(1, (names.Count + 3) / 4);
        contactPage = Mathf.Clamp(contactPage, 0, count - 1);
        backContacts.interactable = contactPage > 0;
        moreContacts.interactable = contactPage + 1 < count;
        contacts.text = F("Sight.Known", names.Count, contactPage + 1, count) + "\n" +
            string.Join(" · ", names.GetRange(contactPage * 4, Math.Min(4, names.Count - contactPage * 4)));
        string order = T("Sight.Auto");
        if (map.Focus >= 0)
        {
            var z = World.world.zone_calculator.getZoneByID(map.Focus);
            order = F("Sight.Toward", z.x, z.y);
        }
        sightLegend.text = T("Sight.Legend").Replace("\\n", "\n");
        surveyStatus.text = F("Sight.Status", country.name, (100f * map.Explored / map.Terrain.Length).ToString("0.0"),
            scout?.getName() ?? T("Sight.Wait"), order).Replace("\\n", "\n");
        chart.Show(country, map, scout);
    }
}

/// <summary>使用一张点采样纹理，不为每格分别创建界面控件。</summary>
internal sealed class SurveyChart : RawImage, IPointerClickHandler
{
    /// <summary>左键指定的区域。</summary>
    internal Action<int> Select;
    /// <summary>按地图比例缩放的地形底图。</summary>
    private Texture2D atlas;
    /// <summary>复用的地形色块。</summary>
    private Color32[] pixels;

    /// <summary>地形用最后一次观察值，单位必须通过当前视野检查。</summary>
    internal void Show(Kingdom country, WarMap map, Actor scout)
    {
        var grid = World.world.zone_calculator;
        int w = grid.zones_total_x, h = grid.zones_total_y;
        if (atlas == null || atlas.width != w || atlas.height != h)
        {
            Release();
            float scale = Mathf.Min(248f / w, 184f / h);
            UiLayout.SetSize(transform, w * scale, h * scale);
            atlas = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture = atlas;
            pixels = new Color32[w * h];
        }
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = WarMapColors.Terrain(map, i);
        }
        foreach (var other in World.world.kingdoms)
        {
            if (!other.isAlive() || other == country || !SightSystem.Known(country, other)) continue;
            Color32 color = country.isEnemy(other) ? new(255,62,66,255) : new(255,167,76,255);
            var rival = SightSystem.For(other);
            foreach (int id in rival.Troops)
                if (map.Visible.Contains(id)) pixels[id] = color;
        }
        foreach (int id in map.Troops) pixels[id] = new Color32(53,238,255,255);
        foreach (var city in country.cities)
            if (city.getTile()?.zone is { } z) pixels[z.id] = Color.white;
        if (scout?.current_tile?.zone is { } here) pixels[here.id] = Color.yellow;
        if (map.Focus >= 0)
        {
            var goal = grid.getZoneByID(map.Focus);
            foreach (var near in goal.neighbours) pixels[near.id] = Color.yellow;
        }
        atlas.SetPixels32(pixels); atlas.Apply(false);
    }

    /// <summary>按本图实际尺寸计算区域，北方朝上。</summary>
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || atlas == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out var p)) return;
        var rect = rectTransform.rect;
        if (!rect.Contains(p)) return;
        int x = Mathf.FloorToInt((p.x - rect.xMin) * atlas.width / rect.width);
        int y = Mathf.FloorToInt((p.y - rect.yMin) * atlas.height / rect.height);
        Select?.Invoke(y * atlas.width + x);
    }

    /// <summary>换世界时销毁旧图。</summary>
    internal void Release()
    {
        texture = null; pixels = null;
        if (atlas != null) Destroy(atlas);
        atlas = null;
    }

    /// <inheritdoc />
    protected override void OnDestroy() { Release(); base.OnDestroy(); }
}
