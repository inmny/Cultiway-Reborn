using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用有厚边和折面的暗片表现伏影。画面始终贴着本次实际经过的地皮。</summary>
internal sealed class GroundShadeDrawing : IDisposable
{
    /// <summary>根据真实止步原因选择翻散、压扁或自然收尖。</summary>
    internal enum Ending
    {
        /// <summary>暗面还在起势或滑行。</summary>
        Gliding,
        /// <summary>前缘碰到人物脚边。</summary>
        Contact,
        /// <summary>墙或地皮的边缘截住暗面。</summary>
        Blocked,
        /// <summary>暗面已经走完最大行程。</summary>
        Spent
    }

    /// <summary>每格像素数，以及局部画布的边长和中心像素。</summary>
    private const int Density = 12, CanvasSize = 48, Middle = CanvasSize / 2;

    /// <summary>暗缘、内暗面、浅侧面及反折时才露出的冷色内侧。</summary>
    private const string Rim = "#28243F", Ink = "#141225", Face = "#393451",
        Fold = "#5A547B", Turned = "#746C97", Reflection = "#A8ACDA";

    /// <summary>三片反折暗面依次失去支撑，从同一个真实触面分开。</summary>
    private static readonly (float Delay, float Across, float Travel, float Width, float Lift)[] Folds =
    [
        (0f, .02f, .83f, .33f, .27f),
        (.033f, -.42f, .60f, .16f, .18f),
        (.057f, .37f, .66f, .18f, .21f)
    ];

    /// <summary>实际出手方向及与它垂直的地面方向。</summary>
    private readonly Vector2 forward, side;

    /// <summary>跟随前缘或触面的小画布，以及对应的世界中心。</summary>
    private readonly PixelWorldCanvas canvas;
    private Vector2 centre;

    /// <summary>用与碰撞一致的地皮规则裁剪每帧图形。</summary>
    private readonly Func<Vector2, bool> openGround;

