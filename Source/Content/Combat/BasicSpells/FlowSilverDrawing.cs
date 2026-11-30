using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlowSilverCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class FlowSilverDrawing : IDisposable
{
    /// <summary>小画布随带头移动。每格的像素数与相邻基础法术一致。</summary>
    private const int CanvasSize = 56, Density = 12;

    /// <summary>冷银的暗底、厚侧、折面和前沿的浅白反光。</summary>
    private const string Shadow = "#212434", Edge = "#2A3243", Heel = "#414D63", Valley = "#536179",
        Dull = "#738399", Fold = "#8F9DAF", Silver = "#B1BDC7", Rim = "#EDF1ED";

    /// <summary>原版人物下的短影和上方少量高度的实色银带。</summary>
    private PixelWorldCanvas shadowLayer, metalLayer;
    private Vector2 canvasCentre;
    private Vector2 origin, forward, side, rebound;
    private Vector3 contact;
    private float stoppedAt;
    private bool confirmedHit;
    private readonly int seed;
    private readonly SpellAppearance ribbonAppearance;
    private bool IsGrand => ribbonAppearance.Target > 1f;

    /// <summary>创建两个常规实色画层，由施放统一回收。</summary>
    internal FlowSilverDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        ribbonAppearance = appearance;
        if (IsGrand) CreateGrandDrawing(root);
        shadowLayer = new PixelWorldCanvas(root, "流银 · 脚下", RenderSortingLayerNames.Objects_4, -108,
            CanvasSize, CanvasSize, Density);
        metalLayer = new PixelWorldCanvas(root, "流银 · 折带", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
    }

    internal void Place(Vector2 origin, Vector2 axis)
    {
        this.origin = origin;
        forward = axis;
        side = new Vector2(-axis.y, axis.x);
    }

    /// <summary>先放脚下短影和实体，再从实际地块触点画出少量脱落的银片。</summary>
    /// <param name="at">施放已过去的世界秒数。</param>
    internal void Draw(in RibbonPose pose, float at, float stoppedAt, Vector3 contact, Vector2 rebound, bool confirmedHit)
    {
        this.stoppedAt = stoppedAt;
        this.contact = contact;
        this.rebound = rebound;
        this.confirmedHit = confirmedHit;
        bool stopped = stoppedAt >= 0f;
        float poseTime = stopped ? stoppedAt : at;
        canvasCentre = new Vector2(Mathf.Round(pose.Tip.x * Density),
            Mathf.Round((pose.Tip.y + pose.Lift * .64f) * Density)) / Density;
        shadowLayer.Place(canvasCentre, false);
        metalLayer.Place(canvasCentre, false);
        shadowLayer.Clear();
        metalLayer.Clear();

        if (!stopped) DrawRibbon(pose, poseTime, 0f, 1f, 1f);
        else
        {
            float age = at - stoppedAt;
            bool blocked = rebound != Vector2.zero;
            float hold = blocked ? .057f : .012f;
            float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hold, blocked ? .25f : FoldFade, age));
            float press = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, hold + .028f, age));
            float alpha = 1f - Mathf.InverseLerp(.68f, 1f, fold);
            if (alpha > 0f) DrawRibbon(pose, at, press, 1f - fold, alpha);
            if (blocked) DrawChips(age);
        }

        shadowLayer.Publish();
        metalLayer.Publish();
        if (IsGrand) DrawGrand(pose, at);
    }

    public void Dispose()
    {
        shadowLayer.Dispose();
        metalLayer.Dispose();
        grandBed?.Dispose();
        grandSheet?.Dispose();
    }

    /// <summary>先逐段收放银带的边，再画暗侧、向前翻转的反光和压低后的薄面。</summary>
    /// <param name="pose">停下前最后确认的摆放。</param>
    /// <param name="at">用来推进银面流动的世界秒数。</param>
    /// <param name="press">银面在已确认触点压低的程度。</param>
    /// <param name="size">收势时剩下的实体大小。</param>
    /// <param name="alpha">最后少量像素退场的可见程度。</param>
    private void DrawRibbon(in RibbonPose pose, float at, float press, float size, float alpha)
    {
        float phase = at * 21f + .4f;
        float flow = 1f - .78f * press;
        float frontTurn = Mathf.Sin(phase) * flow;
        float middleTurn = Mathf.Sin(phase + 1.55f) * flow;
        float rearTurn = Mathf.Sin(phase + 3.15f) * flow;
        Vector2 retreat = new(size, size * (1f + .48f * (1f - size)));
        Vector2 pivot = new(-.64f, -.01f);
        Vector2 shadowCentre = GroundPoint(pose, pivot);
        float height = pose.Height * size * (1f - .67f * press);
        var shadow = new Vector2[Outline.Length];
        var lower = new Vector2[Outline.Length];
        var upper = new Vector2[Outline.Length];
        for (int index = 0; index < Outline.Length; index++)
        {
            Vector2 local = Outline[index];
            float tuck = index switch
            {
                1 => .25f + .21f * rearTurn,
                7 => .32f - .24f * rearTurn,
                2 => .17f + .16f * middleTurn,
                6 => .22f - .20f * Mathf.Sin(phase + .68f) * flow,
                3 => .16f + .15f * frontTurn,
                5 => .19f - .17f * Mathf.Sin(phase - .82f) * flow,
                _ => 0f
            };
            local.y = Mathf.Lerp(local.y, -.08f, tuck * (1f - .75f * press));
            if (index == 0)
                local = Vector2.Lerp(local, new Vector2(-.97f, -.08f + .23f * rearTurn),
                    .21f + .17f * rearTurn + .24f * press);

            local = Vector2.Lerp(local, new Vector2(-.15f, -.08f), .16f * press);
            local = pivot + Vector2.Scale(local - pivot, retreat);
            Vector2 ground = GroundPoint(pose, local);
            float lip = index switch
            {
                3 => .16f - .065f * frontTurn,
                4 => .17f,
                5 => .16f + .065f * frontTurn,
                2 or 6 => .115f + .045f * middleTurn,
                0 => .048f,
                _ => .082f + .035f * rearTurn
            };
            shadow[index] = Pixel(Vector2.Lerp(shadowCentre, ground, .86f) + Vector2.down * .035f);
            lower[index] = Pixel(ground, pose.Lift);
            upper[index] = Pixel(ground, pose.Lift + lip * height);
        }
        shadowLayer.Poly(Shadow, .45f * alpha, shadow);
        metalLayer.Poly(Edge, alpha, lower);
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            bool facesCamera = lower[next].x < lower[index].x;
            metalLayer.Poly(facesCamera ? Heel : Edge, alpha, lower[index], lower[next], upper[next], upper[index]);
        }

        Vector2 tail = Vector2.Lerp(upper[1], upper[7], .49f + .24f * rearTurn);
        Vector2 middle = Vector2.Lerp(upper[2], upper[6], .53f + .25f * middleTurn);
        Vector2 front = Vector2.Lerp(upper[3], upper[5], .49f + .29f * frontTurn);
        metalLayer.Poly(Valley, alpha, upper[0], upper[1], upper[2], middle, tail);
        metalLayer.Poly(Dull, alpha, upper[0], tail, middle, upper[6], upper[7]);
        metalLayer.Poly(Fold, alpha, upper[2], upper[3], front, middle);
        metalLayer.Poly(Valley, alpha, middle, front, upper[5], upper[6]);
        metalLayer.Poly(Silver, alpha, upper[3], upper[4], upper[5], front);

        float foldTravel = .58f + .19f * middleTurn;
        Vector2 movingFold = Vector2.Lerp(Vector2.Lerp(middle, front, foldTravel),
            Vector2.Lerp(upper[6], upper[5], foldTravel), .18f);
        metalLayer.Poly(Fold, alpha, Vector2.Lerp(tail, middle, .36f), middle, movingFold,
            Vector2.Lerp(middle, upper[6], .32f));
        metalLayer.Poly(Silver, alpha, middle, movingFold, front, Vector2.Lerp(front, upper[5], .44f));

        if (size < .29f) return;
        float reflection = .5f + .5f * frontTurn;
        Vector2 farRim = Vector2.Lerp(upper[4], upper[3], Mathf.Lerp(.94f, .20f, reflection));
        Vector2 nearRim = Vector2.Lerp(upper[4], upper[5], Mathf.Lerp(.19f, .94f, reflection));
        metalLayer.Poly(Rim, alpha, farRim, upper[4], nearRim, Vector2.Lerp(front, upper[4], .37f));
    }

    /// <summary>四片小银屑从真正的挡面反弹，飞回原来的干地一侧。</summary>
    /// <param name="age">自地块接触以来的世界秒数。</param>
    private void DrawChips(float age)
    {
        Vector2 tangent = new(-rebound.y, rebound.x);
        for (int index = 0; index < 4; index++)
        {
            float stagger = age - .013f * index;
            float life = .20f + .11f * PixelMotion.Noise(seed, index + 9);
            if (stagger < 0f || stagger >= life) continue;

            float fan = (index - 1.5f) * .78f + .25f * PixelMotion.Noise(seed, index + 19);
            Vector2 drift = rebound * (1.45f + 1.05f * PixelMotion.Noise(seed, index)) + tangent * fan;
            Vector2 ground = (Vector2)contact + drift * stagger;
            float height = .04f + Mathf.Max(0f, stagger * (2.8f - .26f * index - 8.5f * stagger));
            Vector2 pixel = Pixel(ground, height);
            Vector2 tilt = (new Vector2(drift.x, -drift.y) +
                Vector2.up * Mathf.Sin(14f * stagger + index)).normalized;
            float size = index < 2 ? 1.6f : 1.05f;
            float alpha = 1f - Mathf.InverseLerp(.55f, 1f, stagger / life);
            metalLayer.Bar(pixel - tilt * size, pixel + tilt * size, .72f, Heel, alpha);
            metalLayer.Bar(pixel, pixel + tilt * size, .44f, index == 0 ? Rim : Silver, alpha);
        }
    }

    /// <summary>将银带的平面轮廓放到真实地图上。</summary>
    /// <param name="pose">此刻的世界位置和大小。</param>
    /// <param name="local">带身上的平面坐标。</param>
    private Vector2 GroundPoint(in RibbonPose pose, Vector2 local) =>
        pose.Tip + forward * (pose.Length * local.x) + side * (pose.Width * local.y);

    /// <summary>把地图平面和相对高度换成原版俯视画布的像素。</summary>
    /// <param name="ground">地图上的实际位置。</param>
    /// <param name="height">其上可见的一点厚度。</param>
    private Vector2 Pixel(Vector2 ground, float height = 0f) =>
        new(CanvasSize * .5f + (ground.x - canvasCentre.x) * Density,
            CanvasSize * .5f - (ground.y + height - canvasCentre.y) * Density);
}
