using Cultiway.Content.Artifacts;
using Cultiway.Core.Visuals;
using UnityEngine;
using static Cultiway.Content.Visuals.CultivationInk;

namespace Cultiway.Content.Visuals;

/// <summary>地面脉络、上升的气柱、实物投影共用空间位置和时钟。只读已确认的世界状态。</summary>
internal static class OmenDrawing
{
    private static readonly Color Gold = new(1, .85f, .49f);
    private static Color Fade(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

    internal static void Draw(MapSpriteEffects pen, MapSpriteEffects above)
    {
        var world = OpportunityWorld.Current;
        var manager = ModClass.I.SubWorldManager;
        double now = World.world.getCurWorldTime();
        float t = (float)(now % 6283.1853);
        foreach (var pair in world.Chosen)
        {
            var actor = World.world.units.get(pair.Key);
            if (actor?.data == null || !actor.isAlive() || actor.isInsideSomething() || manager?.IsAway(actor) == true) continue;
            Vector2 position = actor.current_position;
            if (!SpatialVisualEffects.IsRelevant(position, 5)) continue;
            float turn = t * 1.5f + pair.Key % 17;
            Color ink = Color.Lerp(ElementColor(pair.Value.Element), Gold, .52f);
            Arc(above, position, 1.46f, .42f, turn, 4.8f, 15, .38f, Fade(ink, .72f));
            var apex = position + Vector2.up * (2.9f + .21f * Mathf.Sin(turn));
            above.Stamp(Star, apex, .94f, Fade(Gold, .86f));
            for (int i = 0; i < 5; i++)
                above.Stamp(Element(pair.Value.Element), apex + Orbit(turn + i * 1.256637f, .81f, .6f), .27f, Fade(ink, .89f));
        }
        foreach (var tide in world.Regions.Values)
        {
            if (tide.Peak < 6) continue;
            var tile = World.world.tiles_list[tide.Tile];
            Vector2 center = new(tile.x + .5f, tile.y + .5f);
            if (!SpatialVisualEffects.IsRelevant(center, 22)) continue;
            Color ink = tide.Peak == tide.Loss ? new Color(.92f, .32f, .21f) :
                tide.Peak == tide.Wild ? new Color(.65f, .49f, 1) : new Color(.38f, 1, .83f);
            float power = Mathf.Clamp01((float)tide.Peak / 24);
            for (int i = 0; i < 30; i++)
            {
                float x = Mathf.Repeat(i * 7.37f + t * .7f, 32) - 16;
                float y = Mathf.Sin(.32f * x + t * .4f) * 2 + Mathf.Sin(i * 12.3f) * 4;
                float a = (1 - Mathf.Abs(x) / 16) * power;
                pen.Stamp(CultivationInk.Cloud, center + new Vector2(x, y), 3 + i % 5, Fade(ink, .33f * a));
                pen.Stamp(Element(tide.Element), center + new Vector2(x, y + 1), .4f + i % 3 * .16f, Fade(ink, a));
            }
        }
        foreach (var site in world.Sites.Values)
        {
            if (site.Prepared || site.Closed || site.Charge < .6) continue;
            var tile = site.Ground;
            Vector2 p = new(tile.x + .5f, tile.y + .5f);
            float age = site.Published ? (float)(now - site.Opening) : -1;
            float amount = Mathf.Clamp01(((float)site.Charge - .6f) * 2.5f);
            if (SpatialVisualEffects.IsRelevant(p, 19))
                Bloom(pen, above, p, site, t, age, amount, false);
            if (!site.Published || manager == null) continue;
            foreach (var space in manager.Worlds)
                if (space.InstanceId == site.Space)
                {
                    Vector2 local = manager.WorldBounds(site.Space).min + (Vector2)space.GetTileCenter(site.Core);
                    if (!SpatialVisualEffects.IsRelevant(local, 15)) break;
                    float localTime = (float)(space.Clock.LocalTime % 6283.1853);
                    foreach (long id in site.Attending)
                    {
                        if (!manager.TryGetVisitor(id, out long current, out long body) || current != site.Space ||
                            !space.TryGetActor(body, out var entity)) continue;
                        var pos = manager.WorldBounds(current).min + entity.GetComponent<Core.Components.Position>().v2;
                        float arc = (float)(id % 23) * .71f;
                        var color = Color.Lerp(ElementColor(site.Element), Gold, .6f);
                        Arc(above, pos, .86f, .48f, arc + localTime * 2, 5, 12, .26f, Fade(color, .9f));
                        for (int i = 0; i < 9; i++)
                        {
                            float u = Mathf.Repeat(i / 9f + localTime * .8f, 1);
                            Vector2 path = Vector2.Lerp(pos, local + Vector2.up * 3.1f, u);
                            path.x += Mathf.Sin(Mathf.PI * u) * Mathf.Cos(arc + u * 3) * 1.6f;
                            above.Stamp(Star, path, .22f + .23f * u, Fade(color, Mathf.Sin(Mathf.PI * u)));
                        }
                    }
                    Bloom(pen, above, local, site, localTime, -1, .6f + .4f * (float)site.Progress, true);
                    break;
                }
        }
    }

    private static void Bloom(MapSpriteEffects pen, MapSpriteEffects above, Vector2 center, OpportunityWorld.Site site,
        float t, float age, float power, bool inside)
    {
        float expand = age < 0 ? 0 : Mathf.Clamp01(age / 3f);
        float burst = Mathf.Sin(expand * Mathf.PI);
        float size = (inside ? 4f : 7f) * (1 + .45f * burst);
        float a = power * (age < 0 ? 1 : .38f + .62f * Mathf.Clamp01(1 - age / 12));
        Color ink = ElementColor(site.Element);
        Color light = Color.Lerp(ink, Color.white, .53f);
        var top = center + Vector2.up * (size * (.71f + .17f * burst) + .32f * Mathf.Sin(t * 2));
        pen.Stamp(RealmSeal(site.Rank), center, size * 1.5f, Fade(ink, .54f * a));
        for (int j = 0; j < 3; j++)
        {
            float theta = t * (j == 1 ? -.6f : .8f) + j * 2.0944f;
            Arc(pen, center, size * (1 - j * .14f), .52f, theta, 1.8f, 21, size * .18f, Fade(j == 1 ? Gold : light, .8f * a));
            pen.Stamp(Star, center + Orbit(theta + 1.8f, size * (1 - j * .14f), .52f), size * .17f, Fade(Gold, a));
        }
        for (int i = 0; i < 32; i++)
        {
            float f = Mathf.Repeat(i * .381966f + t * .31f, 1);
            float theta = i * 2.4f + f * 2.3f;
            var pos = Vector2.Lerp(center, top, f * f) + Orbit(theta, size * (1.4f - f * 1.32f));
            float alpha = a * Mathf.Sin(f * Mathf.PI);
            pen.Stamp(i % 4 == 0 ? Element(site.Element) : Star, pos, size * (.045f + .11f * f),
                Fade(i % 3 == 0 ? Gold : light, alpha), theta * 57);
        }
        for (int i = 0; i < 9; i++)
        {
            float x = (i - 4) * .23f + .19f * Mathf.Sin(i * 3 + t * 1.4f);
            float height = size * (.57f + .5f * burst + .21f * Mathf.Sin(i * 13 + t * 2));
            pen.Add(Stream, center + new Vector2(x, height * .55f), new Vector2(height, .10f + burst * .12f),
                Fade(i % 2 == 0 ? light : Gold, .35f * a), Quaternion.Euler(0, 0, 90));
        }
        for (int i = 0; i < 7; i++)
            pen.Stamp(CultivationInk.Cloud, top + Orbit(i * .8976f + t * .4f, size * .42f, .32f), size * .51f,
                Fade(i % 2 == 0 ? ink : light, .42f * a));
        if (site.HasItem && ArtifactAppearanceRenderer.GetWorldSprite(site.Treasure) is { } sprite)
        {
            float scale = size / Mathf.Max(.01f, sprite.bounds.size.magnitude);
            for (int j = 0; j < 8; j++)
            {
                float angle = j * .785398f + t * .5f;
                pen.Add(sprite, center + Orbit(angle, size * .80f, .5f) + Vector2.up * 1.4f, scale * .26f,
                    Fade(light, .77f * a), false, 32 * Mathf.Sin(angle));
            }
            above.Add(sprite, top, scale * .84f, Fade(Color.white, Mathf.Min(1, a * 1.8f)), false, 12 * Mathf.Sin(t));
        }
        else above.Stamp(Element(site.Element), top, size * .37f, Fade(light, a));
        if (burst > .01f) pen.Stamp(Star, top + Vector2.right * size * .27f, size * (.16f + burst * .33f), Fade(Gold, burst * .78f));
    }
}
