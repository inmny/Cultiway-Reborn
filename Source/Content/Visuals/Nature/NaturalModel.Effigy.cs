using Cultiway.Content.Autonomy;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Core.Visuals.Forms.FormPalette;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>前臂与手中器物占用相邻的曲面，绕同一肘点运动。</summary>
    private readonly int wristFirst, wristEnd;
    private readonly Vector3 elbow;
    private readonly float salute;

    /// <summary>世界投影的人形骨架。披肩和甲片按身体比例放样，握法只改变前臂和器物。</summary>
    internal NaturalModel(PortraitRecord face, bool armored, string grip, Color dye, bool miniature)
    {
        small = distant = miniature;
        float breadth = (armored ? 1.12f : 1f) * (.96f + .025f * (face.Head & 3));
        var cloth = Ramp(0x120f24, 0x311d3d, 0x653256, 0xad4347, 0xe77a53, 0xffd384);
        var metal = Ramp(0x0c1327, 0x162745, 0x345276, 0x7297ae, 0xcde3e5, 0xfffcec);
        var band = Ramp(0x101321, 0x182138, 0x304460, 0x496e89, 0x92d2d5);
        var shade = Color.Lerp(new Color(.67f, .12f, .16f), dye, .48f);
        for (int i = 0; i < cloth.Length; i++)
            cloth[i] = Color.Lerp(cloth[i], shade * (.26f + 1.1f * i / cloth.Length), .57f);
        var chest = armored ? metal : band;
        var flesh = Ramp(0x301b27, 0x64342c, 0xa66345, 0xe89c68, 0xffdfa4);
        float skin = Clamp(1 - .065f * (face.Skin & 7) - .018f * (face.Shade & 7), .44f, 1);
        for (int i = 0; i < flesh.Length; i++)
        {
            Color c = flesh[i]; flesh[i] = new Color(c.r * skin, c.g * skin, c.b * skin);
        }
        void Oval(Vector3 center, float width, float height, float depth, Color32[] ink, int ridges = 0)
        {
            part++;
            Surface(small ? 8 : 16, small ? 5 : 9, (u, v) =>
            {
                float a = u * Tau, b = (v - .5f) * PI * .999f;
                float s = Cos(b) * (1 + .045f * Cos(a * ridges));
                return center + new Vector3(Sin(a) * s * width, Sin(b) * height, Cos(a) * depth * s);
            }, ink, Pattern.Lacquer);
        }
        void Edge(Vector3 a, Vector3 b, float radius, Color32[] ink)
        {
            part++;
            Stem(a, b, radius, ink);
        }
        void Skirt(Vector3 point, float upper, float lower, float height, Color32[] ink)
        {
            part++;
            Surface(20, 4, (u, v) =>
            {
                float a = u * Tau, width = Lerp(lower, upper, v) * (1 + .05f * Cos(8 * a));
                return point + new Vector3(width * Sin(a), v * height - .04f * Cos(a * 4) * (1 - v), .61f * width * Cos(a));
            }, ink);
        }

        // 披风在身体背后成褶，摆幅由肩距约束。
        Vector3 Cape(float u, float v)
        {
            float x = u * 2 - 1;
            return new Vector3(x * (.34f + .28f * v) * breadth + .22f * v * v,
                .38f - 1.18f * v + .15f * v * x * x + .035f * Cos(7 * PI * u) * v,
                -.18f - .21f * v + .065f * Sin(9 * PI * u) * v);
        }
        part++;
        Surface(36, 10, Cape, cloth);
        part++;
        Surface(36, 2, (u, v) => Cape(u, .966f + .034f * v) + Vector3.forward * .008f, Gold);
        foreach (int side in new[] { -1, 1 })
        {
            var knee = new Vector3(.22f * side, -.55f, .06f * side);
            var ankle = new Vector3(.28f * side, -.89f, .08f * side);
            Edge(new Vector3(.16f * side, -.22f, 0), knee, .115f, band);
            Edge(knee, ankle, .095f, metal);
            Oval(ankle + Vector3.forward * .065f, .127f, .086f, .18f, Ink);
            Oval(knee + Vector3.forward * .06f, .127f, .143f, .094f, chest, 6);
            Oval(knee + Vector3.forward * .14f, .066f, .08f, .036f, Gold);
        }
        for (int k = 0; k < 3; k++)
        {
            float y = -.408f + .093f * k;
            Skirt(new Vector3(0, y, 0), .245f, .337f, .18f, chest);
            Skirt(new Vector3(0, y - .012f, 0), .33f, .343f, .032f, Gold);
        }
        Oval(new Vector3(0, .139f, 0), .303f * breadth, .374f, .195f, chest, 8);
        Oval(new Vector3(0, -.105f, 0), .29f, .075f, .196f, Gold);
        Oval(new Vector3(0, -.105f, .2f), .058f, .058f, .042f, Ruby);
        for (int side = -1; side <= 1; side += 2)
        {
            var shoulder = new Vector3(side * .34f * breadth, .33f, 0);
            Edge(new Vector3(0, .06f, .20f), shoulder + Vector3.forward * .12f, .032f, Gold);
            var joint = new Vector3(side * .45f, .06f, .03f);
            Edge(shoulder, joint, .112f, band);
            Oval(shoulder, .226f, .171f, .22f, Gold, 8);
            Oval(shoulder + Vector3.up * .035f, .216f, .175f, .215f, chest, 8);
            Oval(shoulder + Vector3.forward * .217f, .055f, .055f, .028f, Gold);
            if (side < 0)
            {
                Edge(joint, new Vector3(-.19f, .2f, .24f), .093f, metal);
                Oval(new Vector3(-.13f, .22f, .26f), .11f, .094f, .091f, Gold);
            }
        }
        Oval(new Vector3(0, .28f, .202f), .082f, .102f, .046f, Gold);
        Oval(new Vector3(0, .28f, .243f), .041f, .06f, .023f, Emerald);
        Oval(new Vector3(0, .455f, 0), .258f, .089f, .23f, cloth);
        var head = Vector3.up * .674f;
        Oval(head, .216f, .239f, .213f, flesh);
        Oval(head + new Vector3(0, .087f, -.052f), .248f, .217f, .248f, metal, 8);
        for (int side = -1; side <= 1; side += 2)
        {
            Oval(head + new Vector3(.18f * side, -.026f, .119f), .06f, .173f, .092f, metal);
            Edge(head + new Vector3(0, .027f, .223f), head + new Vector3(.21f * side, .09f, .182f), .028f, Gold);
            Oval(head + new Vector3(.081f * side, -.017f, .202f), .032f, .043f, .018f, Ink);
            Edge(head + new Vector3(.15f * side, .168f, .104f), head + new Vector3(.276f * side, .29f, -.025f), .029f, Gold);
        }
        Edge(head + Vector3.forward * .23f, head + new Vector3(0, .29f, .063f), .025f, Gold);
        if (face.Warrior || armored)
            Oval(head + new Vector3(0, -.139f, .163f), .174f, .127f, .092f, metal, 8);
        part++;
        Surface(16, 9, (u, v) => head + new Vector3(-.47f * v, .298f + .127f * Sin(PI * v) + .052f * Cos(Tau * u) * (1 - v),
            .11f * Sin(Tau * u) * (1 - v) - .17f * v), cloth);

        // 以真实手中的器类选择握持轴。空腕不补武器。
        elbow = new Vector3(.45f, .06f, .03f);
        wristFirst = vertices.Count;
        var hand = new Vector3(.52f, .10f, .32f);
        var axis = new Vector3(.235f, .972f, 0);
        Edge(elbow, hand, .10f, chest);
        salute = grip == "bow" ? 14 : grip == "spear" ? -14 : 31;
        if (grip == "shield")
        {
            Oval(hand + Vector3.forward * .105f, .33f, .445f, .08f, Gold, 8);
            Oval(hand + Vector3.forward * .132f, .30f, .409f, .081f, metal, 8);
            Oval(hand + Vector3.forward * .21f, .121f, .148f, .048f, Gold);
        }
        else if (grip == "bow")
        {
            part++;
            Surface(10, 26, (u, v) => hand + Vector3.up * (v - .5f) * 1.55f + Vector3.right * (.23f * Sin(v * PI) - .23f) + Radial(u * Tau, .026f, 0), Gold);
            Edge(hand + new Vector3(-.23f, -.775f, 0), hand + new Vector3(-.23f, .775f, 0), .008f, Pearl);
        }
        else if (!string.IsNullOrEmpty(grip))
        {
            float shaft = grip == "spear" ? .77f : grip == "sword" ? .19f : .52f;
            var neck = hand + axis * shaft;
            Edge(hand - axis * (shaft + .045f), neck, .032f, Wood);
            if (grip is "hammer" or "axe")
            {
                if (grip == "axe")
                {
                    part++;
                    Surface(6, 16, (u, t) => neck + new Vector3(
                        .07f + .18f * Sin(PI * t) + (.075f + .036f * Sin(PI * t)) * Cos(u * Tau),
                        (t - .5f) * .55f, .062f * Sin(Tau * u)), Silver, Pattern.Prism);
                    Edge(neck, neck + Vector3.right * .19f, .109f, metal);
                }
                else Oval(neck, .246f, .154f, .123f, metal, 6);
                Oval(neck, .077f, .172f, .14f, Gold);
            }
            else
            {
                Vector3 across = new Vector3(axis.y, -axis.x, 0);
                float width = grip == "spear" ? .081f : .069f;
                Edge(neck - across * .166f, neck + across * .166f, .027f, Gold);
                part++;
                Surface(4, 10, (u, v) => neck + axis * (v * (grip == "spear" ? .32f : .785f)) +
                    (across * Cos(u * Tau) * width + Vector3.forward * Sin(u * Tau) * .031f) * (1 - Pow(v, 5)), Silver);
            }
        }
        Oval(hand, .099f, .109f, .105f, Gold, 6);
        wristEnd = vertices.Count;
        Fit(-6, -9);
    }

    /// <summary>让整段前臂举起行礼，位置由关节决定，不取屏幕坐标。</summary>
    internal void PoseGrip(FormGrowth rig, float phase)
    {
        if (wristEnd > 0) rig.Swing(wristFirst, wristEnd, elbow, Quaternion.AngleAxis(salute * phase, Vector3.forward));
    }
}
