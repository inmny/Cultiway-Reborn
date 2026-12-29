using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>沿叶脉分开水光，中心留给真实经过的脚步。</summary>
    private static readonly PixelImage Pad = Ink(
        "....22222....","..233434332..",".24334343342.",".23443434432.",
        "2333434343332","2344344434432",".23344344332.","..223323322..","....22222....");
    private static readonly PixelImage Bud = Ink(
        "....4....","..3.4.3..","..43434..","243343342",".2443442.","..22322..");

    /// <summary>只读场中已成的支点、格子与在途生灵。未接通的水面不显示踏板。</summary>
    private static void Crossings(MapSpriteEffects floor, MapSpriteEffects above, OpportunityWorld world)
    {
        var manager = ModClass.I.SubWorldManager;
        long id = manager?.FocusedInstanceId ?? 0;
        Core.SubWorlds.Runtime.SubWorldRuntime room = null;
        if (id != 0 && !manager.TryGet(id, out room)) return;
        var land = new OpportunityWorld.OmenSpace(room);
        Vector2 offset = id == 0 ? default : manager.WorldBounds(id).min;
        double now = land.Time;
        LandmarksOfRise(floor, above, world, land, offset, now);
        // 渡口消散后，光仍随实际留在本界的花心起落，采走便一同熄灭。
        if (room != null)
            foreach (int anchor in room.Temporary)
            {
                if (!room.Resources.TryGetValue(anchor, out var node) || node.Recipe == null ||
                    !room.Buildings.TryGet(new Core.SubWorlds.Objects.LocalObjectId(anchor), out var plant)) continue;
                var at = offset + plant.GetComponent<Core.Components.Position>().v2;
                if (!SpatialVisualEffects.IsRelevant(at, 4)) continue;
                float bloom = SmoothStep(0, 1, 1 + (float)(now - node.ReadyAt) / 4);
                float life = Clamp01((float)(node.ExpiresAt - now) / 3);
                var bright = new Color(.99f, .46f, .37f);
                for (int i = 0; i < 7; i++)
                {
                    float phase = (float)(now % 300) * 1.6f + i * 2 * PI / 7;
                    float lift = Repeat(phase / (2 * PI), 1);
                    var p = at + new Vector2(Cos(phase) * (1.12f - .42f * lift), .12f + 1.8f * lift);
                    above.Stamp(i % 2 == 0 ? Star : Stream, p, .24f,
                        Fade(i % 2 == 0 ? Gold : bright, Sin(PI * lift) * bloom * life), phase * 20);
                }
            }
        foreach (var c in world.Crossings)
        {
            if (c.Space != id) continue;
            Vector2 site = offset + land.Center(c.Site);
            if (!SpatialVisualEffects.IsRelevant(site, 10)) continue;
            float age = (float)(now - c.Born);
            Color petal = new(1, .24f, .39f);
            if (!c.Closed && OpportunityWorld.HasAnchor(land, c))
            {
                for (int i = 0; i < 9; i++)
                {
                    float u = Repeat(age * .47f + i * .41f, 1);
                    var point = site + new Vector2(Sin(5 * u + i) * (1.22f - u), 1.4f + u * 2.1f);
                    above.Stamp(i % 3 == 0 ? Star : Stream, point, .27f, Fade(i % 2 == 0 ? Gold : petal, Sin(PI * u)), 119 + 66 * u);
                }
            }
            if (c.Hand > 0 && c.Paved < c.Placed && !c.Closed)
            {
                var next = offset + land.Center(c.Water[c.Paved]);
                float work = Clamp01((float)(now - c.Working));
                Arc(above, next, .83f, .54f, .5f, 6.28f * work, 14, .39f, Gold);
                above.Stamp(Star, next + Vector2.up * (.24f + .5f * work), .46f, Gold);
            }
            for (int j = c.Paved; j < c.Placed; j++)
            {
                int tile = c.Water[j];
                if (!OpportunityWorld.HasDeck(land, c, tile)) continue;
                Vector2 at = offset + land.Center(tile);
                float u = SmoothStep(.27f, 1, (age - (j + 1) * .58f) * 3);
                float sway = Sin(age * 3 - j * 1.7f);
                bool closing = c.Closed || c.Until - now < 1.4;
                var leaf = closing ? new Color(.82f,.49f,.19f) : new Color(.33f,.85f,.64f);
                floor.Stamp(Pad, at, 1.34f * u, leaf, sway * 7);
                var rim = at + new Vector2(.22f * sway, (j % 2 == 0 ? .39f : -.38f) * u);
                above.Stamp(Bud, rim, .58f * u, petal, sway * 12);
                above.Stamp(Star, rim + Vector2.up * .06f, .21f * u, Gold);
            }
            if (!c.Departed || c.Delivered) continue;
            if (!land.Locate(c, out var foot)) continue;
            var seed = offset + foot + Vector2.up * (.97f + .11f * Sin(age * 9));
            above.Stamp(Pill, seed, .39f, petal);
            above.Stamp(Star, seed + Vector2.up * .15f, .27f, Gold);
        }
    }
}
