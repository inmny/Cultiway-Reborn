using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.UnbindVigorCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>展劲巨相把肩上揭开的暖火折条展开成三段错落的折脊。</summary>
internal sealed partial class UnbindVigorDrawing
{
    /// <summary>成功解虚后的主体翻折和最后散尽的时点。</summary>
    internal const float GrandTurnTime = .36f, GrandPeelTime = .96f;
    /// <summary>两张画布使用相同坐标，地面留实影，立面沿肩头翻开。</summary>
    private const int GrandSize = 384, GrandDensity = 8;
    /// <summary>最高倍率限制在画布能完整容纳的范围，保持每格的像素密度。</summary>
    private const float GrandMaxScale = 9f;
    private PixelWorldCanvas grandGround, grandFold;

    /// <summary>分开地面路径与较高的折脊，使足迹留在人物脚下的地图平面。</summary>
    private void ClearGrand()
    {
        grandGround?.Dispose();
        grandFold?.Dispose();
        grandGround = null;
        grandFold = null;
    }

    /// <summary>先从发端向实际受术者画出地褶，再把折面沿胸肩向两侧和上方翻开。</summary>
    private void DrawGrand(Vector3 tip, in StripPose pose, Vector2 incoming, float gather, bool pressed,
        float settle, bool cleared, float scale)
    {
        grandGround ??= new PixelWorldCanvas(root, "展劲巨相 · 地褶", RenderSortingLayerNames.Objects_4,
            -108, GrandSize, GrandSize, GrandDensity);
        grandFold ??= new PixelWorldCanvas(root, "展劲巨相 · 暖火折脊", RenderSortingLayerNames.Objects_4,
            -58, GrandSize, GrandSize, GrandDensity);
        Vector3 handOrChest = pressed ? pose.Chest : tip;
        Vector2 centre = handOrChest;
        grandGround.Place(centre, false);
        grandFold.Place(centre, false);
        grandGround.Clear();
        grandFold.Clear();

        float age = Max(0f, settle);
        float rise = cleared ? SmoothStep(0f, 1f, age / GrandTurnTime) : 0f;
        float retreat = cleared ? SmoothStep(0f, 1f, InverseLerp(.36f, GrandPeelTime, age)) : 0f;
        float empty = !cleared && settle >= 0f ? 1f - Clamp01(age / EmptyTime) : 1f;
        float growth = Min(GrandMaxScale, scale);
        float opacity = SmoothStep(0f, 1f, gather) * empty * (1f - retreat);
        Vector2 axis = incoming;
        Vector2 sideAxis = new(-axis.y, axis.x);
        Vector2 floor = pressed ? (Vector2)pose.Foot : (Vector2)tip;
        float extension = growth * rise * (1f - retreat);
        Vector2 trail = floor - axis * (.48f + growth * .46f * (1f - .60f * retreat) + extension * .50f);
        float width = growth * Lerp(.17f, .52f, rise) * (1f - .52f * retreat);
        Vector2 heel = GrandPoint(trail, centre);
        Vector2 near = GrandPoint(floor, centre);
        Vector2 left = GrandPoint(floor - axis * .38f + sideAxis * width, centre);
        Vector2 right = GrandPoint(floor - axis * .38f - sideAxis * width, centre);
        Vector2 leftNotch = Vector2.Lerp(heel, left, .48f);
        Vector2 rightNotch = Vector2.Lerp(heel, right, .48f);
        grandGround.Poly(Soot, opacity * .90f, heel, leftNotch, left, near, right, rightNotch);
        grandGround.Poly(Coal, opacity, Vector2.Lerp(heel, near, .10f),
            Vector2.Lerp(left, near, .11f), near, Vector2.Lerp(right, near, .11f));
        grandGround.Poly(Ochre, opacity * .88f, Vector2.Lerp(heel, near, .30f),
            Vector2.Lerp(left, near, .37f), near, Vector2.Lerp(right, near, .37f));
        grandGround.Bar(Vector2.Lerp(heel, near, .10f), near, 2.4f, Gold, opacity);
        if (cleared)
        {
            // 压肩点仍是暗褶的窄口，外缘展开的折影随立面一起退回。
            Vector2 lip = GrandPoint(floor + axis * (extension * .64f), centre);
            Vector2 upper = GrandPoint(floor + axis * (extension * .36f) + sideAxis * width * .54f, centre);
            Vector2 lower = GrandPoint(floor + axis * (extension * .36f) - sideAxis * width * .54f, centre);
            grandGround.Poly(Soot, opacity * rise * .82f, near, upper, lip, lower);
            grandGround.Poly(Ember, opacity * rise * .66f, near, Vector2.Lerp(upper, lip, .14f),
                Vector2.Lerp(near, lip, .73f));
        }

        Vector3 contact = cleared ? pose.Shoulder : handOrChest;
        for (int index = 2; index >= 0; index--)
        {
            float fraction = index * .5f;
            float foldAge = cleared ? age - index * .067f : 0f;
            float lift = cleared ? SmoothStep(0f, 1f, foldAge / .20f) : 0f;
            float fall = cleared ? SmoothStep(0f, 1f, InverseLerp(.47f, .78f + fraction * .12f, foldAge)) : 0f;
            float span = width * Lerp(.62f, 1f, fraction) * (1f - fall * .65f);
            float height = growth * Lerp(.24f, Lerp(1.04f, .54f, fraction), lift) * (1f - fall * .88f);
            float reach = growth * Lerp(.49f, Lerp(1.33f, .79f, fraction), lift) * (1f - fall * .74f);
            Vector3 root = contact - (Vector3)(axis * fraction * .73f);
            DrawGrandPleat(root, incoming, sideAxis, span, height, reach, centre, opacity * (1f - fall * .76f));
        }

        grandGround.Publish();
        grandFold.Publish();
    }

