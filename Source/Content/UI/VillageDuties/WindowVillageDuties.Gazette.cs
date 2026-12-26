using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using Tab = Cultiway.UI.UiJournal.Tab;

namespace Cultiway.Content.UI.VillageDuties;

public sealed partial class WindowVillageDuties
{
    /// <summary>村务中的地图章节共用标题、实景图、读数和三项操作。数据刷新不重复绑定按钮。</summary>
    private sealed class ChartPage
    {
        internal readonly CivicMap Map;
        internal readonly Text Heading, Total, Note, Title;
        internal readonly Text[] Values = new Text[4];
        internal readonly Tab[] Commands = new Tab[3];

        internal ChartPage(Transform host, string icon, string[] symbols, Action<WorldTile> choose, Action<int> command)
        {
            Heading = UiJournal.Label(host, "Heading", 3, 0, 180, 26, 13, Style.Gold);
            Total = UiJournal.Label(host, "Total", 181, 0, 125, 26, 10, Style.Jade, TextAnchor.MiddleRight);
            Map = CivicMap.Create(host, 3, 29, 303, 180, choose);
            Note = UiJournal.Label(host, "Legend", 3, 211, 303, 28, 9, Style.Muted);
            Art(host, "Subject", 317, 2, 22, 22, icon).preserveAspect = true;
            Title = UiJournal.Label(host, "Title", 345, 0, 171, 27, 12, Style.Gold);
            Rule(host, 317, 29, 199);
            for (int i = 0; i < Values.Length; i++)
            {
                Art(host, "Symbol", 319, 37 + i * 25, 16, 16, CivicArt.Folder + symbols[i]).preserveAspect = true;
                Values[i] = UiJournal.Label(host, "Value", 341, 32 + i * 25, 174, 25, 10, Style.Ivory);
            }
            Rule(host, 317, 134, 199);
            for (int i = 0; i < Commands.Length; i++)
            {
                int slot = i;
                Commands[i] = new Tab(host, "Action" + i, 317, 141 + i * 33, 199, 29, null, () => command(slot));
            }
        }

        internal void Set(int index, string text, bool allowed = true, bool accent = false)
        {
            var tab = Commands[index];
            tab.Text.text = text;
            tab.Select(accent, allowed);
        }
    }

    private ChartPage districts, discovery, transit;
    private RectTransform boundaryPage, rulesPage;
    private string gazetteMessage;
    private int blockId = -1, surveyId = -1;
    private long routeKey;
    private bool editing;

    private void BuildGazette()
    {
        boundaryPage = CivicArt.Panel(pages[6].transform, "Boundaries", 520, 240);
        rulesPage = CivicArt.Panel(pages[6].transform, "Rules", 520, 240);
        districts = new ChartPage(boundaryPage, CivicArt.Folder + "town", ["people","home","banner","guard"],
            t => { if (t.zone?.city == City) { blockId = t.zone.id; gazetteMessage = null; Refresh(); } }, DistrictCommand);
        BuildRules();
        discovery = new ChartPage(pages[7].transform, UiIcons.World, ["guard","people","banner","town"],
            t => { surveyId = t.zone.id; gazetteMessage = null; Refresh(); }, SightCommand);
        transit = new ChartPage(pages[8].transform, CivicArt.Folder + "cart", ["town","cart","store","build"],
            PickRoute, TransportCommand);
    }

    private void ClearGazette()
    {
        blockId = surveyId = -1;
        routeKey = 0;
        gazetteMessage = null;
        modalAction = null;
        editing = false;
    }

    private void BindGazette()
    {
        ClearGazette();
        BindRules(draft.Administration);
    }

    private void ShowGazette(City city, VillageMilitaryData data)
    {
        if (page == 6)
        {
            boundaryPage.gameObject.SetActive(!editing);
            rulesPage.gameObject.SetActive(editing);
            if (editing) ShowRules(city);
            else ShowDistricts(city, data);
        }
        if (page == 7) ShowDiscovery(city);
        if (page == 8) ShowTransport(city);
    }

    /// <summary>确认时再次校验原村和国家，不把旧页的操作交给新领主。</summary>
    private void ConfirmChange(string text, Action commit)
    {
        City city = City;
        var country = city?.kingdom;
        modalInput.gameObject.SetActive(false);
        modalText.text = text;
        modalAction = () =>
        {
            if (city != null && city == City && city.isAlive() && city.kingdom == country &&
                country?.id == draftKingdomId) commit();
        };
        OpenModal();
    }

    /// <summary>返回含边距的实际地界。</summary>
    private static RectInt BoundsOf(IEnumerable<WorldTile> points, int pad)
    {
        int x0 = MapBox.width, y0 = MapBox.height, x1 = 0, y1 = 0;
        foreach (var point in points)
        {
            if (point == null) continue;
            x0 = Math.Min(x0, point.x); x1 = Math.Max(x1, point.x);
            y0 = Math.Min(y0, point.y); y1 = Math.Max(y1, point.y);
        }
        return x1 < x0 ? new RectInt(0, 0, MapBox.width, MapBox.height) :
            new RectInt(x0 - pad, y0 - pad, x1 - x0 + 2 * pad + 1, y1 - y0 + 2 * pad + 1);
    }

    private static TileZone Zone(int id) => (uint)id < (uint)World.world.zone_calculator.zones.Count ?
        World.world.zone_calculator.getZoneByID(id) : null;

    private void Choose(string title, IEnumerable<UiOptionMenuOption> items)
    {
        var choices = items.ToArray();
        if (choices.Length == 0) { gazetteMessage = T("NoChoices"); Refresh(); return; }
        options.Show(title, choices, true);
    }
}
