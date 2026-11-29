using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>真实掌伤将五束原本短促的电光翻成一只立起的巨掌。</summary>
internal sealed class ThunderPalmGrandDrawing : System.IDisposable
{
    /// <summary>一格八像素，留足侧向和高度的空间。</summary>
    private const int Size = 512, Density = 8;

    /// <summary>两层分别放贴地闪纹和抬起的掌身。</summary>
    private readonly PixelWorldCanvas ground, air;
    private Vector2 forward, side;
    private readonly SpellAppearance appearance;
    private float contactHeight;

    /// <summary>在施术者脚边建立两层画布，实际扣血时移到掌根。</summary>
    /// <param name="parent">本次施放的特效根。</param>
    /// <param name="point">实际起势的脚点。</param>
    /// <param name="direction">原掌的出击方向。</param>
    /// <param name="appearance">远景大小和生长时间。</param>
    internal ThunderPalmGrandDrawing(Transform parent, Vector3 point, Vector2 direction, SpellAppearance appearance)
    {
        this.appearance = appearance;
        ground = new PixelWorldCanvas(parent, "雷掌 · 掌下电纹", RenderSortingLayerNames.Objects_4, -94, Size, Size, Density);
        air = new PixelWorldCanvas(parent, "雷掌 · 翻岳掌影", RenderSortingLayerNames.EffectsTop_5, 2, Size, Size, Density);
        Anchor(point, direction);
    }

    /// <summary>按脚点或掌伤的真实触点重定位画布。</summary>
    /// <param name="point">本阶段的画面起点。</param>
    /// <param name="direction">施术者当下的出掌方向。</param>
    internal void Anchor(Vector3 point, Vector2 direction)
    {
        forward = direction;
        side = new Vector2(-direction.y, direction.x);
        contactHeight = point.z;
        ground.Place(point, false);
        air.Place(point, false);
    }

