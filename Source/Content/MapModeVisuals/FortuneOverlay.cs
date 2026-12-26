using UnityEngine;

namespace Cultiway.Content.MapModeVisuals;

/// <summary>在主线程取得本月地运与城运底图。后台地图线程只读已完成的数组。</summary>
internal static class FortuneOverlay
{
    private static volatile Color32[] image;
    private static long month;
    private static double next;

    internal static void Clear() { image = null; next = 0; }

    internal static bool Publish()
    {
        var current = FortuneWorld.Current;
        double now = Time.unscaledTime;
        if (image != null && (month == current.Month || now < next)) return false;
        var tiles = World.world.tiles_list;
        var pixels = new Color32[tiles.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            var tile = tiles[i];
            var land = current.Land(tile);
            if (land == null) continue;
            bool vein = WorldboxGame.I.SpiritVeins.GetSectionAtTile(i) != null;
            float level = (float)land.Full;
            Color color = vein ? new Color(1f,.74f,.22f) : new Color(.12f,.82f,.69f);
            if (tile.zone?.city is { } city && current.Cities.TryGetValue(city.id, out var town))
            {
                color = Color.Lerp(color, new Color(.78f, .51f, 1f), vein ? .35f : .9f);
                level = (level + (float)town.Full) * .5f;
            }
            color = Color.Lerp(new Color(.08f,.1f,.21f),color,level);
            color.a = .48f + level * .49f;
            pixels[i] = color;
        }
        foreach (var site in OpportunityWorld.Current.Sites.Values)
        {
            if (site.Prepared || site.Closed || site.Charge < .65) continue;
            var tile = site.Ground;
            for (int y=-3;y<=3;y++)
            for (int x=-3;x<=3;x++)
                if (System.Math.Abs(x)+System.Math.Abs(y)<=3 && World.world.GetTile(tile.x+x,tile.y+y) is { } mark)
                    pixels[mark.tile_id] = new Color32(255,222,131,225);
        }
        month = current.Month;
        next = now + .5;
        image = pixels;
        return true;
    }

    internal static void Render(WorldTile tile, ref Color32 color)
    {
        var snapshot = image;
        if (snapshot != null && (uint)tile.tile_id < snapshot.Length) color = snapshot[tile.tile_id];
    }
}
