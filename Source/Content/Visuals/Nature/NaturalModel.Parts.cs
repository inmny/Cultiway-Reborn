using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>先沿株形布节，再从节上抽枝和叶。采收直接截取同一片叶或顶端花果。</summary>
    private void Plant(int growth, bool trimmed)
    {
        bool tree = form.Body == 3, vine = form.Body == 1, rosette = form.Body == 0;
        float phase = form.Pose * 2.4f;
        var green = Leaves[form.Base];
        var trunk = tree ? Wood : green;
        float height = form.Body switch { 0 => 1.11f, 1 => 1.94f, 2 => 2.03f, 3 => 1.84f, _ => 1.48f };
        float size = form.Body switch { 0 => 1.24f, 1 => .82f, 2 => .78f, 3 => .67f, _ => .88f };
        if (form.Crown >= 3) size *= 1.14f;
        Vector3 Joint(float t) => Radial(phase + t * (vine ? 6.4f : tree ? 3 : 1.2f),
            Sin(PI * t) * (vine || tree ? .43f : .09f) + .085f * t, t * height);
        int n = form.Body switch { 0 => 11, 1 => 10, 4 => 17, _ => 9 };
        float opening = growth / 7f;
        if (view == NaturalView.Whole)
        {
            for (int i = 0; i < 12; i++)
            {
                var root = Joint(i / 12f);
                Stem(root, Joint((i + 1) / 12f), (tree ? .21f : .095f) * (1 - i * .04f), trunk);
                if (form.Body == 2 && i % 2 == 0) Bud(root, .13f - i * .006f, .042f, Gold);
                if (tree && i < 6) Stem(Joint(.12f), Radial(i * Tau / 6, .85f, 0), .09f, Wood);
            }
            int branches = tree ? 5 : form.Body >= 2 ? 3 : 2;
            for (int j = 0; j < branches; j++)
            {
                part = 10 + j;
                float a = phase + Tau * j / branches;
                var point = Radial(a, rosette ? 1.24f : 1 + .2f * Sin(7 * a),
                    (rosette ? .68f : 1.24f) + .28f * Cos(j * 17 + phase));
                var start = Joint((tree ? .3f : .14f) + j * .06f);
                var fork = Vector3.Lerp(start, point, .57f) + Radial(a, .1f, -.22f, .14f);
                Stem(start, fork, tree ? .11f : .05f, trunk);
                Stem(fork, point, tree ? .07f : .04f, trunk);
                for (int k = 0; k < 3; k++) Leaf(Vector3.Lerp(fork, point, .38f + .29f * k), a + (k - 1) * 1.24f, .51f, .2f);
                if (growth == 0) continue;
                if (tree || form.Count > 0 || form.Crown >= 3) Bloom(point, .39f * opening, true);
                else Bud(point + Vector3.up * (.18f * opening), .15f * opening, .25f * opening, Flowers[form.Color]);
            }
            for (int i = 0; i < form.Count; i++)
            {
                part = 40 + i;
                Express(Joint(.13f + i * .12f), i, phase);
            }
        }
        if (view != NaturalView.Produce)
        {
            for (int j = 0; j < n; j++)
            {
                if (view == NaturalView.Side && j != 1 || trimmed && j % 3 == 1) continue;
                part = 20 + j;
                float v = j / (float)n, a = phase + j * 2.4f;
                float length = (rosette ? 1.64f : form.Body == 4 ? 1.3f : .92f) * (.95f + .14f * Sin(37 * a)) * (1 - .27f * v);
                float lift = (rosette ? .24f + .4f * v : form.Body == 4 ? .75f + v * .55f : .28f) + .12f * Cos(j);
                separation = Radial(a, .32f, -.12f);
                Leaf(Joint(rosette ? .075f + v * .18f : form.Body == 4 ? v * .42f : v * .95f), a, length, lift);
            }
        }
        if (view == NaturalView.Side) return;
        part = 2;
        separation = Vector3.zero;
        if (growth > 0) Bloom(Joint(1), size * (.18f + .82f * opening), false);
        else Bud(Joint(1), .09f, .12f, green);
    }

    /// <summary>叶宽、叶缘、反卷和起伏都在同一条叶脉上求值。</summary>
    private void Leaf(Vector3 point, float angle, float length, float lift)
    {
        int type = form.Blade;
        float width = length * (type switch { 0 => .19f, 1 => .4f, 2 => .24f, 3 => .3f, _ => .088f });
        Surface(small ? 4 : 8, small ? 6 : type == 3 ? 18 : 10, (u, t) =>
        {
            float x = u * 2 - 1, bend = Max(.0001f, Sin(PI * t));
            float curl = type == 2 ? .29f * Pow(t, 4) : 0;
            float span = width * Pow(bend, type is 1 or 3 ? .48f : .78f) * (type == 3 ? 1 + .24f * Sin(26 * t) : 1);
            return point + Radial(angle + .11f * Sin(angle + t * 3), length * t - curl,
                lift * t + .2f * bend + curl + .08f * x * x * bend + .09f * x * Sin(angle + 4 * t), x * span);
        }, Leaves[form.Base], Pattern.Leaf);
    }

    /// <summary>同一花托按选出的部件展开多层瓣片或果实。</summary>
    private void Bloom(Vector3 root, float size, bool side)
    {
        int crownPart = part;
        int kind = form.Crown;
        var paint = Flowers[form.Color];
        if (kind >= 3)
        {
            for (int i = 0; i < (kind == 3 ? 1 : 7); i++)
            {
                part = 100 * crownPart + i;
                float a = form.Pose + i * 2.4f;
                separation = Radial(a, .28f, i % 3 * .19f);
                var center = root + size * Radial(a, i == 0 ? 0 : .27f, .3f + i % 3 * .19f);
                Bud(center, (kind == 3 ? .51f : .233f) * size, (kind == 3 ? .6f : .24f) * size, paint, true);
            }
            for (int i = 0; i < 5; i++)
            {
                part = 100 * crownPart + 10 + i;
                separation = Radial(i * Tau / 5, .2f, -.25f);
                Leaf(root, i * Tau / 5, .52f * size, .24f * size);
            }
            separation = Vector3.zero;
            part = crownPart;
            return;
        }
        int layers = (kind == 0 ? 3 : kind == 1 ? 2 : 4) + (form.Count > 1 ? 1 : 0);
        if (side && small) layers = 1;
        for (int l = 0; l < layers; l++)
        {
            int count = (kind == 0 ? 10 : kind == 1 ? 6 : 14) - l;
            if (side && small) count = 6;
            for (int j = 0; j < count; j++)
            {
                // 每层最多十四瓣，独立编号使前排花瓣选中后仍能跟随转向。
                part = 100 * crownPart + 16 * l + j;
                float a = j * Tau / count + form.Pose + l * .84f, open = l / (float)layers;
                float length = (1.04f - .39f * open) * (1 + .069f * Cos(j * 12.4f + l));
                separation = Radial(a, .26f, .19f * l);
                Surface(small ? 4 : 8, small ? 5 : 12, (u, t) =>
                {
                    float x = 2 * u - 1, bend = Max(.0001f, Sin(PI * t));
                    float w = (kind == 2 ? .17f : .38f) * Pow(bend, kind == 1 ? .88f : .59f) * (1 - .25f * open);
                    float y = .08f * l + (.33f + open * .57f + .06f * Sin(13 * a)) * t + .18f * Pow(t, 4)
                        + .13f * bend * x * x - .12f * bend + (kind == 1 ? .16f * Sin(4 * t) : 0);
                    return root + size * Radial(a + .08f * t + .1f * x * bend, .065f + length * t + .09f * bend, y, w * x);
                }, paint, Pattern.Petal);
            }
        }
        part = crownPart;
        separation = Vector3.up * .69f;
        Bud(root + Vector3.up * (.42f * size), .25f * size, .37f * size, Gold);
        if (!small)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = Tau * i / 16;
                var tip = root + size * Radial(a, .22f + .04f * Sin(17 * i), .81f + .09f * Cos(i * 7));
                Stem(root + size * Radial(a, .09f, .46f), tip, .012f * size, Gold);
                Bud(tip, .04f * size, .04f * size, Gold);
            }
        }
        Bud(root + Vector3.up * (.82f * size), .12f * size, .12f * size, form.Latest == 0 ? Pearl : Jewels[form.Latest - 1]);
        separation = Vector3.zero;
    }

    /// <summary>从原节上长出晶枝、分叉雷脉或储热的囊珠。</summary>
    private void Express(Vector3 start, int layer, float phase)
    {
        for (int i = 0; i < 5; i++)
        {
            float a = phase + i * Tau / 5 + layer * .94f;
            var end = start + Radial(a, 1.34f + .12f * Sin(i * 5), .55f + .13f * layer + .21f * Sin(17 * i));
            var fork = Vector3.Lerp(start, end, .57f) + Radial(a, 0, .14f, .14f);
            switch (form.Mark(layer))
            {
                case 1:
                    Crystal(start, end, .16f, Snow, 3);
                    Crystal(Vector3.Lerp(start, end, .62f), end + Vector3.up * .28f, .1f, Snow, 0);
                    break;
                case 2:
                    Stem(start, fork, .05f, Violet);
                    Stem(fork, end, .047f, Violet);
                    Stem(fork, fork + Radial(a, .3f, .37f), .024f, Pearl);
                    Crystal(end, end + Vector3.up * .23f, .095f, Violet, 3);
                    break;
                case 3:
                    Stem(start, fork, .037f, Gold);
                    Stem(fork, end, .036f, Gold);
                    Bud(end, .13f, .19f, Amber, true);
                    break;
            }
        }
    }

    /// <summary>晶体沿生长轴构造棱面和切尖。双锥缩窄根部，薄片压扁侧轴。</summary>
    private void Crystal(Vector3 start, Vector3 end, float width, Color32[] paint, int type)
    {
        var axis = (end - start).normalized;
        var side = Vector3.Cross(axis, Abs(axis.z) > .93f ? Vector3.right : Vector3.forward).normalized;
        var front = Vector3.Cross(axis, side);
        int count = type switch { 1 => 5, 3 => 4, 4 => 7, _ => 6 };
        float height = type switch { 1 => .55f, 2 => .86f, 3 => .5f, 4 => .82f, _ => .76f };
        float foot = type switch { 1 => .46f, 3 => .08f, _ => .86f };
        Vector3 At(int i, float t, float amount)
        {
            float a = i * Tau / count + .31f * form.Pose + start.x;
            return Vector3.Lerp(start, end, t) + width * amount * (side * Cos(a) + front * Sin(a) * (type == 2 ? .34f : 1));
        }
        for (int i = 0; i < count; i++)
        {
            var a = At(i, height, 1);
            var b = At(i + 1, height, 1);
            Panel(At(i, 0, foot), At(i + 1, 0, foot), b, paint, Pattern.Prism, a);
            Panel(a, b, end, paint, Pattern.Tip);
            Panel(At(i, 0, foot), At(i + 1, 0, foot), start, paint, Pattern.Stone);
        }
    }

    private void Rock(Vector3 point, Vector3 scale, int seed)
    {
        var paint = Rocks[form.Color];
        Vector3 At(int i, float h, float w)
        {
            float a = i * Tau / 7;
            return point + Vector3.Scale(scale, Radial(a, w * (.94f + .12f * Cos(2 * a + seed)), h + .16f * Sin(a * 3 + seed)));
        }
        for (int i = 0; i < 7; i++)
        {
            var a = At(i, .52f, .86f);
            var b = At(i + 1, .52f, .86f);
            Panel(At(i, -.7f, .77f), At(i + 1, -.7f, .77f), b, paint, Pattern.Stone, a);
            Panel(a, b, point + Vector3.up * scale.y, paint, Pattern.Stone);
        }
    }

    /// <summary>同一母岩以脉向、晶簇、扇面、晶洞内缘或岩层表面为生长位置。</summary>
    private void Deposit()
    {
        var gem = Jewels[form.Blade];
        var wire = Veins[form.Base];
        float phase = form.Pose * 2.4f;
        int layers = form.Body == 2 ? 17 : form.Body == 3 ? 6 : 0;
        for (int i = 0; i < 10; i++)
        {
            float a = phase + Tau * i / 10;
            if (view == NaturalView.Produce || view == NaturalView.Side && i != 0) continue;
            part = 10 + i;
            var point = Radial(a, .98f, -.79f);
            separation = Radial(a, .29f, -.33f);
            Rock(point, new Vector3(.68f, .42f + .085f * Cos(a * 5), .65f), i);
            Crystal(point, point + Radial(a, .54f, .56f), .125f, wire, 3);
        }
        if (view == NaturalView.Side) return;
        part = 1;
        if (view == NaturalView.Whole) Rock(new Vector3(0, -.78f, 0), new Vector3(1.13f, .52f, 1.1f), form.Pose);
        for (int i = 0; i < layers; i++)
        {
            if (view == NaturalView.Produce && i > 0) break;
            part = 20 + i;
            bool cave = form.Body == 2;
            float a = Tau * i / layers;
            var point = cave ? new Vector3(1.2f * Sin(a), .28f + 1.14f * Cos(a), -.24f) :
                new Vector3(.14f * Cos(i * 3), i * .285f - .54f, -.06f);
            separation = cave ? new Vector3(.25f * Sin(a), .25f * Cos(a), -.22f) : Vector3.up * (i * .14f - .28f);
            if (view == NaturalView.Whole) Rock(point, cave ? Vector3.one * .58f : new Vector3(1.68f - .11f * i, .29f, 1.48f - .11f * i), i);
            for (int j = 0; j < (cave ? 1 : 7); j++)
            {
                var tip = cave ? new Vector3(.45f * Sin(a), .26f + .46f * Cos(a), .24f + .13f * Sin(i)) :
                    point + Radial(j * Tau / 7 + i * .26f, 1.83f - i * .11f, .25f);
                Crystal(point, tip, .265f, gem, form.Crown);
                Crystal(Vector3.Lerp(point, tip, .57f), tip + Vector3.up * .17f, .11f, wire, 3);
            }
        }
        if (layers == 0)
        {
            bool fan = form.Body == 1, needle = form.Body == 4;
            int count = fan ? 9 : needle ? 29 : 13;
            for (int i = 0; i < count; i++)
            {
                if (view == NaturalView.Produce && i > 0) break;
                part = 40 + i;
                float a = phase + 2.4f * i, d = Sqrt(i / (float)count);
                var start = Radial(a, d * .75f, -.81f);
                var tip = Radial(a, d * (1.47f + .32f * Cos(a)), 1.88f - 1.64f * d + .2f * Sin(i * 13));
                float angle = (i % 2 == 0 ? -1 : 1) * i * .16f;
                if (fan) tip = new Vector3(1.92f * Sin(angle), -.36f + 2.16f * Cos(angle), .34f * Sin(i * 14));
                float width = (fan ? .35f : needle ? .21f : .5f) * (1 - .47f * d);
                separation = tip.normalized * .48f;
                Crystal(start, tip, width, gem, form.Crown);
                Crystal(Vector3.Lerp(start, tip, .21f), Vector3.Lerp(start, tip, .61f) +
                    Radial(a, width * 1.42f, .17f, width * .63f), width * .39f, wire, form.Crown);
            }
        }
        if (view != NaturalView.Whole) return;
        for (int i = 0; i < form.Count * 6; i++)
        {
            part = 70 + i;
            float a = i * 2.4f;
            separation = Radial(a, .37f, 0);
            Crystal(Radial(a, 1.13f, -.77f), Radial(a, 1.68f, .31f + .32f * Cos(i)), .15f, Jewels[form.Mark(i / 6) - 1], 3);
        }
    }
}
