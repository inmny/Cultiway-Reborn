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
    internal void Bind(City city, WorldTile focus, int span, long? household = null, IEnumerable<Actor> subjects = null)
    {
        if (focus == null) return;
        int width = Mathf.Clamp(span, 16, 88);
        int height = Mathf.RoundToInt(width * size.y / size.x);
        int x0 = Mathf.Clamp(focus.x - width / 2, 0, Mathf.Max(0, MapBox.width - width));
        int y0 = Mathf.Clamp(focus.y - height / 2, 0, Mathf.Max(0, MapBox.height - height));
        bool moved = left != x0 || bottom != y0 || columns != width || rows != height;
        (left, bottom, columns, rows) = (x0, y0, width, height);
        scale = size.x / width;
        used = marks = 0;
        ink.Begin();
        ink.ProjectLocal(new Vector2(left, bottom), scale);
        var farms = city == null ? null : FamilyFarmService.Get(city);
        if (moved || Time.unscaledTime >= nextTerrain || texture == null) Terrain(farms);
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
        // 由远至近摆放，避免前排被后排覆盖。
        for (int y = bottom + rows - 1; y >= bottom; y--)
        for (int x = left; x < left + columns; x++)
        {
            var tile = World.world.GetTile(x, y);
            var building = tile?.building;
            if (building == null || building.current_tile != tile) continue;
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
            float h = w * sprite.rect.height / sprite.rect.width;
            Stamp(sprite, x + .5f, y + .5f, w, h, sprite.pivot.y / sprite.rect.height);
        }
        if (city != null || subjects != null)
        {
            int people = 0;
            foreach (var actor in subjects ?? city.units)
            {
                var pos = actor.current_position;
                if (!actor.isAlive() || pos.x < left || pos.x >= left + columns || pos.y < bottom || pos.y >= bottom + rows) continue;
                var frame = ActorPortraitStage.Frame(actor);
                if (frame == null) continue;
                float h = Mathf.Clamp(scale * 1.75f, 6, 24);
                Stamp(frame, pos.x, pos.y, h * frame.rect.width / frame.rect.height, h, .12f);
                if (++people == 48) break;
            }
        }
        for (int i = used; i < figures.Count; i++) figures[i].gameObject.SetActive(false);
        for (int i = marks; i < corners.Count; i++) corners[i].gameObject.SetActive(false);
    }

    /// <summary>铁路中心和轨道使用同一投影。</summary>
    internal void Route(IEnumerable<int> path, Color tint) => ink.Path(path, tint);

    private void Terrain(FamilyFarmData farms)
    {
        nextTerrain = Time.unscaledTime + 1;
        const int resolution = 4;
        int width = columns * resolution, height = rows * resolution;
        if (texture == null || texture.width != width || texture.height != height)
        {
            if (texture != null) Destroy(texture);
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Cultiway.CivicMap" };
            ground.texture = texture;
            pixels = new Color32[width * height];
        }
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
        {
            var tile = World.world.GetTile(x + left, y + bottom);
            Color color = tile == null ? Style.Dusk : (Color)tile.getColor();
            bool retired = tile != null && farms?.Retiring.ContainsKey(tile.tile_id) == true;
            bool field = tile?.Type.farm_field == true;
            bool crop = tile?.building?.asset.wheat == true;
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
        if (scale <= 0 || data.button != PointerEventData.InputButton.Left || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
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
