using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

/// <summary>只在仍有实物承托的地方显掌，余下的袖云没有判定。</summary>
internal static partial class OmenDrawing
{
    private static readonly PixelImage Palm = Ink(
        "...333333...", "..34444443..", ".3443333443.", "343322223343", "342233332243",
        "342341143243", "342341143243", "232233332232", ".2322222232.", "..23333332..", "...122221...");
    private static readonly PixelImage CloudCuff = Ink(
        "......344433...", "...3443222234..", "..342234443234.", ".34234322343243",
        "343242344232332", "233243322323321", ".122223333221..", "...11122221....");

    /// <summary>以实有建筑的中心为地面落点。每指依次屈伸，接地时手背下压，余亮沿地表散开。</summary>
    private static void Limbs(MapSpriteEffects floor, MapSpriteEffects sky, Sign sign, Vector2 foot, float phase, bool map)
    {
        var src = sign.Source;
        var offset = foot - new Vector2(src.X, src.Y);
        Core.SubWorlds.Runtime.SubWorldRuntime room = null;
        if (src.Space != 0 && !ModClass.I.SubWorldManager.TryGet(src.Space, out room)) return;
        var land = new OmenSpace(room);
        var body = sign.Body;
        var ink = Rite.Forms.TryGetValue(src.Path, out var row) ? row[0].Array.Tint :
            Ascent.Find(src.SystemId, src.Level) is { } plan ? inks[(int)plan.Pattern] : Gold;
        var shade = Color.Lerp(new Color(.09f, .05f, .19f), ink, .24f);
        var shine = Color.Lerp(ink, new Color(1, .96f, .78f), .6f);
        float reveal = SmoothStep(0, 1, (phase - sign.Timeline[0].Ready * .48f) * 6);
        float fade = SmoothStep(0, 1, (1 - phase) * 7);
        float alpha = reveal * fade;
        if (alpha <= 0) return;
        foreach (var pin in body.Pins)
        {
            if (pin.Gone || !land.Standing(pin.Cell, pin.Building, pin.Asset)) continue;
            Vector2 root = offset + land.Center(pin.Cell);
            int side = pin.Slot == 0 ? -1 : 1;
            float beat = Max(.4f, sign.Timeline[0].Ready) + .32f * (pin.Slot + 1) / 3;
            float elapsed = (phase - beat) * sign.Duration;
            bool landed = (body.Reached & (1 << pin.Slot)) != 0;
            float press = Exp(-elapsed * elapsed * 5);
            if (map)
            {
                sky.Stamp(Facet, root, landed ? 3.1f : 2, Fade(landed ? Gold : ink, alpha));
                continue;
            }
            Arc(floor, root, .83f + .25f * press, .48f, phase * 9, 5.8f, 17, .42f, Fade(ink, alpha));
            if (landed && elapsed is >= 0 and < .95f)
            {
                float reach = .84f + 2.95f * Sqrt(elapsed);
                Arc(floor, root, reach, .54f, -phase * 4, PI * 2, 34, .56f, Fade(shine, alpha * (1-elapsed)));
                for (int i = 0; i < 9; i++)
                    sky.Stamp(Facet, root + Orbit(i * 2.4f,reach*.8f,.54f) + Vector2.up * Sin(elapsed*PI),
                        .29f, Fade(Gold, alpha * (1-elapsed)), elapsed * 230);
            }
            if (pin.Slot == 2)
            {
                var brow = root + Vector2.up * (2.9f + 1.4f * reveal - press);
                Strand(sky, root, brow, .36f, Fade(shine, .58f*alpha));
                sky.Stamp(Iris, brow, 2.43f, Fade(shade,alpha));
                sky.Stamp(Iris, brow, 2.22f, Fade(shine,alpha));
                sky.Stamp(Facet, brow, .47f + .26f * press, Fade(landed ? Gold : ink,alpha));
                continue;
            }
            float time = phase * 12 + pin.Slot * .56f;
            float angle = side * (21 - 34 * press + Sin(time)*9);
            float size = (.4f + .6f * alpha) * (1 + .12f * press);
            var palm = root + new Vector2(side * (.36f * Sin(time) + reveal - .52f),
                1.68f + 2.2f * reveal - 2.66f * press + .36f * Sin(time*1.32f));
            var elbow = Vector2.Lerp(foot + Vector2.up * 3.54f, palm, .65f) + Vector2.down * 1.28f;
            var arm = palm - elbow;
            sky.Add(Stream, (elbow+palm)*.5f, new Vector2(arm.magnitude*1.4f,1.28f*size),
                Fade(ink,.75f*alpha), Quaternion.Euler(0,0,Atan2(arm.y,arm.x)*Rad2Deg));
            sky.Stamp(CloudCuff,elbow,2.03f*size,Fade(shine,alpha),angle*.5f);
            for (int j=0;j<5;j++)
            {
                bool thumb = j == 0;
                float u = thumb ? -.5f : (j-2.5f)*.27f;
                float spread = angle + side * (thumb ? 57 : -u * (28 + 22 * press));
                float tilt = Sin(time + j*.58f) * 10 + 24 * (1-reveal);
                float length = size * (thumb ? .86f : 1.28f - .19f*Abs(j-2)) * (1-.47f*press);
                Vector2 joint = palm + new Vector2(u*side,thumb ? -.14f : .38f)*size;
                for (int k=0;k<2;k++)
                {
                    float a = spread + side * tilt * k;
                    Vector2 section = new Vector2(-Sin(a*Deg2Rad),Cos(a*Deg2Rad))*length*.53f;
                    var rotation = Quaternion.Euler(0,0,a);
                    sky.Add(Night,joint+section*.5f,new Vector2(.41f*size,length*.81f),Fade(shade,alpha),rotation);
                    sky.Add(Night,joint+section*.5f,new Vector2(.29f*size,length*.68f),Fade(k==1?shine:ink,alpha),rotation);
                    joint += section;
                }
            }
            sky.Stamp(Palm,palm,1.6f*size,Fade(shade,alpha),angle);
            sky.Stamp(Palm,palm,1.43f*size,Fade(shine,alpha),angle);
            sky.Stamp(Star,palm,(.36f+.55f*press)*size,Fade(Gold,alpha),time*46);
        }
    }
}