    /// <summary>沿脚位两侧拉起短电弧，并收向实际掌路。</summary>
    /// <param name="foot">施术者实际脚点。</param>
    /// <param name="direction">当下出掌方向。</param>
    /// <param name="progress">蓄势进度。</param>
    internal void Charge(Vector3 foot, Vector2 direction, float progress)
    {
        Anchor(foot, direction);
        ground.Clear();
        air.Clear();
        float sweep = Mathf.Lerp(3.8f, 1.5f, progress);
        for (int edge = -1; edge <= 1; edge += 2)
        {
            Vector2 tail = Project(-1.65f, edge * sweep, 0f);
            Vector2 bend = Project(-.80f, edge * sweep * .66f, 0f);
            Vector2 core = Project(.56f, edge * .35f, .58f + progress);
            ground.Bar(tail, bend, 6f, "#252346", .66f);
            ground.Bar(tail, bend, 2.5f, "#65a3eb", .95f);
            air.Bar(bend, core, 5f, "#332957", .90f);
            air.Bar(bend, core, 2.3f, "#8df6f8", .94f);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>出掌时撤去蓄势弧。落空和全额吸收保留原术的小反馈。</summary>
    internal void ClearCharge()
    {
        ground.Clear();
        air.Clear();
        ground.Publish();
        air.Publish();
    }

    /// <summary>掌根带起掌面，随后五指逐段弹开，再从指尖分段回落。</summary>
    /// <param name="age">扣血确认后经过的世界秒数。</param>
    internal bool Draw(float age)
    {
        float growth = appearance.Seconds > 0f ? appearance.Seconds : .32f;
        float end = growth + .52f;
        if (age >= end)
        {
            ground.Clear();
            air.Clear();
            ground.Publish();
            air.Publish();
            return false;
        }

        float span = Mathf.Min(9f, appearance.At(age, growth)) - 1f;
        float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(growth + .08f, end, age));
        float length = (.65f + 1.60f * span) * (1f - .58f * fall);
        float width = (.34f + 1.04f * span) * (1f - .57f * fall);
        float height = (.28f + 1.37f * span) * (1f - .70f * fall);
        float alpha = Mathf.SmoothStep(.55f, 1f, age / .12f) * (1f - fall);

        ground.Clear();
        air.Clear();
        Vector2 root = Project(0f, 0f, contactHeight);
        Vector2 heel = Project(length * .29f, 0f, height * .29f);
        Vector2 inner = Project(length * .56f, -width * .69f, height * .53f);
        Vector2 outer = Project(length * .55f, width * .65f, height * .64f);
        Vector2 brow = Project(length * .76f, width * .28f, height * .68f);
        ground.Poly("#22274d", alpha * .60f, Project(0f, 0f, 0f), Project(length * .47f, -width * .82f, 0f),
            Project(length * .87f, -width * .54f, 0f), Project(length * .84f, width * .50f, 0f),
            Project(length * .41f, width * .81f, 0f));
        air.Poly("#282756", alpha, root, inner, brow, outer, heel);
        air.Poly("#34356e", alpha, root, Project(length * .57f, width * .80f, height * .36f),
            Project(length * .79f, width * .35f, height * .47f), brow, outer, heel);
        air.Poly("#605ab5", alpha, root, heel, outer, brow, Vector2.Lerp(brow, inner, .58f));
        air.Poly("#71dbe7", alpha, heel, Vector2.Lerp(heel, inner, .73f), brow, Vector2.Lerp(outer, brow, .44f));

        // 拇指先从掌侧分出，中央四指随后逐一伸展。
        for (int finger = 0; finger < 5; finger++)
        {
            float lane = (finger - 2f) * .40f;
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f * finger, growth * .86f + .035f * finger, age));
            if (open <= 0f) continue;
            float lift = height * (finger == 0 ? .45f : .88f + .12f * (1f - Mathf.Abs(lane))) * open;
            float depth = length * (finger == 0 ? .67f : 1f - Mathf.Abs(lane) * .13f);
            Vector2 knuckle = Project(length * .49f, width * lane * .63f, height * .46f);
            Vector2 joint = Project(depth * .81f, width * lane * .83f, height * .46f + lift * .37f);
            Vector2 tip = Project(Mathf.Lerp(length * .55f, depth, open), width * lane * Mathf.Lerp(.65f, 1.23f, open),
                Mathf.Max(height * .48f, lift));
            float half = Mathf.Lerp(2.5f, 14f, span / 8f) * (1f - .72f * fall);
            air.Bar(knuckle, joint, half + 1f, "#292750", alpha);
            air.Bar(joint, tip, half, "#4f4b9a", alpha);
            air.Bar(knuckle, joint, half * .60f, "#7ed9ea", alpha);
            air.Bar(joint, tip, half * .32f, "#fff1cc", alpha * (1f - fall));

            Vector2 crease = Project(length * .39f, width * lane * .60f, 0f);
            Vector2 spark = Project(depth * open, width * lane, 0f);
            ground.Bar(Project(.16f, 0f, 0f), crease, half * .53f, "#4e4e9b", alpha);
            ground.Bar(crease, spark, half * .62f, "#27395f", alpha);
            ground.Bar(crease, spark, half * .33f, "#72d4ef", alpha);
        }
        ground.Publish();
        air.Publish();
        return true;
    }

    /// <summary>把地图方向、掌面横向和离地高度投到同一像素坐标。</summary>
    /// <param name="depth">沿出掌方向的地图距离。</param>
    /// <param name="across">横过掌面的地图距离。</param>
    /// <param name="height">相对地面的高度。</param>
    private Vector2 Project(float depth, float across, float height)
    {
        Vector2 map = forward * depth + side * across;
        return new Vector2(Size * .5f + map.x * Density, Size * .5f - (map.y + height) * Density);
    }

    /// <summary>施放结束后回收两层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
