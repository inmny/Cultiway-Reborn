using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CopperHookCast
{
    /// <summary>原版地块的绘制密度及短绳与钩头共用的画幅。</summary>
    private const int Density = 16, CanvasSize = 112;

    /// <summary>手绘铜钩，从系绳的钩柄接到翻回来的钩尖。点号留空。</summary>
    private static readonly string[] HookPixels =
    [
        "......dddd.",
        ".....dcccsd",
        "..dddccllcd",
        ".dsdcd...sd",
        "dscscd...sd",
        ".ddsd...dcd",
        "........dcd",
        "......dccd.",
        "......dd..."
    ];
    private static readonly Vector2[] HookRows = PackHook();

    /// <summary>每行分成两段，像素编号用五进制压进两个整数。</summary>
    private static Vector2[] PackHook()
    {
        const string materials = ".dscl";
        var rows = new Vector2[HookPixels.Length];
        for (int row = 0; row < rows.Length; row++)
        {
            string art = HookPixels[row];
            int left = 0, right = 0;
            for (int column = art.Length - 1; column >= 6; column--)
                right = right * 5 + materials.IndexOf(art[column]);
            for (int column = 5; column >= 0; column--)
                left = left * 5 + materials.IndexOf(art[column]);
            rows[row] = new Vector2(left, right);
        }
        return rows;
    }

    /// <summary>铜的暗边、翻出的暗侧、厚面及一小截亮边。</summary>
    private static readonly Rgba32 Dark = new(48, 31, 28), SideCopper = new(122, 65, 44),
        Copper = new(200, 112, 65), Rim = new(243, 177, 109);

    /// <summary>贴地影、暗绳与前方铜钩各保留原版人物的图层关系。</summary>
    private PixelWorldCanvas ground, cord, metal;
    private Vector2 centre;
    private Vector2Int canvasSize;

    /// <summary>把三张透明画布固定在施法路线附近。</summary>
    private void CreateDrawing()
    {
        float margin = appearance.Target > 1f ? 2f + 2.6f * appearance.Target : 3f;
        canvasSize = anchor.HasValue
            ? new Vector2Int(Mathf.CeilToInt((Mathf.Abs(forward.x) * flightDistance + margin) * Density),
                Mathf.CeilToInt((Mathf.Abs(forward.y) * flightDistance + margin) * Density))
            : Vector2Int.one * CanvasSize;
        centre = foot + forward * (anchor.HasValue ? flightDistance * .5f : 1.8f) + Vector2.up * .15f;
        ground = Own(new PixelWorldCanvas(Root, "铜钩贴地影", RenderSortingLayerNames.Objects_4, -105,
            canvasSize.x, canvasSize.y, Density));
        cord = Own(new PixelWorldCanvas(Root, "铜钩短绳", RenderSortingLayerNames.Objects_4, -63,
            canvasSize.x, canvasSize.y, Density));
        metal = Own(new PixelWorldCanvas(Root, "铜钩钩头", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSize.x, canvasSize.y, Density));
        ground.Place(centre, false);
        cord.Place(centre, false);
        metal.Place(centre, false);
    }

    /// <summary>原版整身先收腕、再送身，最后以一次短促的反向重心交代拽动。</summary>
    /// <param name="actor">这次要画的原人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;

        float throwBeat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Windup - .045f, Windup + .045f, time));
        float load = Mathf.InverseLerp(0f, Windup * .6f, time) * (1f - throwBeat);
        float reach = throwBeat * (1f - Mathf.InverseLerp(Windup + .035f, Windup + .17f, time));
        float tug = pulling ? 1f - Mathf.SmoothStep(0f, 1f, (time - pullAt) / .18f) : 0f;
        Vector3 shift = (Vector3)(forward * (.20f * reach - .14f * load - .19f * tug)) -
            Vector3.forward * (.06f * load + .045f * tug);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .62f,
            renderer.transform.position, scale, null, new Vector2(0f, -.05f * tug),
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : null);
        return true;
    }

    /// <summary>画出扬起、翻扣和收回的同一枚铜钩。短绳随着真实止点而收紧或垂落。</summary>
    private void Draw()
    {
        float wind = Mathf.InverseLerp(0f, Windup, time);
        float flying = Mathf.InverseLerp(Windup, reachAt, time);
        float returning = ending != Ending.Flying && returnAt >= 0f
            ? Mathf.InverseLerp(0f, ReturnTime, time - returnAt) : 0f;
        float grip = ending == Ending.Caught
            ? Mathf.SmoothStep(0f, 1f, (time - stoppedAt) / CaughtBeat) * (1f - returning) : 0f;
        float slack = ending == Ending.Caught ? 1f - grip : 1f;
        float opacity = released ? 1f - Mathf.InverseLerp(.73f, 1f, returning) : Mathf.Lerp(.48f, 1f, wind);

        Vector3 hand = AtHeight(foot + forward * .21f, .50f);
        Vector3 point = head;
        float turn = -.22f + .27f * (1f - flying);
        if (!released)
        {
            float arc = Mathf.Sin(wind * Mathf.PI);
            point = AtHeight(foot + forward * Mathf.Lerp(-.21f, 0f, wind) - side * (.29f * arc),
                HookHeight + .26f * arc);
            turn = Mathf.Lerp(-1.10f, .06f, wind);
        }
        else if (ending != Ending.Flying)
        {
            point = Vector3.Lerp(head, hand, Mathf.SmoothStep(0f, 1f, returning));
            turn += 1.14f * grip + 1.46f * returning;
            if (ending == Ending.Wall)
                turn -= .48f * (1f - Mathf.InverseLerp(0f, .32f, returning));
        }

        Vector2 axis = forward * Mathf.Cos(turn) + side * Mathf.Sin(turn);
        Vector2 projected = (Vector2)point + Vector2.up * point.z;
        float width = Mathf.Lerp(.88f, .74f, grip) * (1f - .26f * returning);
        if (anchor.HasValue) width *= 1.6f;
        ground.Clear();
        cord.Clear();
        metal.Clear();

        if (appearance.Target > 1f)
            DrawGrandHook(point, axis, hand, grip, slack, returning, opacity);
        else
        {
            ground.Disc(Canvas(point), 3.8f * width, 1.5f, "#362922", .29f * opacity);
            DrawCord(projected - axis * (.24f * width), (Vector2)hand + Vector2.up * hand.z,
                slack, flying, returning, opacity);
            DrawMetal(projected, axis, width, opacity, grip, turn);
        }
        DrawContact();

        ground.Publish();
        cord.Publish();
        metal.Publish();
    }

    /// <summary>只在钩尾留下弯垂的短麻绳。几处捻纹断开，扣住时拉平并随收钩缩短。</summary>
    /// <param name="tail">挂在铜柄末端的绳头。</param>
    /// <param name="hand">施术者原版画面中的挂点。</param>
    /// <param name="slack">绳的松垂程度。</param>
    /// <param name="flight">去程已飞出的比例。</param>
    /// <param name="back">收回的比例。</param>
    /// <param name="opacity">本次收尽时的透明度。</param>
    private void DrawCord(Vector2 tail, Vector2 hand, float slack, float flight, float back, float opacity)
    {
        Vector2 difference = hand - tail;
        float length = Mathf.Min(difference.magnitude, Mathf.Lerp(1.55f, 1.13f, slack) * (1f - .76f * back));
        if (anchor.HasValue) length = difference.magnitude;
        if (length < .08f) return;

        Vector2 direction = difference.normalized;
        Vector2 previous = Canvas(tail);
        for (int link = 1; link <= 8; link++)
        {
            float progress = link / 8f;
            float droop = Mathf.Sin(progress * Mathf.PI) * (.045f + .19f * slack) *
                Mathf.Min(1f, length) * (.68f + .32f * flight);
            Vector2 next = Canvas(tail + direction * (length * progress) - Vector2.up * droop);
            float alpha = opacity * Mathf.Lerp(.88f, .42f, progress);
            cord.Bar(previous, next, anchor.HasValue ? 3.35f : link < 5 ? .91f : .60f,
                "#3c2924", anchor.HasValue ? opacity * .87f : alpha);
            if (anchor.HasValue)
                cord.Bar(Vector2.Lerp(previous, next, .01f), Vector2.Lerp(previous, next, .99f), 1.85f,
                    slack < .4f ? "#ffd98a" : "#c89861", opacity * .96f);
            else if (link is 1 or 3 or 5)
                cord.Bar(Vector2.Lerp(previous, next, .20f), Vector2.Lerp(previous, next, .78f),
                    .48f, "#96714b", alpha * .86f);
            previous = next;
        }
    }

    /// <summary>把翻转后的手绘铜钩逐像素落到世界画布，实色边缘随着受力露出暗侧。</summary>
    /// <param name="point">钩头的实际显示位置，已加离地高度。</param>
    /// <param name="axis">这一拍钩柄向前的方向。</param>
    /// <param name="width">翻扣时钩柄露出的宽度。</param>
    /// <param name="opacity">收尽时的铜面能见度。</param>
    /// <param name="grip">翻扣时照到一小截棱边的强度。</param>
    /// <param name="turn">钩头这一拍的翻转程度。</param>
    private void DrawMetal(Vector2 point, Vector2 axis, float width, float opacity, float grip, float turn)
    {
        Vector2 pivot = (point - centre) * Density + (Vector2)canvasSize * .5f;
        Vector2 up = new(-axis.y, axis.x);
        if (forward.x < 0f) up = -up;
        float depth = 1.10f * width, span = Mathf.Lerp(.91f, 1.17f, grip);
        byte alpha = (byte)Mathf.RoundToInt(opacity * 255f);
        int reach = anchor.HasValue ? 13 : 9;
        metal.Copper(new Vector4(pivot.x, canvasSize.y - pivot.y, axis.x, axis.y),
                new Vector4(up.x, up.y, depth, span), new Vector4(grip, turn, reach, alpha / 255f), HookRows);
    }

    /// <summary>实际碰上时给触点两粒低亮铜光，真正走动才留脚边短擦痕。</summary>
    private void DrawContact()
    {
        if (ending is Ending.Caught or Ending.Wall)
        {
            float flash = 1f - Mathf.InverseLerp(.034f, .095f, time - stoppedAt);
            if (flash > 0f)
            {
                Vector2 point = Canvas((Vector2)impact + Vector2.up * impact.z);
                metal.Box(point.x - 1f, point.y - 1f, 2f, 2f, "#f0bc81", .90f * flash);
                metal.Box(point.x + 2f, point.y - 3f, 1f, 1f, "#d79359", .75f * flash);
            }
        }
        if (!pulling || caught?.data != caughtData || caught?.isAlive() != true) return;

        Vector2 position = caught.current_position;
        float moved = Vector2.Dot(pullFoot - position, forward);
        float opacity = .62f * (1f - Mathf.InverseLerp(PullTime, PullTime + .09f, time - pullAt));
        if (moved <= .045f || opacity <= 0f) return;
        ground.Bar(Canvas(pullFoot - side * .09f), Canvas(position - side * .09f), .67f, "#584233", opacity);
        ground.Bar(Canvas(pullFoot + side * .11f), Canvas(Vector2.Lerp(pullFoot, position, .73f) + side * .11f),
            .55f, "#957456", opacity);
    }

    /// <summary>把原版俯视位置换成从画布左上角数的像素。</summary>
    /// <param name="point">已投到原版相机平面的位置。</param>
    private Vector2 Canvas(Vector2 point) =>
        new((point.x - centre.x) * Density + canvasSize.x * .5f,
            canvasSize.y * .5f - (point.y - centre.y) * Density);
}
