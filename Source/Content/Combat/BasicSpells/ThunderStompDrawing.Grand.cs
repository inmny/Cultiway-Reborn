using PixelFx;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ThunderStompDrawing
{
    /// <summary>每道折浪下方留暗根，电光只沿折脊亮起。</summary>
    private const string RidgeShade = "#272346", RidgeFace = "#6356B3", RidgeTurn = "#9399E1";
    private const int Ridges = 7;

    /// <summary>在已核对的落点周围拉起分段预警，端点量取实际震区。</summary>
    /// <param name="load">收身比例。</param>
    /// <param name="flightAge">实际起跳后经过的时间。</param>
    private void WarnGrand(float load, float flightAge)
    {
        float open = flightAge < 0f ? .22f * load :
            Mathf.Lerp(.22f, 1f, PixelMotion.EaseOut(Mathf.Clamp01(flightAge / ThunderStompCast.FlightTime)));
        for (int index = 0; index < Ridges; index++)
        {
            Vector2 direction = RidgeDirection(index);
            Vector2 edge = destination + direction * (impactRadius * open);
            Vector2 side = new(-direction.y, direction.x);
            Vector2 lead = destination - direction * (.35f * open);
            ground.Bar(Pixel(lead), Pixel(edge), 2f, RidgeShade, .55f * open);
            ground.Bar(Pixel(edge - side * .34f), Pixel(edge + side * .34f), 4f, RidgeShade, .76f * open);
            ground.Bar(Pixel(edge - side * .21f), Pixel(edge + side * .21f), 1.35f, Blue, .86f * open);
        }
        ground.Disc(Pixel(destination), 4f, 2f, Blue, .59f * open);
    }

    /// <summary>从真实落脚处向外错拍掀起折浪，按先落下棱、再散掉尖端的顺序收回。</summary>
    /// <param name="foot">实际发生结算的脚点。</param>
    /// <param name="age">从落脚起算的世界时间。</param>
    private void DrawGrandImpact(Vector2 foot, float age)
    {
        float grown = Mathf.Min(7f, appearance.At(age + .05f, appearance.Seconds));
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, ThunderStompCast.GrandFade, age));
        ground.Disc(Pixel(foot), 6f + 3f * fade, 3f + 2f * fade, RidgeShade, .90f * fade);
        if (age < .08f)
            front.Disc(Pixel(foot), 4.6f, 2.3f, Core, 1f - age / .08f);

        for (int index = 0; index < Ridges; index++)
        {
            float phase = age - .017f * (index % 4);
            if (phase < 0f) continue;
            float branch = PixelMotion.EaseOut(Mathf.Clamp01(phase / .16f));
            float fold = Mathf.InverseLerp(.16f, .44f, phase);
            DrawRidge(foot, index, grown, branch, fold, fade);
            DrawGroundEcho(foot, index, phase, grown, fade);
        }
    }

    /// <summary>离地雷脊翻起后，贴地的残光沿来向与两翼裂成宽窄不等的分叉。</summary>
    /// <param name="foot">实际结算脚点。</param>
    /// <param name="index">支脉序号。</param>
    /// <param name="phase">这条支脉起亮后经过的时间。</param>
    /// <param name="grown">已增长到的外观倍率。</param>
    /// <param name="fade">临近散尽时的透明度。</param>
    private void DrawGroundEcho(Vector2 foot, int index, float phase, float grown, float fade)
    {
        float travel = Mathf.InverseLerp(.045f, .24f, phase);
        if (travel <= 0f) return;
        Vector2 outward = RidgeDirection(index);
        Vector2 side = new(-outward.y, outward.x);
        float jitter = PixelMotion.Noise(seed, index);
        float span = (impactRadius + (grown - 1f) * (1.04f + .47f * jitter)) * PixelMotion.EaseOut(travel);
        float thin = 1f - Mathf.InverseLerp(.24f, .47f, phase);
        Vector2 heel = Vector2.Lerp(foot, foot + outward * (.62f * span), 1f - thin);
        Vector2 bend = foot + outward * (.51f * span) + side * (.13f * span);
        Vector2 tip = foot + outward * span - side * (.09f * span);
        Vector2 fork = bend + outward * (.31f * span) + side * (.18f * span);
        Vector2 bank = side * (.11f * span * thin);
        ground.Poly(RidgeShade, .87f * fade, Pixel(heel), Pixel(bend + bank), Pixel(fork), Pixel(bend),
            Pixel(tip), Pixel(bend - bank));
        ground.Bar(Pixel(heel), Pixel(bend), 1.3f + 2.3f * thin, RidgeFace, .95f * fade);
        ground.Bar(Pixel(bend), Pixel(tip), 1.15f + 1.65f * thin, Blue, .90f * fade);
        ground.Bar(Pixel(bend), Pixel(fork), 1.05f + 1.2f * thin, Cyan, .84f * fade);
        Vector2 chip = Pixel(tip + side * (.13f + .2f * jitter));
        ground.Box(chip.x, chip.y, 2f, 1f, Cyan, fade * (1f - thin));
    }

    /// <summary>绘制一段朝外的有厚度电脊，地表纹路和离地的折角共用根点。</summary>
    /// <param name="foot">落脚原点。</param>
    /// <param name="index">枝脊在一圈中的序号。</param>
    /// <param name="grown">当前的外观增长量。</param>
    /// <param name="branch">铺向地面外沿的比例。</param>
    /// <param name="fold">从高处折回地面的比例。</param>
    /// <param name="fade">落脚余势的可见程度。</param>
    private void DrawRidge(Vector2 foot, int index, float grown, float branch, float fold, float fade)
    {
        Vector2 outward = RidgeDirection(index);
        Vector2 side = new(-outward.y, outward.x);
        float jitter = PixelMotion.Noise(seed, index);
        float reach = impactRadius * branch;
        Vector2 bank = foot + outward * (.56f * reach);
        Vector2 edge = foot + outward * reach;
        Vector2 width = side * ((.18f + .12f * jitter) * reach);
        Vector2 root = Vector2.Lerp(foot, bank, .76f * fold);
        ground.Poly(RidgeShade, .91f * fade, Pixel(root), Pixel(bank - width), Pixel(edge), Pixel(bank + width));
        ground.Bar(Pixel(root), Pixel(bank + width * .50f), 2.8f, RidgeFace, fade);
        ground.Bar(Pixel(bank + width * .50f), Pixel(edge), 1.5f, Cyan, fade);

        float rise = (grown - 1f) * (.65f + .42f * jitter) * branch * (1f - fold * fold);
        Vector2 knee = Vector2.Lerp(bank, edge, .18f + .42f * fold) + Vector2.up * (.54f * rise);
        Vector2 crown = Vector2.Lerp(bank, edge, .61f) + Vector2.up * rise + width * .36f;
        Vector2 lip = crown + width * 1.3f + Vector2.up * (.18f * rise);
        PixelWorldCanvas layer = outward.y > 0f ? ground : front;
        layer.Poly(RidgeShade, .90f * fade, Pixel(bank - width), Pixel(knee - width * .88f), Pixel(lip), Pixel(edge));
        layer.Poly(RidgeFace, .94f * fade, Pixel(bank - width * .57f), Pixel(knee), Pixel(lip), Pixel(crown), Pixel(edge));
        layer.Poly(RidgeTurn, .89f * fade, Pixel(knee), Pixel(lip), Pixel(crown), Pixel(edge - width * .30f));
        layer.Bar(Pixel(knee), Pixel(crown), 2f, fold < .34f ? Core : Cyan, fade);
        if (fold > .37f)
        {
            Vector2 chip = Pixel(crown + width * fold + Vector2.up * (.3f * (1f - fold)));
            layer.Box(chip.x, chip.y, 2f, 1f, Cyan, fade);
        }
    }

    /// <summary>让各脊围着来向展开，同一阵位的方向在预警和落地时一致。</summary>
    /// <param name="index">枝脊序号。</param>
    private Vector2 RidgeDirection(int index)
    {
        float angle = index * (2f * Mathf.PI / Ridges) + .14f;
        return forward * Mathf.Cos(angle) + across * Mathf.Sin(angle);
    }
}
