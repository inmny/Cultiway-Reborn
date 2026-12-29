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
    private static void Crossings(MapSpriteEffects floor, MapSpriteEffects above, OpportunityWorld world, double now)
    {
        foreach (var c in world.Crossings)
        {
            Vector2 site = World.world.tiles_list[c.Site].posV3;
            if (!SpatialVisualEffects.IsRelevant(site, 10)) continue;
            float age = (float)(now - c.Born);
            Color petal = new(1, .24f, .39f);
            if (!c.Closed && World.world.tiles_list[c.Site].building?.id == c.Anchor)
            {
                for (int i = 0; i < 9; i++)
                {
                    float u = Repeat(age * .47f + i * .41f, 1);
                    var point = site + new Vector2(Sin(5 * u + i) * (1.22f - u), 1.4f + u * 2.1f);
                    above.Stamp(i % 3 == 0 ? Star : Stream, point, .27f, Fade(i % 2 == 0 ? Gold : petal, Sin(PI * u)), 119 + 66 * u);
                }
            }
            for (int j = 0; j < c.Placed; j++)
            {
                var tile = World.world.tiles_list[c.Water[j]];
                if (!world.HasDeck(c, tile)) continue;
                Vector2 at = tile.posV3;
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
            var fly = World.world.units.get(c.Messenger);
            if (fly?.data?.id != c.Messenger || !fly.isAlive() || ModClass.I.SubWorldManager.IsAway(fly)) continue;
            var seed = fly.current_position + Vector2.up * (.97f + .11f * Sin(age * 9));
            above.Stamp(Pill, seed, .39f, petal);
            above.Stamp(Star, seed + Vector2.up * .15f, .27f, Gold);
        }
    }
}
