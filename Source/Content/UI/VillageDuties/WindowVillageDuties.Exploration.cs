using System;
using System.Linq;
using Cultiway.Content.Exploration;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.UI.Atlas;
using Cultiway.UI;
using UnityEngine;

namespace Cultiway.Content.UI.VillageDuties;

public sealed partial class WindowVillageDuties
{
    /// <summary>离开视野后只用记忆中的地貌。未知格不读取当前土地或驻军。</summary>
    private static Color SurveyColor(WarMap map, Kingdom observer, WorldTile tile)
    {
        int id = tile.zone.id;
        var land = (WarMap.Land)map.Terrain[id];
        if (land == WarMap.Land.Unknown) return new Color32(26, 36, 46, 255);
        if (!map.Visible.Contains(id))
        {
            return land switch
            {
                WarMap.Land.Water => new Color32(51, 76, 100, 255),
                WarMap.Land.Forest => new Color32(72, 97, 88, 255),
                WarMap.Land.Mountains => new Color32(115, 115, 114, 255),
                WarMap.Land.Desert => new Color32(139, 118, 86, 255),
                WarMap.Land.Lava => new Color32(112, 69, 61, 255),
                _ => new Color32(95, 110, 92, 255)
            };
        }
        Color color = tile.getColor();
        var country = tile.zone.city?.kingdom;
        if (country != null)
            color = Color.Lerp(color, country == observer ? UiJournal.Style.Jade :
                (Color)country.getColor().getColorMain32(), .45f);
        return color;
    }

    private void ShowDiscovery(City city)
    {
        var map = SightSystem.For(city.kingdom);
        var chart = discovery;
        var scout = World.world.units.get(map.Expedition.Scout);
        var target = Zone(map.Focus);
        var picked = Zone(surveyId) ?? target ?? map.Expedition.Target?.zone ?? city.getTile().zone;
        surveyId = picked.id;
        bool known = map.Terrain[picked.id] != 0;
        bool visible = map.Visible.Contains(picked.id);
        chart.Heading.text = F("CountryMap", city.kingdom.name);
        chart.Total.text = F("Explored", 100f * map.Explored / Math.Max(1, map.Terrain.Length));
        chart.Map.Chart(new RectInt(0, 0, MapBox.width, MapBox.height), tile => SurveyColor(map, city.kingdom, tile),
            tile => map.Visible.Contains(tile.zone.id));
        int remaining = 96;
        foreach (var town in World.world.cities.list)
        {
            if (remaining <= 0) break;
            var at = town.getTile();
            if (at != null && town.isAlive() && map.Visible.Contains(at.zone.id))
            {
                chart.Map.Pin(at, CivicArt.Icon(town.kingdom == city.kingdom ? "town" : "banner"), 14);
                remaining--;
            }
        }
        if (scout?.current_tile != null) chart.Map.Pin(scout.current_tile, CivicArt.Icon("guard"), 15);
        if (target != null) chart.Map.Pin(target.centerTile, CivicArt.Icon("banner"), 16);
        chart.Map.Pin(picked.centerTile, null, 13, true);
        chart.Note.text = T("FogLegend");
        chart.Title.text = F("SightAt", T(visible ? "Visible" : known ? "Remember" : "Unknown"), picked.x, picked.y);
        chart.Values[0].text = F("Scouting", scout?.getName() ?? T("Resting"));
        chart.Values[1].text = F("Seen", map.Visible.Count, map.Explored);
        chart.Values[2].text = F("FocusAt", target == null ? T("Automatic") : $"{target.x} · {target.y}");
        chart.Values[3].text = F("Diplomacy", map.Contacts.Count, T(KingdomPolicyService.Get(city.kingdom)
            .Has(KingdomPolicyCard.OpenBorders) ? "Shared" : "Closed"));
        chart.Set(0, T("Prioritize"), !known && picked != target, !known && picked != target);
        chart.Set(1, T("CancelFocus"), target != null);
        chart.Set(2, T("Relations"), map.Contacts.Count > 0);
    }

    private void SightCommand(int slot)
    {
        var country = City.kingdom;
        var map = SightSystem.For(country);
        if (slot == 2)
        {
            Choose(T("Relations"), map.Contacts.Select(id => World.world.kingdoms.get(id))
                .Where(k => k?.isAlive() == true).OrderBy(k => k.name).Select(k => new UiOptionMenuOption
                {
                    Label = k.name + " · " + T(country.isInWarWith(k) ? "AtWar" :
                        country.hasAlliance() && country.getAlliance() == k.getAlliance() ? "Allied" : "Acquainted"),
                    IconPath = CivicArt.Folder + "banner", SearchText = k.name, Select = () =>
                    {
                        // 接触并不代表有权读取对方首都的位置。
                        var zone = map.Visible.Select(Zone).FirstOrDefault(z => z?.city?.kingdom == k);
                        if (zone != null) surveyId = zone.id;
                        gazetteMessage = zone == null ? T("OutOfSight") : k.name;
                        Refresh();
                    }
                }));
            return;
        }
        if (slot == 0 && (Zone(surveyId) == null || map.Terrain[surveyId] != 0)) return;
        map.Expedition.Direct(map, slot == 0 ? surveyId : -1);
        gazetteMessage = T(slot == 0 ? "FocusSet" : "FocusCleared");
        Refresh();
    }
}