    /// <summary>从实际肩缘起画一对有亮面、暗背和露空折角的暖火片。</summary>
    /// <param name="root">该折片的真实发端。</param>
    /// <param name="sideAxis">与传递方向垂直的世界方向。</param>
    /// <param name="span">向左右翻开的地面宽度。</param>
    /// <param name="height">折脊相对发端的高度。</param>
    /// <param name="reach">沿来路向前后展开的折片长度。</param>
    /// <param name="centre">两张画布的世界中心。</param>
    /// <param name="opacity">该片所处阶段的可见度。</param>
    private void DrawGrandPleat(Vector3 root, Vector2 incoming, Vector2 sideAxis, float span, float height, float reach,
        Vector2 centre, float opacity)
    {
        Vector2 basePoint = GrandPoint(Project(root), centre);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 across = (Vector3)(sideAxis * (span * sign));
            Vector3 rear = (Vector3)(incoming * reach);
            Vector2 foot = GrandPoint(Project(root + rear * .19f + across), centre);
            Vector2 heel = GrandPoint(Project(root - rear * 1.05f + across * .77f + Vector3.forward * (height * .15f)), centre);
            Vector2 ridge = GrandPoint(Project(root - rear * .31f + across * .75f + Vector3.forward * height), centre);
            Vector2 crown = GrandPoint(Project(root + rear * .36f + across * .96f + Vector3.forward * (height * .87f)), centre);
            Vector2 tipPoint = GrandPoint(Project(root + rear * .69f + across * 1.20f + Vector3.forward * (height * .50f)), centre);
            Vector2 seam = GrandPoint(Project(root - rear * .18f + across * .47f + Vector3.forward * (height * .40f)), centre);
            grandFold.Poly(Soot, opacity, basePoint, heel, ridge, crown, tipPoint, foot);
            grandFold.Poly(Coal, opacity, basePoint, heel, seam, tipPoint, foot);
            grandFold.Poly(sign > 0 ? Red : Ember, opacity, heel, ridge, crown, tipPoint, seam);
            grandFold.Poly(sign > 0 ? Ember : Gold, opacity, Vector2.Lerp(heel, ridge, .36f), ridge,
                crown, Vector2.Lerp(crown, tipPoint, .58f), Vector2.Lerp(seam, ridge, .35f));
            grandFold.Bar(ridge, crown, 1.8f, Warm, opacity * .88f);
            int ribs = Clamp(FloorToInt(reach * 1.18f), 1, 9);
            for (int rib = 1; rib <= ribs; rib++)
            {
                float position = rib / (ribs + 1f);
                Vector2 ribHead = position < .66f ? Vector2.Lerp(ridge, crown, position / .66f) :
                    Vector2.Lerp(crown, tipPoint, (position - .66f) / .34f);
                Vector2 ribFoot = Vector2.Lerp(seam, foot, position * .74f);
                grandFold.Bar(Vector2.Lerp(ribHead, ribFoot, .24f), Vector2.Lerp(ribHead, ribFoot, .86f),
                    1.20f, sign > 0 ? Coal : Ochre, opacity * .88f);
            }
        }
    }

    /// <summary>把地面坐标或已经投影的坐标换成画布像素坐标。</summary>
    /// <param name="point">要定位的世界点。</param>
    /// <param name="centre">画布中心的世界位置。</param>
    private static Vector2 GrandPoint(Vector2 point, Vector2 centre)
    {
        Vector2 offset = point - centre;
        return Vector2.one * (GrandSize * .5f) + new Vector2(offset.x, -offset.y) * GrandDensity;
    }
}