    /// <summary>把伏影画在原版人物脚下的画层。</summary>
    /// <param name="root">本次世界的特效根节点。</param>
    /// <param name="direction">实际出手方向。</param>
    /// <param name="openGround">原版可通过地皮的查询。</param>
    internal GroundShadeDrawing(Transform root, Vector2 direction, Func<Vector2, bool> openGround)
    {
        forward = direction;
        side = new Vector2(-direction.y, direction.x);
        this.openGround = openGround;
        canvas = new PixelWorldCanvas(root, "伏影 · 暗面", RenderSortingLayerNames.Objects_4, -108,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>碰到脚边时留出翻散拍，遇阻或力尽时更快收回。</summary>
    /// <param name="ending">实际停止原因。</param>
    internal static float Life(Ending ending) => ending switch
    {
        Ending.Contact => .29f,
        Ending.Blocked => .115f,
        _ => .17f
    };

    /// <summary>根据实际阶段重画实色暗面，再裁掉无地皮和墙格上的像素。</summary>
    /// <param name="ending">当前阶段或停止原因。</param>
    /// <param name="origin">离手时的脚点。</param>
    /// <param name="face">实际扫掠边最前面的地图位置。</param>
    /// <param name="width">扫掠边当时的半宽。</param>
    /// <param name="glideAge">离手后的世界秒数，起势时为负。</param>
    /// <param name="impact">实际接触面及其高度。</param>
    /// <param name="endAge">停止滑行后经过的世界秒数。</param>
    internal void Draw(Ending ending, Vector2 origin, Vector2 face, float width, float glideAge,
        Vector3 impact, float endAge, float lift = 0f)
    {
        Vector2 anchor = ending is Ending.Contact or Ending.Blocked ? (Vector2)impact : face;
        centre = new Vector2(Mathf.Round(anchor.x * Density), Mathf.Round(anchor.y * Density)) / Density;
        canvas.Place(centre + Vector2.up * lift, false);
        canvas.Clear();

        float length = Mathf.Min(1.44f, Vector2.Dot(face - origin, forward));
        switch (ending)
        {
            case Ending.Gliding when glideAge < 0f:
                float gather = Mathf.Clamp01(1f + glideAge / GroundShadeCast.ReleaseAt);
                DrawGlide(origin + forward * (.09f + .13f * gather), .15f + .32f * gather,
                    .09f + .15f * gather, 0f, .78f * gather);
                break;
            case Ending.Gliding:
                DrawGlide(face, length, width, glideAge, 1f);
                break;
            case Ending.Contact:
                float peel = PixelMotion.EaseOut(endAge / .135f);
                DrawGlide(face - forward * (.12f * peel), length * (1f - peel),
                    width * (1f - .34f * peel), glideAge - endAge, 1f - peel);
                DrawImpact(impact, endAge);
                break;
            case Ending.Blocked:
                DrawBlocked(impact, width, endAge);
                break;
            case Ending.Spent:
                float close = PixelMotion.EaseOut(endAge / Life(ending));
                DrawGlide(face - forward * (.20f * close), length * (1f - .8f * close),
                    width * (1f - .84f * close), glideAge, 1f - close);
                break;
        }

        if (lift <= .12f) ClipToGround();
        canvas.Publish();
    }

    /// <summary>不规则暗片随滑行略微改换厚薄，折线两边都有成块的实体颜色。</summary>
    /// <param name="nose">实际前缘位置。</param>
    /// <param name="length">从前缘向后可见的暗面长度。</param>
    /// <param name="width">前缘实际半宽。</param>
    /// <param name="age">离手后的世界秒数。</param>
    /// <param name="opacity">本次画面整体的不透明程度。</param>
    private void DrawGlide(Vector2 nose, float length, float width, float age, float opacity)
    {
        if (length <= 0f || width <= 0f || opacity <= 0f) return;
        float curl = Mathf.Sin(age * 37f), bias = Mathf.Sin(age * 23f + .8f);
        float tail = -.25f + bias * .26f, crease = .07f + curl * .14f;
        Vector2 At(float back, float across) => Screen(nose, -length * back, width * across);

        canvas.Poly(Rim, opacity, At(0f, -.53f), At(.018f, .52f), At(.17f, .96f), At(.36f, .89f),
            At(.60f, .64f + .09f * curl), At(.78f, .24f), At(1f, tail), At(.76f, tail - .22f),
            At(.58f, -.56f), At(.39f, -.89f), At(.17f, -.98f));
        canvas.Poly(Face, opacity, At(.038f, -.54f), At(.04f, .47f), At(.17f, .84f), At(.37f, .74f),
            At(.60f, .47f), At(.82f, tail + .08f), At(.61f, crease - .07f), At(.27f, -.38f), At(.11f, -.73f));
        canvas.Poly(Ink, opacity, At(.095f, -.51f), At(.13f, .38f), At(.27f, crease + .20f),
            At(.55f, .15f + crease), At(.77f, tail), At(.54f, -.44f), At(.37f, -.76f), At(.20f, -.69f));
        canvas.Poly(Fold, .84f * opacity, At(.045f, -.16f), At(.047f, .47f), At(.17f, .77f),
            At(.33f + .08f * curl, .62f), At(.19f, .42f), At(.10f, crease));
    }

    /// <summary>真实脚边触面先露出反折内侧，三片暗面随后朝来向的前方翻散。</summary>
    /// <param name="impact">扫掠得出的真实触面及其离地高度。</param>
    /// <param name="age">实际接触后经过的世界秒数。</param>
    private void DrawImpact(Vector3 impact, float age)
    {
        Vector2 root = impact;
        foreach (var fold in Folds)
        {
            float local = age - fold.Delay;
            if (local < 0f || local >= .225f) continue;

            float part = local / .225f, roll = Mathf.Sin(Mathf.PI * part);
            float spread = PixelMotion.EaseOut(part), opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.46f, 1f, part));
            float ahead = fold.Travel * .67f * spread, across = fold.Across * (.40f + .72f * spread);
            float width = fold.Width * (1f - .62f * part);
            float length = (.23f + .29f * roll) * (1f - .64f * part);
            float height = impact.z * (1f - part) + fold.Lift * roll;
            float slant = fold.Across * .30f;
            Vector2 At(float along, float cross, float lift) =>
                Screen(root, ahead + along * length, across + cross * width + slant * along, height * lift);

            canvas.Poly(Rim, opacity, At(-.72f, -.48f, .24f), At(-.43f, .85f, .45f),
                At(.27f, 1f, .81f), At(.70f, .49f, 1.02f), At(1f, -.17f, .80f), At(.35f, -.83f, .37f),
                At(-.23f, -1f, .16f));
            canvas.Poly(Ink, opacity, At(-.64f, -.52f, .24f), At(-.41f, .60f, .43f),
                At(.20f, .55f, .72f), At(.50f, .12f, .64f), At(.29f, -.66f, .33f), At(-.20f, -.86f, .18f));
            canvas.Poly(Fold, opacity, At(-.20f, .08f, .45f), At(.29f, .88f, .81f), At(.70f, .45f, 1.02f),
                At(.92f, -.15f, .79f), At(.49f, -.38f, .54f), At(.23f, .38f, .73f));
            if (age < .095f && fold.Delay == 0f)
            {
                float flash = 1f - Mathf.InverseLerp(.038f, .095f, age);
                canvas.Poly(Turned, flash, At(.15f, .29f, .66f), At(.44f, .73f, .92f),
                    At(.68f, .41f, 1f), At(.58f, -.22f, .67f), At(.37f, .04f, .61f));
                canvas.Poly(Reflection, .86f * flash, At(.15f - .63f * (1f - flash), .08f, .66f),
                    At(.43f, .60f, .91f), At(.68f, .44f, 1f), At(.53f, -.14f, .72f));
            }
        }
    }

    /// <summary>碰到挡格时只把暗面压在有地皮的一侧，然后收回。</summary>
    /// <param name="impact">实际方格触面。</param>
    /// <param name="width">停下当刻的前缘半宽。</param>
    /// <param name="age">停止后已经经过的秒数。</param>
    private void DrawBlocked(Vector2 impact, float width, float age)
    {
        float close = PixelMotion.EaseOut(age / Life(Ending.Blocked));
        Vector2 lip = impact - forward * (.06f + .21f * close);
        DrawGlide(lip, .67f * (1f - .75f * close), width * (1f - .75f * close), 0f, 1f - close);
    }

    /// <summary>把原版地面坐标和相对地面的少量厚度换到俯视画布。</summary>
    /// <param name="root">当前实际前缘或触面。</param>
    /// <param name="ahead">沿前进方向的偏移。</param>
    /// <param name="across">沿横方向的偏移。</param>
    /// <param name="height">原版屏幕上向上投影的厚度。</param>
    private Vector2 Screen(Vector2 root, float ahead, float across, float height = 0f)
    {
        Vector2 point = root + forward * ahead + side * across - centre;
        return new Vector2(Middle + point.x * Density, Middle - (point.y + height) * Density);
    }

    /// <summary>即便是翻起的薄片，投到墙格和无地面格里的像素也不显示。</summary>
    private void ClipToGround()
    {
        canvas.CutTiles(centre, openGround);
    }

    /// <summary>释放这次画在原版世界里的暗面。</summary>
    public void Dispose() => canvas.Dispose();
}
