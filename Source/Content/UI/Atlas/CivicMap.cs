using System;
using System.Collections.Generic;
using Cultiway.Content.FamilyFarming;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>经营窗口的局部地图。只采样取景范围内的地块，人物和建筑沿用实际帧。</summary>
internal sealed class CivicMap : MonoBehaviour, IPointerClickHandler
{
    private RawImage ground;
    private Texture2D texture;
    private Color32[] pixels;
    private readonly List<Image> figures = new();
    private readonly List<RectTransform> corners = new();
    private int used, marks, left, bottom, columns, rows;
    private readonly HashSet<int> occupied = new();
    private Image focus;
    private float scale, nextTerrain;
    private Vector2 size;
    private Action<WorldTile> select;
    private AtlasOverlay ink;

    internal static CivicMap Create(Transform parent, float x, float y, int width, int height, Action<WorldTile> click = null)
    {
        var rect = CivicArt.Panel(parent, "LocalMap", width, height);
        Place(rect, x, y, width, height);
        var map = rect.gameObject.AddComponent<CivicMap>();
        map.select = click;
        map.size = rect.sizeDelta;
        map.ground = rect.gameObject.AddComponent<RawImage>();
        map.ground.raycastTarget = click != null;
        rect.gameObject.AddComponent<RectMask2D>();
        // 细铜边在地图内侧，不缩放地图内容和点击坐标。
        Block(rect, "North", 0, 0, width, 1, Style.Divider);
        Block(rect, "South", 0, height - 1, width, 1, Style.Divider);
        Block(rect, "West", 0, 0, 1, height, Style.Divider);
        Block(rect, "East", width - 1, 0, 1, height, Style.Divider);
        var overlay = CivicArt.Panel(rect, "Routes", width, height);
        map.ink = overlay.gameObject.AddComponent<AtlasOverlay>();
        map.ink.raycastTarget = false;
        return map;
    }

    /// <summary>显示当前地物或所选田块。地形低频更新，缩放只影响本窗口。</summary>
    internal void Bind(City city, WorldTile focus, int span, long? household = null)
    {
        if (focus == null) return;
        int width = Mathf.Clamp(span, 16, 88);
        int height = Mathf.RoundToInt(width * size.y / size.x);
        int x0 = Mathf.Clamp(focus.x - width / 2, 0, Mathf.Max(0, MapBox.width - width));
        int y0 = Mathf.Clamp(focus.y - height / 2, 0, Mathf.Max(0, MapBox.height - height));
        var farms = city == null ? null : FamilyFarmService.Get(city);
        Frame(new RectInt(x0, y0, width, height), farms, false);
        if (farms != null)
        {
            foreach (var plot in farms.Plots)
            {
                if (plot.X >= left + columns || plot.Y >= bottom + rows || plot.X + plot.Width <= left || plot.Y + plot.Height <= bottom) continue;
                var box = new Rect(plot.X, plot.Y, plot.Width, plot.Height);
                ink.Field(box);
                if (household == plot.Owner) Mark(box);
            }
        }
        Landmarks();
        if (city != null)
        {
            ShowStreets(city);
            int people = 0;
            foreach (var actor in city.units)
                if (ShowActor(actor) && ++people == 48) break;
        }
        HideSpare();
    }

