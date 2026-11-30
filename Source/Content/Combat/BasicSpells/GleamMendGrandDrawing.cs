using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class GleamMendDrawing
{
    /// <summary>巨翼画布和地影共用的画格大小。</summary>
    private const int GrandSize = 288, GrandDensity = 8;

    /// <summary>灯列用深绿和青铜定轮廓，琥珀只露在分开的灯翼。</summary>
    private const string LampEdge = "#142D31", LampStem = "#369C85", LampRib = "#92E8C1";

    /// <summary>俯视地面上的翼脉，与真实光萤挂点相连的空中翼片。</summary>
    private PixelWorldCanvas grandTrace, grandWings;

    /// <summary>回血后留出合翼的完整一拍，空收仍然快速回落。</summary>
    /// <param name="healed">是否实际回血。</param>
    /// <param name="scale">本次画面大小倍率。</param>
    internal static float Fade(bool healed, float scale) => healed ? (scale > 1f ? 1.50f : .26f) : .14f;

    /// <summary>尺寸回到普通光萤时收回大画稿。</summary>
    private void DisposeGrandDrawing()
    {
        grandTrace?.Dispose();
        grandWings?.Dispose();
        grandTrace = grandWings = null;
    }

    /// <summary>地影从掌侧向实际航路展开。双翼在离地后逐段抬高，触身后折向真实回血的位置。</summary>
    /// <param name="gleam">实际萤身位置。</param>
    /// <param name="forward">沿实际轨迹的朝向。</param>
    /// <param name="clock">翻翼取样时点。</param>
    /// <param name="gather">准备完成的比例。</param>
    /// <param name="flight">实际飞行进度，离手前为负数。</param>
    /// <param name="scale">当前画面大小倍率。</param>
    /// <param name="age">进入收尾后的秒数，仍活动时为负数。</param>
    /// <param name="healed">是否已经确认实际回血。</param>
    /// <param name="touch">实际接触点。</param>
    private void DrawGrandWings(Vector3 gleam, Vector3 forward, float clock, float gather, float flight, float scale,
        float age, bool healed, Vector3 touch)
    {
        if (scale <= 1f)
        {
            DisposeGrandDrawing();
            return;
        }
        grandTrace ??= new PixelWorldCanvas(root, "萤合巨相 · 地面翼影", RenderSortingLayerNames.Objects_4,
            -90, GrandSize, GrandSize, GrandDensity);
        grandWings ??= new PixelWorldCanvas(root, "萤合巨相 · 翻翼", RenderSortingLayerNames.EffectsTop_5,
            0, GrandSize, GrandSize, GrandDensity);
        Vector2 heading = new(forward.x, forward.y);
        if (heading.sqrMagnitude < .0001f) heading = Vector2.right;
        heading.Normalize();
        Vector2 across = new(-heading.y, heading.x);
        age = Max(0f, age);
        float fade = Fade(healed, scale);
        float close = SmoothStep(0f, 1f, age / fade);
        float span = Min(8.8f, Pow(scale - 1f, .65f) * 3.25f);
        float open = SmoothStep(.18f, 1f, gather) * (1f - close);
        float lift = SmoothStep(.26f, 1f, InverseLerp(.04f, .68f, flight));
        Vector3 joint = healed ? Vector3.Lerp(gleam, touch, SmoothStep(0f, 1f, age / .12f)) : gleam;
        Vector2 centre = (Vector2)joint;
        grandTrace.Place(centre, false);
        grandWings.Place(centre, false);
        grandTrace.Clear();
        grandWings.Clear();

        Vector2 PixelAt(Vector2 position, float height = 0f)
        {
            Vector2 local = (position - centre + Vector2.up * height) * GrandDensity;
            return new Vector2(GrandSize * .5f + local.x, GrandSize * .5f - local.y);
        }

        Vector2 anchor = PixelAt(centre);
        if (flight >= 0f)
        {
            Vector2 start = PixelAt(Vector2.Lerp(Launch, joint, close));
            grandTrace.Bar(start, anchor, 2.2f + span * .28f, LampEdge, .78f * (1f - close));
            grandTrace.Bar(start, anchor, 1.4f, LampRib, .9f * (1f - close));
        }

        for (int side = -1; side <= 1; side += 2)
        {
            float beat = Sin(clock * 22f + side * .9f);
            float width = span * open * (.84f + .16f * beat);
            float height = span * open * lift * (.59f + .20f * beat);
            Vector2 root = PixelAt(centre, joint.z);
            Vector2 At(float back, float outward, float raised) => PixelAt(
                centre - heading * (back * span * open) + across * (outward * width * side),
                joint.z + raised * height);

            Vector2 outerJoint = At(.34f, .48f, .6f);
            Vector2 foreTip = At(.17f, .98f, 1f);
            Vector2 edgeNotch = At(.61f, .79f, .72f);
            Vector2 hindTip = At(.95f, .78f, .54f);
            Vector2 tail = At(.75f, .26f, .12f);
            float ink = 1f - close;
            grandTrace.Poly(LampEdge, .62f * ink, anchor,
                PixelAt(centre - heading * (span * open * .22f) + across * (side * width)),
                PixelAt(centre - heading * (span * open * .85f) + across * (side * width * .64f)));
            grandWings.Poly(Rim, ink, root, At(-.09f, .35f, .33f), foreTip, edgeNotch, hindTip, tail);
            grandWings.Poly(Shade, ink, root, outerJoint, edgeNotch, hindTip, tail);
            grandWings.Poly(Honey, ink, root, At(-.06f, .36f, .32f), At(.18f, .92f, .98f),
                edgeNotch, outerJoint);
            grandWings.Poly(beat > 0f ? WingLight : Honey, ink, root, outerJoint,
                At(.88f, .71f, .52f), At(.68f, .30f, .15f));
            grandWings.Bar(root, outerJoint, 1.1f, Shoulder, .88f * ink);
            grandWings.Bar(outerJoint, Vector2.Lerp(outerJoint, foreTip, .82f), .8f, WingLight, ink);
            grandWings.Bar(outerJoint, Vector2.Lerp(outerJoint, hindTip, .72f), .7f, Rim, ink);
        }
        if (healed) DrawHealingLanterns(touch, centre, scale, fade, age);
        grandTrace.Publish();
        grandWings.Publish();
    }
    /// <summary>每处实际回血点先开近灯，再展开外层灯列，最后由外向内落回。</summary>
    /// <param name="touch">实际回血的位置。</param>
    /// <param name="canvasOrigin">当帧画布的地图中心。</param>
    /// <param name="scale">巨相当前画面大小。</param>
    /// <param name="fade">合翼到散尽的总时间。</param>
    /// <param name="age">触身并恢复生命后经过的世界秒数。</param>
    private void DrawHealingLanterns(Vector3 touch, Vector2 canvasOrigin, float scale, float fade, float age)
    {
        Vector2 point = (Vector2)touch;
        Vector2 approach = (point - (Vector2)Launch).normalized;
        if (approach.sqrMagnitude < .001f) approach = Vector2.right;
        Vector2 lateral = new(-approach.y, approach.x);
        float size = Clamp(Pow(scale - 1f, .5f) / 1.73f, 0f, 1.25f);

        Vector2 PixelAt(Vector2 position, float height = 0f)
        {
            Vector2 delta = (position - canvasOrigin + Vector2.up * height) * GrandDensity;
            return new Vector2(GrandSize * .5f + delta.x, GrandSize * .5f - delta.y);
        }

        Vector2 anchor = PixelAt(point);
        for (int index = 0; index < 4; index++)
        {
            bool outer = index >= 2;
            int side = index % 2 == 0 ? -1 : 1;
            float delay = outer ? .23f : .025f;
            float growth = SmoothStep(0f, 1f, InverseLerp(delay, delay + .27f, age));
            float fall = SmoothStep(0f, 1f, InverseLerp(outer ? .91f : 1.17f, fade, age));
            if (growth <= 0f || fall >= 1f) continue;

            float spread = growth * (1f - fall * .73f) * size;
            float reach = (outer ? 7.1f : 3.1f) * side;
            Vector2 basePosition = point + (approach * reach + lateral * (outer ? -1.2f : .72f)) * spread;
            float height = (outer ? (side > 0 ? 8.3f : 6.1f) : (side > 0 ? 3.1f : 4.15f)) * spread;
            Vector2 foot = PixelAt(basePosition);
            Vector2 crown = PixelAt(basePosition, height);
            float ink = 1f - fall;
            float wing = (outer ? 14f : 8.8f) * size * growth * (1f - fall);

            // 地面的成对支线把前后灯脚接回这次回血的位置。
            Vector2 rib = PixelAt(Vector2.Lerp(point, basePosition, .56f) + lateral * (outer ? -.9f : .44f) * spread);
            grandTrace.Bar(anchor, rib, 3.8f * spread, LampEdge, .90f * ink);
            grandTrace.Bar(rib, foot, 3.8f * spread, LampEdge, .90f * ink);
            grandTrace.Bar(anchor, rib, 1.5f * spread, LampRib, .91f * ink);
            grandTrace.Bar(rib, foot, 1.5f * spread, LampRib, .91f * ink);
            grandTrace.Disc(foot, 8.6f * spread, 4.3f * spread, LampEdge, .96f * ink);
            grandTrace.Disc(foot, 4.8f * spread, 2.0f * spread, Honey, ink);

            // 灯架两侧留空，灯翼分开，只把暖色压在两片朝内的折面上。
            grandWings.Poly(LampEdge, ink, foot + new Vector2(-6.0f, 0f) * spread,
                crown + new Vector2(-wing * .48f, wing * .27f), crown + new Vector2(wing * .48f, wing * .27f),
                foot + new Vector2(6.0f, 0f) * spread);
            Vector2 inward = Vector2.Lerp(foot, crown, .64f);
            grandWings.Bar(foot, inward + Vector2.left * (wing * .16f), 2.3f * spread, LampStem, ink);
            grandWings.Bar(inward + Vector2.left * (wing * .16f), crown, 1.4f * spread, LampRib, ink);
            for (int flap = -1; flap <= 1; flap += 2)
            {
                Vector2 At(float x, float y) => crown + new Vector2(x * flap, y) * wing;
                grandWings.Poly(LampEdge, ink, At(.03f, .23f), At(.24f, -.51f), At(1.12f, -.85f),
                    At(.93f, -.16f), At(.52f, .40f), At(.26f, .3f));
                grandWings.Poly(LampStem, ink, At(.18f, .17f), At(.32f, -.38f), At(.98f, -.69f),
                    At(.74f, .05f), At(.47f, .29f));
                grandWings.Poly(Honey, ink, At(.23f, .05f), At(.4f, -.38f), At(.8f, -.57f), At(.59f, -.09f));
                grandWings.Bar(At(.34f, -.02f), At(.68f, -.39f), 1.25f * spread, WingLight, ink);
            }
        }
    }
}
