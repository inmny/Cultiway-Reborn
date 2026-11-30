using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LooseBoughCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed class LooseBoughDrawing : IDisposable
{
    /// <summary>地块像素密度、画布边长与薄金叶由暗到亮的颜色。</summary>
    private const int Density = 12, Size = 36;
    /// <summary>远景叶冠使用更大的画布，生长上限留出裂叶的空间。</summary>
    private const int CrownDensity = 5, CrownSize = 240;
    private const float CrownGrowthLimit = 6f;
    private const string Edge = "#382B30", Reverse = "#694246", Gold = "#C59148", Rim = "#FFE1A0";
    private const string LeafFace = "#E5AB55", LeafTurn = "#B56846", LeafSpine = "#FFF1BD";

    /// <summary>随刃尖移动的脚后层、近脚层和对齐后的画布中心。</summary>
    private readonly PixelWorldCanvas back, front;
    private Vector2 centre;
    private readonly SpellAppearance appearance;
    private Vector3 head;
    private Vector2 forward;
    private float time, releasedAt, resolvedAt;
    private int removed;
    private bool retreatGranted;
    private float TravelProgress => Clamp01((time - releasedAt) / TravelTime);

    /// <summary>巨相保留低位的真实刃尖，并用独立叶冠表现它的高度。</summary>
    private bool UsesCrown => appearance.Target > 1f;

    /// <summary>只画薄叶和其余势，脚前的一小段使用独立画层。</summary>
    internal LooseBoughDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        int size = UsesCrown ? CrownSize : Size;
        int density = UsesCrown ? CrownDensity : Density;
        back = new PixelWorldCanvas(root, "解缚 · 薄叶", RenderSortingLayerNames.Objects_4, -62, size, size, density);
        front = new PixelWorldCanvas(root, "解缚 · 脚边", RenderSortingLayerNames.EffectsTop_5, 1, size, size, density);
    }

    /// <summary>聚成薄叶、低扫，接触后从触点卷开并折落；空收只留下暗折。</summary>
    internal void Draw(Vector3 head, Vector2 forward, float time, float releasedAt, float resolvedAt, int removed,
        bool retreatGranted = false)
    {
        this.head = head;
        this.forward = forward;
        this.time = time;
        this.releasedAt = releasedAt;
        this.resolvedAt = resolvedAt;
        this.removed = removed;
        this.retreatGranted = retreatGranted;
        Vector2 projected = new(head.x, head.y + head.z);
        int density = UsesCrown ? CrownDensity : Density;
        centre = new Vector2(Round(projected.x * density), Round(projected.y * density)) / density;
        back.Place(centre, false);
        front.Place(centre, false);
        back.Clear();
        front.Clear();

        if (resolvedAt < 0f)
        {
            float spread = releasedAt < 0f ? SmoothStep(0f, .4f, time / GatherTime) : Lerp(.4f, 1f, TravelProgress);
            DrawBlade(spread, releasedAt < 0f ? 0f : TravelProgress, releasedAt < 0f ? spread * 2.5f : 1f, true);
        }
        else if (removed > 0)
        {
            float age = time - resolvedAt;
            float nearSide = forward.x >= 0f ? -1f : 1f;
            DrawBlade(Lerp(.74f, .36f, age / .10f), 1f, 1f - InverseLerp(.02f, .10f, age), true);
            DrawCurl(age, nearSide, .012f, 1f);
            DrawCurl(age, -nearSide, .068f, .63f);
            if (retreatGranted) DrawRetreatBreeze(age);
        }
        else
        {
            float fade = 1f - InverseLerp(0f, EmptyTime, time - resolvedAt);
            DrawBlade(.62f * fade, 1f, .85f * fade, false);
        }

        if (UsesCrown) DrawCrown();
        back.Publish();
        front.Publish();
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }

    /// <summary>蓄势时卷起叶脉，飞行时铺开宽叶，触脚后按真实结果裂开或折回。</summary>
    private void DrawCrown()
    {
        float age = resolvedAt < 0f ? 0f : time - resolvedAt;
        float life = resolvedAt < 0f ? 0f : InverseLerp(0f, removed > 0 ? OpenTime : EmptyTime, age);
        float flight = releasedAt < 0f ? 0f :
            resolvedAt < 0f ? TravelProgress : Clamp01((resolvedAt - releasedAt) / TravelTime);
        float gather = releasedAt < 0f ? SmoothStep(0f, 1f, time / GatherTime) : 1f;
        float growth = Min(CrownGrowthLimit, appearance.At(time, appearance.Seconds) - 1f) * gather;
        bool opened = removed > 0;
        float opacity = gather * (1f - SmoothStep(0f, 1f, InverseLerp(opened ? .46f : 0f, 1f, life)));
        if (opacity <= 0f || growth <= 0f) return;

        // 蓄势先立高脊。离手后高脊压低，地面剪影同时展宽。
        float spread = SmoothStep(0f, 1f, flight);
        float reach = growth * Lerp(1.06f, 1.95f, spread);
        float breadth = growth * Lerp(.65f, 1.40f, spread);
        float height = growth * Lerp(2.35f, 1.06f, spread);
        float shadow = opacity * .38f * (1f - life);
        back.Poly(Edge, shadow, At(0f, 0f, -head.z),
            At(-reach * .38f, -breadth * .82f, -head.z), At(-reach, 0f, -head.z),
            At(-reach * .38f, breadth * .82f, -head.z));

        // 只有确认解缚时，两瓣才从同一脚点先后掀开，露出窄金脉并落回地面。
        for (int side = -1; side <= 1; side += 2)
        {
            float opening = opened ? SmoothStep(0f, 1f, InverseLerp(side < 0 ? .08f : .22f, .65f, life)) : 0f;
            float fold = opened ? SmoothStep(0f, 1f, InverseLerp(.20f, 1f, life)) : life;
            float separation = side * growth * 1.62f * opening;
            float span = breadth * (1f - fold * .61f);
            float tail = reach * (1f - fold * .52f);
            float lift = height * (side > 0 ? .68f : 1f) * (1f - fold);
            var tip = At(-tail * .04f * fold, separation * .25f);
            var vein = At(-tail * .46f, separation * .63f, lift * .93f);
            var heel = At(-tail, separation * 1.04f, lift * .33f);
            var root = At(-tail * .72f, separation + side * span * .52f, lift);
            var tooth = At(-tail * .43f, separation + side * span, lift * .67f);
            var lip = At(-tail * .16f, separation + side * span * .58f, lift * .21f);
            var layer = side * forward.x > 0f ? back : front;
            layer.Poly(Edge, opacity, tip, lip, tooth, root, heel, vein);
            layer.Poly(Reverse, opacity, vein, tooth, root, Vector2.Lerp(root, heel, .76f), heel);
            bool dull = resolvedAt >= 0f && !opened;
            layer.Poly(dull ? Reverse : LeafFace, opacity, tip, vein, tooth, lip);
            if (dull) continue;
            layer.Poly(LeafTurn, opacity, vein, tooth, Vector2.Lerp(tooth, lip, .50f),
                Vector2.Lerp(vein, tip, .28f));
            layer.Poly(Rim, opacity, tip, vein, Vector2.Lerp(vein, tooth, .18f),
                Vector2.Lerp(tip, lip, .25f));
            layer.Poly(LeafSpine, opacity * (1f - fold * .75f), Vector2.Lerp(tip, vein, .19f),
                vein, Vector2.Lerp(vein, root, .36f), Vector2.Lerp(vein, heel, .24f));
        }
    }

    /// <summary>疾行生效后，从脚边交错推出两道薄叶余风。</summary>
    /// <param name="age">解缚后的世界秒数。</param>
    private void DrawRetreatBreeze(float age)
    {
        for (int index = 0; index < 2; index++)
        {
            float life = InverseLerp(.025f + index * .045f, .30f + index * .045f, age);
            float opacity = SmoothStep(0f, 1f, life * 8f) * (1f - InverseLerp(.50f, 1f, life));
            if (opacity <= 0f) continue;
            float slide = Lerp(.04f, .91f, life);
            float side = (index == 0 ? -.22f : .22f) * (1f + life);
            front.Poly(Rim, opacity, At(slide - .40f, side, .04f), At(slide - .16f, side * .65f, .10f),
                At(slide, side, .12f), At(slide - .19f, side * 1.22f, .06f));
        }
    }

    /// <summary>斜向的金面先铺开，较厚的暗面沿弯尾翻下，高光只留在刃边。</summary>
    /// <param name="spread">当前薄叶展开大小。</param>
    /// <param name="pitch">刃尖落低和尾部翻转的进度。</param>
    /// <param name="opacity">整片叶的可见度。</param>
    /// <param name="bright">是否保留金面上的亮沿。</param>
    private void DrawBlade(float spread, float pitch, float opacity, bool bright)
    {
        if (opacity <= 0f) return;
        Vector2 heel = At(-.91f * spread, .35f * spread, .06f);
        Vector2 arc = At(-.65f * spread, .34f * spread, .11f + .10f * spread);
        Vector2 shoulder = At(-.29f * spread, .23f * spread, Lerp(.18f, .055f, pitch));
        Vector2 seam = At(-.36f * spread, -.01f * spread, .08f);
        Vector2 hem = At(-.55f * spread, -.23f * spread, .015f);
        Vector2 tip = At(0f, 0f);
        back.Poly(Edge, opacity, heel, arc, shoulder, tip, seam, hem);
        back.Poly(Reverse, opacity, heel, arc, shoulder, tip, Vector2.Lerp(hem, seam, .33f), hem);
        back.Poly(bright ? Gold : Reverse, opacity, arc, shoulder, tip, seam, Vector2.Lerp(heel, arc, .46f));
        if (bright)
            back.Poly(Rim, opacity, Vector2.Lerp(arc, shoulder, .45f), shoulder, tip,
                Vector2.Lerp(tip, seam, .38f), Vector2.Lerp(shoulder, seam, .31f));
    }

    /// <summary>两片卷边从脚点错时翻向两侧，露出暗面后先落低再散去。</summary>
    /// <param name="age">接触后的世界秒数。</param>
    /// <param name="side">相对于来向的侧边。</param>
    /// <param name="delay">该侧从触点开始展开的时点。</param>
    /// <param name="scale">该侧相对于主卷边的大小。</param>
    private void DrawCurl(float age, float side, float delay, float scale)
    {
        float life = InverseLerp(delay, OpenTime - (1f - scale) * .12f, age);
        if (life <= 0f || life >= 1f) return;
        float opening = SmoothStep(0f, 1f, life * 2.2f);
        float drop = SmoothStep(0f, 1f, InverseLerp(.32f, 1f, life));
        float width = scale * Lerp(.33f, .14f, drop);
        float span = scale * Lerp(.17f, .58f, opening);
        float lift = scale * Lerp(.075f, .16f, opening) * (1f - drop);
        float retreat = opening * .12f + drop * .24f;
        float opacity = SmoothStep(0f, 1f, life * 10f) * (1f - InverseLerp(.63f, 1f, life));
        Vector2 root = At(-retreat - .10f, side * span * drop * .79f);
        Vector2 joint = At(.17f - retreat, side * span * .46f, lift * .52f);
        Vector2 crest = At(.08f - retreat, side * span, lift);
        Vector2 hook = At(-.30f * opening - retreat, side * (span + width * .32f), lift * .52f);
        Vector2 fold = At(-.10f - retreat, side * (span - width * .39f), lift * .19f);
        Vector2 hem = At(.04f - retreat, side * (span - width), 0f);
        Vector2 offset = forward * (.06f - retreat) + new Vector2(-forward.y, forward.x) * (side * span);
        PixelWorldCanvas layer = offset.y < -.05f ? front : back;
        layer.Poly(Edge, opacity, root, joint, crest, hook, fold, hem);
        layer.Poly(Reverse, opacity, root, joint, crest, hook, fold, Vector2.Lerp(fold, hem, .70f));
        if (life < .73f)
            layer.Poly(Gold, opacity * (1f - InverseLerp(.38f, .73f, life)), joint, crest,
                Vector2.Lerp(crest, hook, .82f), Vector2.Lerp(crest, fold, .67f));
        if (life < .48f)
            layer.Poly(Rim, opacity * (1f - InverseLerp(.19f, .48f, life)), Vector2.Lerp(joint, crest, .46f),
                crest, Vector2.Lerp(crest, hook, .74f), Vector2.Lerp(crest, fold, .32f));
    }

    /// <summary>把刃尖或触点附近的地图偏移和离地高度投到像素画布。</summary>
    /// <param name="along">顺着来向的偏移。</param>
    /// <param name="across">横过来向的偏移。</param>
    /// <param name="lift">相对刃尖或触点的额外高度。</param>
    private Vector2 At(float along, float across, float lift = 0f)
    {
        Vector2 projected = new(head.x, head.y + head.z + lift);
        projected += forward * along + new Vector2(-forward.y, forward.x) * across;
        int density = UsesCrown ? CrownDensity : Density;
        float half = (UsesCrown ? CrownSize : Size) * .5f;
        Vector2 offset = (projected - centre) * density;
        return new Vector2(half + offset.x, half - offset.y);
    }
}