    /// <summary>按实际建筑使用相同的贴图和锚点。大图只在可见范围内采样，不展开整张世界。</summary>
    private void Landmarks(bool overview = false, Func<WorldTile, bool> permits = null)
    {
        if (overview && scale < 1) return;
        // 由远至近摆放，避免前排被后排覆盖。
        for (int y = bottom + rows - 1; y >= bottom; y--)
        for (int x = left; x < left + columns; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null || permits != null && !permits(tile)) continue;
            var building = tile.building;
            if (building == null || building.current_tile != tile) continue;
            if (overview && (building.asset.wheat || building.asset.flora && scale < 3 || used >= 160)) continue;
            // 密集农田保留地表上的作物阶段，近处再叠加实际麦苗帧。
            if (building.asset.wheat && (columns > 36 || used >= 128)) continue;
            if (building.asset.flora && (used > 88 || columns > 56)) continue;
            var sprite = building.getLastColoredSprite() ?? building.last_main_sprite;
            if (sprite == null && building.animData != null)
            {
                sprite = building.calculateMainSprite();
                if (sprite != null && building.asset.atlas_asset != null && building.kingdom != null)
                    sprite = building.calculateColoredSprite(sprite);
            }
            if (sprite == null) continue;
            float w = building.asset.wheat ? scale : scale * Mathf.Clamp(sprite.rect.width / 8f, 1, 10);
            if (overview) w = Mathf.Clamp(w, building.asset.flora ? 5 : 9, building.asset.flora ? 12 : 22);
            float h = w * sprite.rect.height / sprite.rect.width;
            Stamp(sprite, x + .5f, y + .5f, w, h, sprite.pivot.y / sprite.rect.height);
        }
    }

    /// <summary>观察区与大图光框共用边界，靠近地图边缘时留空，中心仍然对准同一格。</summary>
    internal void Observe(RectInt area, List<Actor> subjects, Actor selected, Core.ActorFiltering.ActorFilterToken[] residents = null)
    {
        Frame(area, null, true);
        occupied.Clear();
        if (focus != null) focus.gameObject.SetActive(false);
        if (selected != null)
        {
            var tile = Vector2Int.FloorToInt(selected.current_position);
            if (area.Contains(tile))
            {
                // 同格重叠时优先显示选中者，实际人数由调用方按人物统计。
                occupied.Add(tile.y * MapBox.width + tile.x);
                var point = selected.current_position;
                if (focus == null) focus = Art(transform, "Selected", 0, 0, 12, 12, UiIcons.TargetFilter);
                focus.gameObject.SetActive(true);
                focus.transform.SetAsLastSibling();
                Place(focus.rectTransform, (point.x - left) * scale - 5, size.y - (point.y - bottom) * scale - 25, 10, 10);
            }
        }
        if (residents != null)
            foreach (City city in World.world.cities.list) ShowStreets(city, residents);
        foreach (var actor in subjects)
        {
            var point = Vector2Int.FloorToInt(actor.current_position);
            if (area.Contains(point) && occupied.Add(point.y * MapBox.width + point.x)) ShowActor(actor, true);
        }
        if (selected != null) ShowActor(selected, true);
        HideSpare();
    }

    private void Frame(RectInt area, FamilyFarmData farms, bool terrainOnly)
    {
        bool moved = left != area.x || bottom != area.y || columns != area.width || rows != area.height;
        (left, bottom, columns, rows) = (area.x, area.y, area.width, area.height);
        scale = size.x / columns;
        used = marks = 0;
        ink.Begin();
        ink.ProjectLocal(new Vector2(left, bottom), scale);
        if (moved || Time.unscaledTime >= nextTerrain || texture == null) Terrain(farms, terrainOnly);
    }

    private void ShowStreets(City city, Core.ActorFiltering.ActorFilterToken[] filter = null)
    {
        int shown = 0;
        foreach (var person in Autonomy.PopulationRegister.Visitors(city, filter != null, filter))
        {
            var p = person.Point;
            if (p.x < left || p.x >= left + columns || p.y < bottom || p.y >= bottom + rows || person.Sprite == null) continue;
            float height = Mathf.Clamp(scale * 1.75f, 6, 24);
            Stamp(person.Sprite, p.x, p.y, height * person.Sprite.rect.width / person.Sprite.rect.height, height, .12f);
            if (++shown == 48) break;
        }
    }

    private bool ShowActor(Actor actor, bool mark = false)
    {
        var pos = actor.current_position;
        if (!actor.isAlive() || pos.x < left || pos.x >= left + columns || pos.y < bottom || pos.y >= bottom + rows) return false;
        var frame = ActorPortraitStage.Frame(actor);
        if (frame == null && mark) frame = actor.getLastColoredSprite() ?? UiResources.GetSprite(UiIcons.TargetFilter);
        if (frame == null) return false;
        float h = Mathf.Clamp(scale * (mark ? 2f : 1.75f), 6, 24);
        bool newFigure = used == figures.Count;
        Stamp(frame, pos.x, pos.y, h * frame.rect.width / frame.rect.height, h, .12f);
        if (mark && newFigure)
        {
            var outline = figures[used - 1].gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(3, 14, 22, 210);
            outline.effectDistance = new Vector2(.8f, -.8f);
        }
        return true;
    }

    private void HideSpare()
    {
        for (int i = used; i < figures.Count; i++) figures[i].gameObject.SetActive(false);
        for (int i = marks; i < corners.Count; i++) corners[i].gameObject.SetActive(false);
    }

    /// <summary>铁路中心和轨道使用同一投影。</summary>
    internal void Route(IEnumerable<int> path, Color tint) => ink.Path(path, tint);

    /// <summary>按可见画幅采样。探索、行政和交通共用等比例投影、标记和地块点击。</summary>
    /// <param name="area">需要完整容纳的地块范围。</param>
    /// <param name="sample">该图层允许展示的地面颜色。</param>
    internal void Chart(RectInt area, Func<WorldTile, Color> sample,
        Func<WorldTile, bool> permits = null, Func<TileZone, int> region = null)
    {
        int width = (int)size.x, height = (int)size.y;
        scale = Mathf.Min(size.x / area.width, size.y / area.height);
        columns = Mathf.CeilToInt(size.x / scale);
        rows = Mathf.CeilToInt(size.y / scale);
        left = Mathf.RoundToInt(area.center.x - size.x / (2 * scale));
        bottom = Mathf.RoundToInt(area.center.y - size.y / (2 * scale));
        used = marks = 0;
        ink.Begin();
        ink.ProjectLocal(new Vector2(left, bottom), scale);
        EnsureTexture(width, height);
        for (int y = 0; y < height; y++)
        {
            int worldY = bottom + Mathf.FloorToInt((y + .5f) / scale);
            int prior = int.MinValue;
            int regionId = 0;
            bool lower = false, upper = false;
            Color32 color = default;
            for (int x = 0; x < width; x++)
            {
                int worldX = left + Mathf.FloorToInt((x + .5f) / scale);
                bool border = false;
                if (worldX != prior)
                {
                    var tile = World.world.GetTile(worldX, worldY);
                    color = tile == null ? Style.Dusk : sample(tile);
                    if (region != null)
                    {
                        int current = tile == null ? 0 : region(tile.zone);
                        border = x > 0 && current != regionId;
                        regionId = current;
                        lower = current != 0 && worldY % Config.CITY_ZONE_SIZE == 0 &&
                            region(tile.zone.zone_down) != current && Mathf.FloorToInt((y - .5f) / scale) != worldY - bottom;
                        upper = current != 0 && worldY % Config.CITY_ZONE_SIZE == Config.CITY_ZONE_SIZE - 1 &&
                            region(tile.zone.zone_up) != current && Mathf.FloorToInt((y + 1.5f) / scale) != worldY - bottom;
                    }
                    color.a = 255;
                    prior = worldX;
                }
                uint noise = unchecked((uint)(worldX * 73856093 ^ worldY * 19349663 ^ (x / 2 * 7919 + y / 2 * 7001)));
                noise = unchecked(noise * 1664525u + 1013904223u);
                Color pixel = (Color)color * (.91f + (noise >> 28) * .012f);
                pixel.a = 1;
                pixels[y * width + x] = border || lower || upper ? (Color)new Color32(255, 223, 145, 255) : pixel;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        Landmarks(true, permits);
        HideSpare();
    }

    /// <summary>在同一投影上复用地物图标和选中框。</summary>
    internal void Pin(WorldTile tile, Sprite sprite, int width, bool selected = false)
    {
        if (tile == null || tile.x < left || tile.x >= left + columns || tile.y < bottom || tile.y >= bottom + rows) return;
        if (sprite != null) Stamp(sprite, tile.x + .5f, tile.y + .5f, width, width, .5f);
        if (!selected) return;
        float span = (width + 6) / scale;
        Mark(new Rect(tile.x + .5f - span / 2, tile.y + .5f - span / 2, span, span));
    }

    private void Terrain(FamilyFarmData farms, bool terrainOnly)
    {
        nextTerrain = Time.unscaledTime + 1;
        const int resolution = 4;
        int width = columns * resolution, height = rows * resolution;
        EnsureTexture(width, height);
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
        {
            var tile = World.world.GetTile(x + left, y + bottom);
            Color color = tile == null ? Style.Dusk : (Color)tile.getColor();
            if (terrainOnly) color *= .84f;
            bool retired = tile != null && farms?.Retiring.ContainsKey(tile.tile_id) == true;
            bool field = tile?.Type.farm_field == true;
            bool crop = !terrainOnly && tile?.building?.asset.wheat == true;
            bool ready = crop && FamilyCropCalendar.Ready(tile.building);
            if (retired) color = Style.Health;
            else if (field) color = new Color32(147, 93, 51, 255);
            uint seed = unchecked((uint)((x + left) * 73856093 ^ (y + bottom) * 19349663));
            for (int dy = 0; dy < resolution; dy++)
            for (int dx = 0; dx < resolution; dx++)
            {
                int index = (y * resolution + dy) * width + x * resolution + dx;
                seed = unchecked(seed * 1664525u + 1013904223u);
                float light = .92f + (seed >> 28) * .008f;
                if (field && dy == 0) light *= .65f;
                Color pixel = color * light;
                if (crop && !retired && dx % 2 == 1 && dy > 0)
                    pixel = (ready ? (Color)new Color32(255, 202, 67, 255) : (Color)new Color32(145, 204, 78, 255)) * (.5f + dy * .2f);
                pixel.a = 1;
                pixels[index] = pixel;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
    }

    private void EnsureTexture(int width, int height)
    {
        if (texture == null || texture.width != width || texture.height != height)
        {
            if (texture != null) Destroy(texture);
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Cultiway.CivicMap" };
            ground.texture = texture;
            pixels = new Color32[width * height];
        }
    }

    private void Stamp(Sprite sprite, float x, float y, float w, float h, float pivot)
    {
        if (used == figures.Count) figures.Add(Block(transform, "Figure", 0, 0, 1, 1, Color.white));
        var image = figures[used++];
        image.gameObject.SetActive(true);
        image.sprite = sprite;
        Place(image.rectTransform, (x - left) * scale - w / 2, size.y - (y - bottom) * scale - h * (1 - pivot), w, h);
    }

    private void Mark(Rect box)
    {
        for (int i = 0; i < 4; i++)
        {
            if (marks == corners.Count)
            {
                var corner = CivicArt.Panel(transform, "Corner", 8, 8);
                Block(corner, "Across", 0, 0, 8, 2, Style.Gold);
                Block(corner, "Down", 0, 0, 2, 8, Style.Gold);
                corners.Add(corner);
            }
            bool right = i % 2 == 1, top = i < 2;
            var mark = corners[marks++];
            mark.gameObject.SetActive(true);
            mark.SetAsLastSibling();
            Place(mark, ((right ? box.xMax : box.xMin) - left) * scale - (right ? 8 : 0),
                size.y - ((top ? box.yMax : box.yMin) - bottom) * scale - (top ? 0 : 8), 8, 8);
            mark.localScale = new Vector3(right ? -1 : 1, top ? 1 : -1, 1);
        }
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.dragging || scale <= 0 || data.button != PointerEventData.InputButton.Left || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                ground.rectTransform, data.position, data.pressEventCamera, out var local)) return;
        Vector2 pos = (local + size / 2) / scale;
        var tile = World.world.GetTile(left + Mathf.FloorToInt(pos.x), bottom + Mathf.FloorToInt(pos.y));
        if (tile != null) select?.Invoke(tile);
    }

    private void OnDisable()
    {
        nextTerrain = 0;
        foreach (var image in figures) image.sprite = null;
    }
    private void OnDestroy() { if (texture != null) Destroy(texture); }
}
