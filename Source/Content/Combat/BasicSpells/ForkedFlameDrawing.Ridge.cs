using Cultiway.Content.Combat.Affixes;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ForkedFlameDrawing
{
    /// <summary>火脊外观和生长时间来自阵位，仍从真实火路生根。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>只给主阵位画第三道高火脊和外侧分出的翼尖。</summary>
    private readonly bool crown;

    /// <summary>火舌停下后，巨相还要逐段落回并散尽。</summary>
    internal float TailTime => crown ? .68f : appearance.Target > 1f ? .52f : ForkedFlameCast.Fade;

    /// <summary>两束低焰沿已查过挡点的火路倒卷入根，留下下一拍出火的方向。</summary>
    /// <param name="branches">已经查过预警范围的两支火路。</param>
    /// <param name="age">从人物起手经过的时间。</param>
    private void DrawRidgeWarning(ForkedFlameCast.Branch[] branches, float age)
    {
        float heat = Mathf.SmoothStep(0f, 1f, age / ForkedFlameCast.ReleaseAt);
        float size = Mathf.Min(1f, appearance.Target / 8f);
        foreach (var branch in branches)
        {
            float tip = Mathf.Min(branch.PreviewReach, 2.1f);
            if (tip <= .28f) continue;
            float outer = Mathf.Lerp(tip, tip * .68f, heat);
            float middle = Mathf.Lerp(tip * .65f, tip * .31f, heat);
            Vector2 axis = branch.Axis;
            Vector2 side = Near(axis);
            Vector2 Coal(float along, float across, float up) => At(axis, side, along, across, foot.z + up);
            var layer = FlameLayer(axis);
            layer.Poly("#682929", heat,
                Coal(outer, 0f, .2f), Coal(middle, -.34f, .35f), Coal(.24f, -.26f, .3f + size * heat),
                Coal(.11f, .37f, .21f), Coal(middle, .42f, .25f));
            layer.Poly("#ff983f", heat,
                Coal(outer * .89f, 0f, .21f), Coal(middle, -.17f, .34f),
                Coal(.25f, -.11f, .29f + size * heat), Coal(.19f, .19f, .26f), Coal(middle, .22f, .25f));
        }
    }

    /// <summary>火从两支仍相贴的窄根升起，再分成朝外卷的两条宽臂。</summary>
    /// <param name="branches">各自带有实际伸展长度与挡点的火路。</param>
    /// <param name="age">从人物起手经过的时间。</param>
    private void DrawFork(ForkedFlameCast.Branch[] branches, float age)
    {
        float lift = RidgeGrowth(age);
        float joinedReach = Mathf.Min(branches[0].Reach, branches[1].Reach);
        // 两条火舌的中心线在这里分开到两个圆端的直径。
        float split = ForkedFlameCast.Radius / Mathf.Sin(ForkedFlameCast.HalfAngle * Mathf.Deg2Rad);
        for (int index = 0; index < branches.Length; index++)
            DrawArm(branches[index], split, lift, age);

        float heat = Mathf.Min(ArmHeat(branches[0], age), ArmHeat(branches[1], age)) *
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, split, joinedReach)) * Mathf.Min(1f, lift * 4f);
        if (heat <= 0f || lift <= 0f) return;
        Vector2 side = new(-forward.y, forward.x);
        float junction = Mathf.Min(split, joinedReach) * Mathf.Cos(ForkedFlameCast.HalfAngle * Mathf.Deg2Rad);
        Vector2 Stem(float along, float across, float height) => At(forward, side, along, across, foot.z + height);
        var layer = FlameLayer(forward);
        if (crown)
            DrawCrown(branches, junction, lift, heat, age);
        float height = .32f + lift * heat * 3.03f;
        float width = .19f + lift * heat * .85f;
        layer.Poly("#612128", heat,
            Stem(.06f, 0f, .19f), Stem(junction * .47f, -width, height * .60f),
            Stem(junction, -width, height * .89f), Stem(junction, width * .8f, height),
            Stem(junction, width, .41f), Stem(junction * .44f, width * .68f, .29f));
        layer.Poly("#ed672c", heat,
            Stem(.16f, 0f, .3f), Stem(junction * .50f, -width * .53f, height * .58f),
            Stem(junction, -width * .63f, height * .83f), Stem(junction, width * .50f, height * .87f),
            Stem(junction, width * .66f, .57f), Stem(junction * .48f, width * .44f, .38f));
    }

    /// <summary>把每翼画成低处的实色侧面与高处的卷面，内缘留出分叉缝。</summary>
    /// <param name="branch">真实支路。</param>
    /// <param name="split">从脚下到火舌分叉的位置。</param>
    /// <param name="lift">当前巨相生长比例。</param>
    /// <param name="age">从人物起手经过的时间。</param>
    private void DrawArm(ForkedFlameCast.Branch branch, float split, float lift, float age)
    {
        if (branch.Reach <= split || lift <= 0f) return;
        float heat = ArmHeat(branch, age) * Mathf.Min(1f, lift * 4f);
        if (heat <= 0f) return;
        Vector2 axis = branch.Axis;
        Vector2 outward = new(-axis.y, axis.x);
        if (Vector2.Dot(outward, forward) > 0f) outward = -outward;
        float retreat = Mathf.Clamp01((age - branch.StopAt) / TailTime);
        float spread = lift * (1f - retreat * retreat);
        // 空中的两翼先留住横宽，再从高处折回，避免最亮的一拍过后立即消失。
        float reach = branch.Reach + (branch.Clipped ? 0f : (crown ? 14.5f : 9.2f) * spread);
        float middle = Mathf.Lerp(split, reach, .51f);
        float shoulder = Mathf.Lerp(split, reach, .23f);
        float tip = Mathf.Lerp(reach, middle, retreat * .54f);
        float width = .20f + (crown ? 5.5f : 3.20f) * spread;
        float height = .28f + (crown ? 7.6f : 5.5f) * spread;
        float swing = forward.x * axis.y - forward.y * axis.x;
        float fold = .14f * Mathf.Sin(age * 18f + swing * 4f) * height;
        var layer = FlameLayer(axis);
        Vector2 Arm(float along, float across, float up) => At(axis, outward, along, across, foot.z + up);
        Vector2 root = Arm(split * .60f, 0f, .29f);
        Vector2 shoulderTop = Arm(shoulder, -width * .13f, height * .64f);
        Vector2 innerTop = Arm(middle, -width * .14f, height * .82f);
        Vector2 crest = Arm(Mathf.Lerp(middle, tip, .65f), width * .70f, height + fold);
        Vector2 end = Arm(tip, width * .85f, height * .51f);
        Vector2 outerWall = Arm(middle, width, height * .32f);
        Vector2 shoulderWall = Arm(shoulder, width * .70f, height * .23f);

        layer.Poly("#702728", heat, root, shoulderTop, innerTop, crest, end, outerWall, shoulderWall);
        layer.Poly("#c34726", heat, root, shoulderTop, innerTop, crest, end,
            Arm(middle, width * .70f, height * .50f), Arm(shoulder, width * .49f, height * .37f));
        layer.Poly("#a43b28", heat,
            Arm(shoulder, width * .60f, height * .31f), Arm(middle, width * .71f, height * .49f),
            Arm(Mathf.Lerp(middle, tip, .62f), width * .83f, height * .49f),
            outerWall, shoulderWall);
        layer.Poly("#ff9b3c", heat,
            Arm(shoulder, width * .06f, height * .52f), innerTop, crest,
            Arm(Mathf.Lerp(middle, tip, .48f), width * .53f, height * .61f),
            Arm(middle, width * .21f, height * .56f));
        // 外翼梢从同一宽面分裂向两端，两道短火尖在退焰时先落下。
        if (crown && !branch.Clipped)
        {
            float splitHeat = heat * Mathf.SmoothStep(0f, 1f, lift) * (1f - retreat);
            layer.Poly("#bd4128", splitHeat, outerWall,
                Arm(tip * .84f, width * 1.45f, height * .29f),
                Arm(tip, width * 1.34f, height * .39f),
                Arm(tip * .84f, width * .95f, height * .47f), end);
            layer.Poly("#ff9b3c", splitHeat, outerWall,
                Arm(tip * .84f, width * 1.27f, height * .31f),
                Arm(tip * .97f, width * 1.32f, height * .39f),
                Arm(tip * .82f, width * .94f, height * .42f));
        }
        float glint = heat * (1f - retreat) * .94f;
        layer.Poly("#ffc568", glint,
            Arm(Mathf.Lerp(shoulder, middle, .62f), width * .08f, height * .66f),
            Arm(Mathf.Lerp(middle, tip, .34f), width * .35f, height * .82f + fold * .55f),
            crest, Arm(Mathf.Lerp(middle, tip, .46f), width * .41f, height * .69f));
    }

    /// <summary>主相由双翼的共同火根抬出第三道火脊，晚半拍翻过中间的空档。</summary>
    /// <param name="branches">两条实际走过的火路。</param>
    /// <param name="junction">沿中央方向量到两支相接处的距离。</param>
    /// <param name="lift">当前外观增长比例。</param>
    /// <param name="heat">双翼仍然共有的火势。</param>
    /// <param name="age">从人物起手经过的时间。</param>
    private void DrawCrown(ForkedFlameCast.Branch[] branches, float junction, float lift, float heat, float age)
    {
        float crest = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.24f, .43f, age)) * lift * Mathf.Sqrt(heat);
        if (crest <= 0f) return;
        float reach = branches[0].Clipped || branches[1].Clipped
            ? Mathf.Min(branches[0].Reach, branches[1].Reach)
            : junction + 17f * crest;
        if (reach <= junction) return;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 Crown(float along, float across, float up) => At(forward, side, along, across, foot.z + up);
        float high = .35f + 10f * crest;
        float wide = .21f + 2.25f * crest;
        float bend = Mathf.Sin(age * 13f) * wide * .44f;
        Vector2 root = Crown(junction * .25f, 0f, .35f);
        Vector2 before = Crown(reach * .44f, -wide + bend, high * .88f);
        Vector2 peak = Crown(reach * .71f, -wide * .27f + bend, high);
        Vector2 throat = Crown(reach * .85f, wide * .15f, high * .69f);
        Vector2 tip = Crown(reach, wide * .45f - bend, high * .77f);
        Vector2 face = Crown(reach * .70f, wide, high * .41f);
        var layer = FlameLayer(forward);
        layer.Poly("#642528", heat, root, before, peak, throat, tip, face,
            Crown(reach * .33f, wide * .87f, high * .31f));
        layer.Poly("#db582b", heat, root, before, peak, throat, tip,
            Crown(reach * .66f, wide * .68f, high * .57f), Crown(reach * .32f, wide * .46f, high * .47f));
        layer.Poly("#ffb953", heat, Crown(reach * .29f, -wide * .13f, high * .54f),
            before, peak, Crown(reach * .59f, wide * .11f, high * .73f),
            Crown(reach * .42f, wide * .21f, high * .57f));
    }

    /// <summary>两翼各自从停点回火，先被挡住的那一翼先退下。</summary>
    /// <param name="branch">实际停下时点所属的支路。</param>
    /// <param name="age">从人物起手经过的时间。</param>
    private float ArmHeat(ForkedFlameCast.Branch branch, float age) =>
        1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - branch.StopAt - (crown ? .14f : .06f)) / (TailTime - (crown ? .14f : .06f))));

    /// <summary>从放出火舌开始按同一条曲线抬起火干、火臂和卷尖。</summary>
    /// <param name="age">从人物起手经过的时间。</param>
    private float RidgeGrowth(float age) =>
        Mathf.Clamp01((appearance.At(age - ForkedFlameCast.ReleaseAt, appearance.Seconds) - 1f) / 7f);

    /// <summary>从已走过的短火路抬起四面叠卷的火脊。根部贴着真实道路，尖梢在空中错时伸展。</summary>
    /// <param name="branch">已知实际长度和挡点的单支火舌。</param>
    /// <param name="index">用来错开两个方向的火浪节拍。</param>
    /// <param name="age">从人物起手经过的时间。</param>
    private void DrawRidge(ForkedFlameCast.Branch branch, int index, float age)
    {
        var axis = branch.Axis;
        var near = Near(axis);
        var layer = FlameLayer(axis);
        float lift = RidgeGrowth(age);
        float progress = Mathf.Clamp01(branch.Reach / ForkedFlameCast.Range);
        for (int rib = 0; rib < 4; rib++)
        {
            float start = .13f + rib * .21f;
            float raised = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, start + .22f, progress));
            float cooled = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - branch.StopAt - rib * .048f) / .37f));
            float heat = (1f - cooled) * Mathf.Min(1f, lift * 4f) * raised;
            if (heat <= 0f) continue;

            float grain = PixelMotion.Noise(seed, index * 13 + rib);
            float root = branch.Reach * start;
            float crown = root + lift * (2.8f + rib * 1.2f) * raised * (1f - .38f * cooled);
            if (branch.Clipped) crown = Mathf.Min(branch.Reach, crown);
            float height = (.85f + rib * .53f + .72f * grain) * lift * raised * (1f - cooled);
            float width = (.5f + rib * .33f) * lift * raised * (1f - cooled);
            float curl = .19f * Mathf.Sin(age * 20f + grain * 4f + rib) * height;
            float tail = Mathf.Max(.05f, root - .42f);
            Vector2 AtHeight(float along, float across, float up) =>
                At(axis, near, along, across, foot.z + up);

            // 地面火根贴着原术的短线。亮棱随卷起的实火抬高，两个尖之间留出缺口。
            layer.Poly("#612128", heat,
                AtHeight(tail, 0f, .21f), AtHeight(root, -.17f, .24f),
                AtHeight(Mathf.Lerp(root, crown, .53f), -width * .7f, height * .66f),
                AtHeight(crown, -width, height + curl),
                AtHeight(Mathf.Lerp(root, crown, .73f), -width * .25f, height * .54f),
                AtHeight(Mathf.Lerp(root, crown, .90f), width * .62f, height * .79f - curl),
                AtHeight(Mathf.Lerp(root, crown, .51f), width * .62f, height * .33f),
                AtHeight(root, .18f, .26f));
            layer.Poly("#d34a28", heat,
                AtHeight(tail, .03f, .24f), AtHeight(root, -.04f, .32f),
                AtHeight(Mathf.Lerp(root, crown, .57f), -width * .45f, height * .65f),
                AtHeight(Mathf.Lerp(root, crown, .95f), -width * .9f, height * .94f + curl),
                AtHeight(Mathf.Lerp(root, crown, .68f), -width * .08f, height * .51f),
                AtHeight(Mathf.Lerp(root, crown, .84f), width * .52f, height * .71f - curl),
                AtHeight(Mathf.Lerp(root, crown, .44f), width * .43f, height * .29f),
                AtHeight(root, .12f, .25f));
            layer.Poly("#ffad54", heat,
                AtHeight(root, .05f, .30f),
                AtHeight(Mathf.Lerp(root, crown, .51f), -width * .21f, height * .49f),
                AtHeight(Mathf.Lerp(root, crown, .79f), -width * .53f, height * .75f + curl),
                AtHeight(Mathf.Lerp(root, crown, .55f), width * .06f, height * .43f),
                AtHeight(Mathf.Lerp(root, crown, .38f), width * .32f, height * .27f));

            // 火脊塌下时，焦红余屑从卷边落回，仍止于本支的实际挡面。
            if (cooled <= 0f || cooled >= .92f) continue;
            for (int coal = 0; coal < 3; coal++)
            {
                float fleck = PixelMotion.Noise(seed, 45 + index * 31 + rib * 3 + coal);
                Vector2 pixel = AtHeight(Mathf.Lerp(root, crown, .48f + .47f * fleck),
                    (fleck - .5f) * width, height * (.62f + .22f * fleck));
                layer.Box(pixel.x, pixel.y, 2f + 2f * fleck, 2f, "#f48642", heat);
            }
        }
    }
}
