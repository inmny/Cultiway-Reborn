using Cultiway.Const;
using Cultiway.Content.Const;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>修仙地图特效共用的像素素材。暗边、本色、亮面与闪光各占独立色阶。</summary>
internal static class CultivationInk
{
    /// <summary>一段拉长的气流，尖端朝右。</summary>
    internal static readonly PixelImage Stream = Ink(
        "...1222221...", ".1223333322..", "1233444443321", ".1222332221..", "...11111.....");

    /// <summary>四瓣星芒用于刚凝成的灵力。</summary>
    internal static readonly PixelImage Star = Ink(
        "...2...", "...3...", "..232..", "2344432", "..232..", "...3...", "...2...");

    /// <summary>结丹后的金丹，外壳、丹纹与反光分层。</summary>
    internal static readonly PixelImage Pill = Ink(
        "...222...", "..23332..", ".2344432.", "234433322", "233332232", "232223232", ".2223321.", "..12221..", "...111...");

    /// <summary>裂丹时中央裂口贯通，两侧壳面仍保留反光。</summary>
    internal static readonly PixelImage CrackedPill = Ink(
        "..23.22..", ".234.332.", ".234.432.", "2343..322", "233.3.232", "232.23.32", ".22.33.1.", "..1.221..", "....11...");

    /// <summary>元婴的盘坐虚影，头、双肩和交叠的衣摆能单独辨认。</summary>
    internal static readonly PixelImage Soul = Ink(
        ".....2.....", "....343....", "....342....", ".....3.....", "...23332...", "..2343422..",
        "..3313122..", "...23322...", ".233222332.", "23443322332", ".222333221.", "...11111...");

    /// <summary>短促落到角色头顶的分叉雷光。</summary>
    internal static readonly PixelImage Lightning = Ink(
        ".....343.", "....343..", "...343...", ".23343...", "2343433..", "...33443.",
        ".....343.", "....343..", "...3432..", "..343....", "..32.....", ".32......");

    /// <summary>祥云与云座共用的有暗腹的云团。</summary>
    internal static readonly PixelImage Cloud = Ink(
        ".....333........", "....34433..333..", "..334444333443..", ".34444334444432.",
        "2344333443334432", "233332233332322.", ".2222112222221..", "..111...1111....");

    /// <summary>境界越高，脚下多出内环与定向刻纹。</summary>
    private static readonly PixelImage[] Seals = { Seal(0), Seal(1), Seal(2), Seal(3), Seal(4) };

    /// <summary>金锋、青叶、水滴、火舌、砂岩、阴月、阳芒和混沌裂晶各有自己的剪影。</summary>
    private static readonly PixelImage[] Elements =
    {
        Ink("....3", "...43", "..432", ".432.", "32..."),
        Ink("..333", ".3432", "3342.", "342..", "21..."),
        Ink("..3..", ".343.", ".443.", "23432", ".222."),
        Ink("..3..", "..43.", "2343.", "24432", ".232."),
        Ink(".332.", "34432", "23432", ".2211"),
        Ink("..33.", ".34..", "233..", "2343.", ".2332"),
        Star,
        Ink(".32..", "3432.", ".3443", ".3432", "..2.1")
    };

    /// <summary>同一种灵根的飞行、环绕和落地反馈使用同一套颜色。</summary>
    internal static Color ElementColor(int index) => index switch
    {
        ElementIndex.Iron => RealmColors.IronElement,
        ElementIndex.Wood => new Color(.43f, .96f, .48f),
        ElementIndex.Water => new Color(.35f, .80f, 1f),
        ElementIndex.Fire => new Color(1f, .43f, .24f),
        ElementIndex.Earth => new Color(.88f, .62f, .37f),
        ElementIndex.Neg => new Color(.66f, .52f, 1f),
        ElementIndex.Pos => new Color(1f, .91f, .65f),
        _ => new Color(.98f, .43f, .84f)
    };

    /// <summary>取得对应材质的像素轮廓。</summary>
    internal static PixelImage Element(int index) => Elements[index];

    /// <summary>取得对应境界的脚下纹样。</summary>
    internal static PixelImage RealmSeal(int level) => Seals[Mathf.Clamp(level, 0, Seals.Length - 1)];

    /// <summary>为指定角度和半径计算俯视椭圆上的位置。</summary>
    internal static Vector2 Orbit(float angle, float radius, float flatten = .45f) =>
        new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * flatten);

    /// <summary>用一连串渐细的灵气笔触画开放的弧，暗边随每片纹理一起转动。</summary>
    internal static void Arc(IWorldStamp drawing, Vector3 center, float radius, float flatten, float start,
        float span, int count, float width, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            float fraction = (i + .5f) / count;
            float angle = start + span * fraction;
            Vector2 axis = new(-Mathf.Sin(angle), Mathf.Cos(angle) * flatten);
            Color tint = color;
            tint.a *= Mathf.Lerp(.25f, 1f, fraction);
            drawing.Stamp(Stream, center + (Vector3)Orbit(angle, radius, flatten), width * (.42f + .58f * fraction), tint,
                Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg);
        }
    }

    /// <summary>由外向内铺暗槽、亮边和刻纹，沿像素格压扁形成贴地法印。</summary>
    private static PixelImage Seal(int realm)
    {
        const int width = 40, height = 20;
        var image = new PixelSurface(width, height);
        image.Shade(new PixelRect(0, 0, width, height), (x, y) =>
        {
            float px = (x - 19.5f) / 19f, py = (y - 9.5f) / 9f;
            float radius = Mathf.Sqrt(px * px + py * py);
            float angle = Mathf.Atan2(py, px);
            float phase = Mathf.Cos(angle * (3 + realm));
            if (radius > 1f) return null;
            if (realm == 0 && phase < .08f) return null;
            if (radius > .92f) return Shade(1);
            if (radius > .81f) return Shade(phase > .62f ? 4 : 2);
            if (realm >= 1 && radius > .67f && phase > .78f) return Shade(3);
            if (realm >= 2 && radius is > .49f and < .58f && phase > -.65f) return Shade(2);
            if (realm >= 3 && radius is > .25f and < .43f && Mathf.Abs(phase) > .90f) return Shade(3);
            return null;
        });
        return image.Capture();
    }

    /// <summary>从顶行向下录入像素轮廓。</summary>
    internal static PixelImage Ink(params string[] rows)
    {
        var image = new PixelSurface(rows[0].Length, rows.Length);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] != '.') image.Set(x, rows.Length - 1 - y, Shade(rows[y][x] - '0'));
        return image.Capture();
    }

    /// <summary>四阶明暗允许同一张图按灵力的实际颜色染色。</summary>
    private static Rgba32 Shade(int level) => level switch
    {
        1 => new Rgba32(35, 43, 54),
        2 => new Rgba32(112, 128, 147),
        3 => new Rgba32(205, 224, 233),
        _ => new Rgba32(255, 255, 255)
    };
}
