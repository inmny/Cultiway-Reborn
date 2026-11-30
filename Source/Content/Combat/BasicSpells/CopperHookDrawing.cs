using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CopperHookCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按已确认的钩头与脚点提交铜钩、绳索和贴地影。</summary>
internal sealed partial class CopperHookDrawing : IDisposable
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

    /// <summary>贴地影、暗绳与前方铜钩各保留原版人物的图层关系。</summary>
    private readonly PixelWorldCanvas ground, cord, metal;
    private readonly Vector2 centre, foot, forward, side;
    private readonly Vector2Int canvasSize;
    private readonly float height;
    private readonly bool longCord;
    private readonly SpellAppearance appearance;
    private readonly Action<Vector3, float, float> grandOpening;

    /// <summary>把三张透明画布固定在施法路线附近。</summary>
    /// <param name="root">画层所属的物件。</param>
    /// <param name="origin">原版脚点上方的出手位置。</param>
    /// <param name="direction">从发钩处指向瞄点的方向。</param>
    /// <param name="flightDistance">到瞄点的世界距离。</param>
    /// <param name="longCord">城区侧锚使用带铜节的长索。</param>
    /// <param name="appearance">城区巨相的大小及生长时间。</param>
    /// <param name="grandOpening">巨相张满时记录实际位置。</param>
    internal CopperHookDrawing(Transform root, Vector3 origin, Vector2 direction, float flightDistance,
        bool longCord = false, SpellAppearance appearance = default, Action<Vector3, float, float> grandOpening = null)
    {
        foot = origin;
        height = origin.z;
        forward = direction;
        side = new Vector2(-forward.y, forward.x);
        this.longCord = longCord;
        this.appearance = appearance;
        this.grandOpening = grandOpening;
        float margin = appearance.Target > 1f ? 2f + 2.6f * appearance.Target : 3f;
        bool wide = longCord || flightDistance > CopperHookCast.Range;
        canvasSize = wide
            ? new Vector2Int(Mathf.CeilToInt((Mathf.Abs(forward.x) * flightDistance + margin) * Density),
                Mathf.CeilToInt((Mathf.Abs(forward.y) * flightDistance + margin) * Density))
            : Vector2Int.one * CanvasSize;
        centre = foot + forward * (wide ? flightDistance * .5f : 1.8f) + Vector2.up * .15f;
        ground = new PixelWorldCanvas(root, "铜钩贴地影", RenderSortingLayerNames.Objects_4, -105,
            canvasSize.x, canvasSize.y, Density);
        cord = new PixelWorldCanvas(root, "铜钩短绳", RenderSortingLayerNames.Objects_4, -63,
            canvasSize.x, canvasSize.y, Density);
        metal = new PixelWorldCanvas(root, "铜钩钩头", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSize.x, canvasSize.y, Density);
        ground.Place(centre, false);
        cord.Place(centre, false);
        metal.Place(centre, false);
    }

    /// <summary>原版整身先收腕、再送身，最后以一次短促的反向重心交代拽动。</summary>
    /// <param name="renderer">原版整身贴图。</param>
    /// <param name="forward">从手边指向瞄点的方向。</param>
    /// <param name="time">从收腕起经过的世界秒数。</param>
    /// <param name="windup">蓄势时长。</param>
    /// <param name="pullAge">开始拉动后经过的时间，负数表示尚未拉动。</param>
    internal static bool PaintBody(SpriteRenderer renderer, Vector2 forward, float time, float windup, float pullAge)
    {
        if (renderer.sprite == null) return false;

        float throwBeat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(windup - .045f, windup + .045f, time));
        float load = Mathf.InverseLerp(0f, windup * .6f, time) * (1f - throwBeat);
        float reach = throwBeat * (1f - Mathf.InverseLerp(windup + .035f, windup + .17f, time));
        float tug = pullAge >= 0f ? 1f - Mathf.SmoothStep(0f, 1f, pullAge / .18f) : 0f;
        Vector3 shift = (Vector3)(forward * (.20f * reach - .14f * load - .19f * tug)) -
            Vector3.forward * (.06f * load + .045f * tug);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .62f,
            renderer.transform.position, scale, null, new Vector2(0f, -.05f * tug),
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : null);
        return true;
    }

    /// <summary>画出扬起、翻扣和收回的同一枚铜钩。短绳随着真实止点而收紧或垂落。</summary>
    /// <param name="head">当前的实际钩头。</param>
    /// <param name="impact">第一次接触的位置。</param>
    /// <param name="ending">外飞、命中、撞墙或落空。</param>
    /// <param name="time">从收腕起经过的世界秒数。</param>
    /// <param name="windup">蓄势时长。</param>
    /// <param name="flightTime">畅通时的飞行时长。</param>
    /// <param name="stoppedAt">去程结束时刻。</param>
    /// <param name="returnAt">开始收回的时刻。</param>
    /// <param name="released">铜钩是否已经离手。</param>
    /// <param name="pullFoot">开始拉动时的人物脚点。</param>
    /// <param name="pullEnd">拉动后的人物脚点，未拉动时为空。</param>
    /// <param name="pullAt">开始拉动的时间。</param>
    /// <param name="pullTime">贴地拉动的时长。</param>
    /// <param name="size">铜面的显示倍率。</param>
    internal void Draw(Vector3 head, Vector3 impact, Ending ending, float time, float windup, float flightTime,
        float stoppedAt, float returnAt, bool released, Vector2 pullFoot, Vector2? pullEnd, float pullAt,
        float pullTime, float size = 1f)
    {
        float wind = Mathf.InverseLerp(0f, windup, time);
        float flying = Mathf.InverseLerp(0f, flightTime, time - windup);
        float returning = ending != Ending.Flying && returnAt >= 0f
            ? Mathf.InverseLerp(0f, ReturnTime, time - returnAt) : 0f;
        float grip = ending == Ending.Caught
            ? Mathf.SmoothStep(0f, 1f, (time - stoppedAt) / CaughtBeat) * (1f - returning) : 0f;
        float slack = ending == Ending.Caught ? 1f - grip : 1f;
        float opacity = released ? 1f - Mathf.InverseLerp(.73f, 1f, returning) : Mathf.Lerp(.48f, 1f, wind);

        Vector3 hand = AtHeight(foot + forward * .21f, height + .14f);
        Vector3 point = head;
        float turn = -.22f + .27f * (1f - flying);
        if (!released)
        {
            float arc = Mathf.Sin(wind * Mathf.PI);
            point = AtHeight(foot + forward * Mathf.Lerp(-.21f, 0f, wind) - side * (.29f * arc),
                height + .26f * arc);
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
        float width = Mathf.Lerp(.88f, .74f, grip) * (1f - .26f * returning) * size;
        if (longCord) width *= 1.6f;
        ground.Clear();
        cord.Clear();
        metal.Clear();

        if (appearance.Target > 1f)
            DrawGrandHook(point, axis, hand, grip, slack, returning, opacity, time, windup, released);
        else
        {
            ground.Disc(Canvas(point), 3.8f * width, 1.5f, "#362922", .29f * opacity);
            DrawCord(projected - axis * (.24f * width), (Vector2)hand + Vector2.up * hand.z,
                slack, flying, returning, opacity);
            DrawMetal(projected, axis, width, opacity, grip, turn, size);
        }
        DrawContact(ending, impact, time - stoppedAt, pullFoot, pullEnd, time - pullAt, pullTime);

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
        if (longCord) length = difference.magnitude;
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
            cord.Bar(previous, next, longCord ? 3.35f : link < 5 ? .91f : .60f,
                "#3c2924", longCord ? opacity * .87f : alpha);
            if (longCord)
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
    /// <param name="size">铜面的显示倍率。</param>
    private void DrawMetal(Vector2 point, Vector2 axis, float width, float opacity, float grip, float turn, float size)
    {
        Vector2 pivot = (point - centre) * Density + (Vector2)canvasSize * .5f;
        Vector2 up = new(-axis.y, axis.x);
        if (forward.x < 0f) up = -up;
        float depth = 1.10f * width, span = Mathf.Lerp(.91f, 1.17f, grip);
        byte alpha = (byte)Mathf.RoundToInt(opacity * 255f);
        int reach = Mathf.CeilToInt((longCord ? 13 : 9) * Mathf.Max(1f, size));
        metal.Copper(new Vector4(pivot.x, canvasSize.y - pivot.y, axis.x, axis.y),
                new Vector4(up.x, up.y, depth, span), new Vector4(grip, turn, reach, alpha / 255f), HookRows);
    }

    /// <summary>实际碰上时给触点两粒低亮铜光，真正走动才留脚边短擦痕。</summary>
    /// <param name="ending">第一次接触的种类。</param>
    /// <param name="impact">第一次接触的位置。</param>
    /// <param name="stopAge">从接触开始经过的秒数。</param>
    /// <param name="pullFoot">开始拉动时的人物脚点。</param>
    /// <param name="pullEnd">拉动后的人物脚点，未拉动时为空。</param>
    /// <param name="pullAge">开始拉动后经过的秒数。</param>
    /// <param name="pullTime">贴地拉动的时长。</param>
    private void DrawContact(Ending ending, Vector3 impact, float stopAge, Vector2 pullFoot, Vector2? pullEnd,
        float pullAge, float pullTime)
    {
        if (ending is Ending.Caught or Ending.Wall)
        {
            float flash = 1f - Mathf.InverseLerp(.034f, .095f, stopAge);
            if (flash > 0f)
            {
                Vector2 point = Canvas((Vector2)impact + Vector2.up * impact.z);
                metal.Box(point.x - 1f, point.y - 1f, 2f, 2f, "#f0bc81", .90f * flash);
                metal.Box(point.x + 2f, point.y - 3f, 1f, 1f, "#d79359", .75f * flash);
            }
        }
        if (!pullEnd.HasValue) return;

        Vector2 position = pullEnd.Value;
        float moved = Vector2.Dot(pullFoot - position, forward);
        float opacity = .62f * (1f - Mathf.InverseLerp(pullTime, pullTime + .09f, pullAge));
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

    /// <summary>一起释放铜钩使用的三张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        cord.Dispose();
        metal.Dispose();
    }
}
