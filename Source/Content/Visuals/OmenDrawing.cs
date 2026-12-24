using Cultiway.Content.Artifacts;
using Cultiway.Core.Visuals;
using UnityEngine;
using static Cultiway.Content.Visuals.CultivationInk;

namespace Cultiway.Content.Visuals;

/// <summary>地面脉络、上升的气柱、实物投影共用空间位置和时钟。只读已确认的世界状态。</summary>
internal static partial class OmenDrawing
{
    private static readonly Color Gold = new(1, .85f, .49f);
    private static Color Fade(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

    internal static void Draw(MapSpriteEffects pen, MapSpriteEffects above)
    {
        var world = OpportunityWorld.Current;
        var manager = ModClass.I.SubWorldManager;
        double now = World.world.getCurWorldTime();
        float t = (float)(now % 6283.1853);
        Atmosphere(pen, above, world, t, false);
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
            if ((site.Published || site.Lot > 0) && !site.Finished && manager != null)
                Expedition(above, site, t);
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

    /// <summary>远景只画区域、显露的门和正在移动的人。取镜头宽度调笔触，不取用角色或地块的新随机数。</summary>
    internal static void Horizon(MapSpriteEffects pen, OpportunityWorld world, float t)
    {
        float scale = Mathf.Clamp(World.world.camera.orthographicSize / 36f, 1.25f, 4.5f);
        var manager = ModClass.I.SubWorldManager;
        Atmosphere(pen, pen, world, t, true);
        // 兴盛的学脉以两页金简记在真实授业地。仅在开宗和年度复核时重建目录。
        foreach (int marker in world.Beacons)
        {
            var point = World.world.tiles_list[marker];
            Vector2 center = new Vector2(point.x + .5f, point.y + .5f) + Vector2.up * scale * 3;
            if (!SpatialVisualEffects.IsRelevant(center, 24, true)) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                float angle = side * (18 + 5 * Mathf.Sin(1.5f * t));
                for (int row = 0; row < 4; row++)
                {
                    Vector2 offset = new(side * (1.45f + .06f * row), row * .59f);
                    pen.Add(Stream, center + offset * scale, new Vector2(3.3f, .7f) * scale,
                        Fade(Gold, .96f), Quaternion.Euler(0, 0, angle));
                }
            }
            pen.Stamp(Star, center + Vector2.up * (3 + .45f * Mathf.Sin(t * 2)) * scale, scale * 2, Gold);
        }
        int budget = 48;
        foreach (var tide in world.Regions.Values)
        {
            if (tide.Peak < 6 && tide.Scar < 2 && tide.Dry < 12) continue;
            var tile = World.world.tiles_list[tide.Tile];
            Vector2 p = new(tile.x + .5f, tile.y + .5f);
            if (!SpatialVisualEffects.IsRelevant(p, 32, true)) continue;
            if (budget-- <= 0) break;
            if (tide.Scar >= 2 || tide.Dry >= 12)
            {
                Color trace = tide.Scar >= 2 ? new Color(.7f, .17f, .15f) : new Color(.94f, .69f, .37f);
                for (int j = 0; j < 9; j++)
                    Arc(pen, p, scale * 5, .71f, j * .698f - t * .08f, .28f, 4, scale * 1.1f, Fade(trace, .77f));
                if (tide.Peak < 6) continue;
            }
            var color = tide.Peak == tide.Loss ? new Color(1, .33f, .21f) :
                tide.Peak == tide.Wild ? new Color(.81f, .51f, 1) : new Color(.30f, 1, .74f);
            float radius = Mathf.Clamp((float)tide.Peak, 9, 22);
            if (tide.Downstream >= 0)
            {
                var end = World.world.tiles_list[tide.Downstream];
                Vector2 line = new Vector2(end.x + .5f, end.y + .5f) - p;
                for (int i = 0; i < 12; i++)
                {
                    float u = Mathf.Repeat(i / 12f + t * .28f, 1);
                    var at = p + line * u + Vector2.Perpendicular(line) * (.08f * Mathf.Sin(u * Mathf.PI * 2));
                    pen.Stamp(Stream, at, scale * 1.52f, Fade(color, .83f * Mathf.Sin(u * Mathf.PI)), Mathf.Atan2(line.y, line.x) * 57.3f);
                }
            }
            for (int j = 0; j < 12; j++)
            {
                float u = Mathf.Repeat(.083333f * j + t * .095f, 1);
                var pos = p + Orbit(j * 2.4f + t * .29f, radius * u, .72f);
                float a = Mathf.Sin(u * Mathf.PI);
                pen.Stamp(CultivationInk.Cloud, pos, scale * 4, Fade(color, a * .57f));
                pen.Stamp(Element(tide.Element), pos, scale * 1.15f, Fade(Color.white, a * .82f));
            }
        }
        foreach (var site in world.Sites.Values)
        {
            if (site.Lot > 0 && !site.Finished) Expedition(pen, site, t, scale);
            if (!site.Published || site.Closed) continue;
            var tile = site.Ground;
            var pos = new Vector2(tile.x + .5f, tile.y + .5f);
            if (!SpatialVisualEffects.IsRelevant(pos, 64, true)) continue;
            Color tone = Color.Lerp(Gold, ElementColor(site.Element), .42f);
            for (int j = 0; j < 3; j++)
                Arc(pen, pos, scale * (4 + j * .4f), .63f, t * .6f + j * 2.0944f, 1.7f, 10, scale * 1.9f, Fade(tone, .85f));
            var top = pos + Vector2.up * (6f + Mathf.Sin(t) * .5f) * scale;
            for (int i = -2; i <= 2; i++)
                pen.Add(Stream, (pos + top) * .5f + Vector2.right * scale * i * .39f,
                    new Vector2(scale * (6.5f - Mathf.Abs(i)), scale * .61f), Fade(i == 0 ? Color.white : tone, .84f), Quaternion.Euler(0, 0, 90));
            pen.Stamp(Star, top, scale * 4f, Gold);
            if (site.HasItem && ArtifactAppearanceRenderer.GetWorldSprite(site.Treasure) is { } relic)
                pen.Add(relic, top, scale * 4.6f / Mathf.Max(.01f, relic.bounds.size.magnitude), Color.white);
            foreach (var report in site.Reports)
            {
                var person = World.world.units.get(report.Key);
                if (person?.data == null || !person.isAlive() || manager.IsAway(person) || !site.Travelling.Contains(person.id)) continue;
                Vector2 here = person.current_position;
                Color team = person.kingdom?.getColor()?.getColorText() ?? tone;
                pen.Stamp(Star, here, scale * 1.9f, Color.white);
                pen.Stamp(Pill, here, scale * 1.1f, team);
                var delta = pos - here;
                for (int j = 0; j < 4; j++)
                {
                    float u = Mathf.Repeat(j * .25f + t * .52f, 1);
                    pen.Stamp(Stream, here + delta * u, scale, Fade(Gold, .85f * (1 - u)), Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                }
            }
        }
        foreach (var row in world.Chosen)
        {
            Actor actor = World.world.units.get(row.Key);
            if (actor?.data != null && actor.isAlive() && !manager.IsAway(actor))
                pen.Stamp(Star, actor.current_position, scale * (1.9f + .45f * Mathf.Sin(t * 2)), Gold);
        }
    }

    private static void Expedition(MapSpriteEffects pen, OpportunityWorld.Site site, float t, float scale = 1)
    {
        var manager = ModClass.I.SubWorldManager;
        bool surface = site.Lot > 0;
        var space = surface ? null : manager.Get(site.Space);
        if (!surface && (space == null || !SpatialVisualEffects.IsRelevant(manager.WorldBounds(site.Space).center, space.MapData.Width))) return;
        Vector2 origin = surface ? Vector2.zero : manager.WorldBounds(site.Space).min;
        bool Point(long id, out Vector2 p)
        {
            p = default;
            if (surface)
            {
                var person = World.world.units.get(id);
                if (person?.data == null || !person.isAlive() || manager.IsAway(person)) return false;
                p = person.current_position + Vector2.up * 1.6f;
                return true;
            }
            if (id <= 0 || !manager.TryGetVisitor(id, out var world, out var local) || world != site.Space || !space.TryGetActor(local, out var actor)) return false;
            p = origin + actor.GetComponent<Core.Components.Position>().v2 + Vector2.up * 1.6f;
            return true;
        }
        void Thread(long from, long to, Color ink)
        {
            if (!Point(from, out var a) || !Point(to, out var b)) return;
            var delta = b - a;
            if (delta.sqrMagnitude > 225) return;
            for (int j = 0; j < 6; j++)
            {
                float u = Mathf.Repeat(t * .6f + j / 6f, 1);
                var path = Vector2.Lerp(a, b, u) + Vector2.up * (.65f * Mathf.Sin(u * Mathf.PI));
                pen.Stamp(Stream, path, .45f, Fade(ink, .73f), Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            pen.Stamp(Star, a, .75f, ink);
            pen.Stamp(Star, b, .75f, ink);
        }
        foreach (var pair in site.Agreements)
            if (pair.Defector == 0) Thread(pair.Bearer, pair.Reader, new Color(.48f, 1, .92f));
        Thread(site.Raider, site.Target, new Color(1, .36f, .16f));
        if (surface)
        {
            Vector2 seat;
            bool free = site.DroppedAt >= 0 && site.HasItem;
            if (free)
            {
                var tile = World.world.tiles_list[site.DroppedAt];
                seat = new Vector2(tile.x + .5f, tile.y + .5f);
            }
            else if (!Point(site.Keeper, out seat)) return;
            else seat += Vector2.up * 1.6f;
            seat += Vector2.up * (.24f * Mathf.Sin(3 * t));
            pen.Stamp(RealmSeal(2), seat, 2.8f * scale, Gold);
            var piece = Nature.NaturalPictures.HarvestSite(new Crafting.NaturalForm(site.NaturalCode), false, 1);
            if (piece != null) pen.Add(piece, seat, 2.1f * scale / Mathf.Max(.01f, piece.bounds.size.y), Color.white);
            return;
        }
        if (site.DroppedAt >= 0 && site.HasItem && ArtifactAppearanceRenderer.GetWorldSprite(site.Treasure) is { } icon)
        {
            Vector2 ground = origin + (Vector2)space.GetTileCenter(site.DroppedAt);
            pen.Stamp(RealmSeal(2), ground, 2.8f, Gold);
            pen.Add(icon, ground + Vector2.up * .7f, 2 / Mathf.Max(.01f, icon.bounds.size.magnitude), Color.white);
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
