using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选位置降下一次水幕，只熄灭拍地当时获准作用的地块火。</summary>
/// <param name="order">正式施放入口提供的世界目标和任务边界。</param>
/// <param name="radiusScale">阵位真正覆盖的半径倍率。</param>
/// <param name="appearance">水幕体积和成形时间。</param>
/// <param name="nearestOnly">主阵位是否只扑灭距落点最近的一格火。</param>
internal sealed class DouseMistCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, bool nearestOnly = false) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.douse_mist", "Cultiway.BasicSpell.DouseMist", "element_root/water",
        4f, Range, Radius, target => new DouseMistCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#7ad5ee")
        {
            Effect = DropTime,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, look, _) => new DouseMistCast(aim, part.Slot.Scale, look, part.Slot.Primary),
        },
    };

    /// <summary>人物到点选位置的最远距离，单位为地块。</summary>
    internal const float Range = 8f;

    /// <summary>从点选位置量到地块中心的最大距离。</summary>
    internal const float Radius = 2f;

    /// <summary>预告、实际水面和熄火结算共用的半径。</summary>
    private float Reach => Radius * radiusScale;

    /// <summary>世界任务识别这次地块操作所用的正式能力编号。</summary>
    private const string Operation = "basic.douse_mist";

    /// <summary>从水幕成形到拍地的世界秒数。</summary>
    internal const float DropTime = .24f;

    /// <summary>普通水幕拍地后的水花和短汽时长。</summary>
    internal const float AfterTime = .68f;

    /// <summary>这一次确实从着火变为灭火的原版地块中心。</summary>
    private readonly List<Vector2> extinguished = new();

    /// <summary>固定的点选位置和本次绘制。</summary>
    private Vector2 centre;
    private DouseMistDrawing drawing;

    /// <summary>实际拍地时点。负值表示还在落水。</summary>
    private float impactAt = -1f;

    /// <summary>在正式受理的地图位置准备落水。</summary>
    /// <param name="input">共用施放入口确认的落点。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        drawing = Own(new DouseMistDrawing(Root, centre, unchecked((int)Id), Reach, appearance));
        drawing.Draw(0f, -1f, extinguished);
        Report("息火水幕成形", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: Reach);
        if (drawing.IsGrand)
            Report("息火高幕垂下", centre, 0f, Vector2.zero, kind: EffectEventKind.Active,
                strength: Reach, height: drawing.CrownHeight);
    }

    /// <summary>推进水幕，拍地时只结算一次，最后收走水花和蒸汽。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Report("息火中断", centre, elapsed, Vector2.zero, kind: EffectEventKind.Interrupted);
                Cancel();
                return;
            }
            if (elapsed >= DropTime)
            {
                impactAt = elapsed;
                Report("息火水幕拍地", centre, elapsed, Vector2.zero, kind: EffectEventKind.Contact, strength: Reach);
                ExtinguishAtImpact();
            }
        }

        float after = impactAt < 0f ? -1f : elapsed - impactAt;
        if (after >= (drawing.IsGrand ? 1.12f : AfterTime))
        {
            Report("息火结束", centre, elapsed, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(Mathf.Clamp01(elapsed / DropTime), after, extinguished);
    }

    /// <summary>普通水幕逐格灭火。主位在拍地时从获准且仍着火的地块里只取最近一格。</summary>
    private void ExtinguishAtImpact()
    {
        WorldTile nearest = null;
        Vector2 nearestPoint = default;
        float nearestDistance = float.PositiveInfinity;
        float reach = Reach;
        int left = Mathf.FloorToInt(centre.x - reach), right = Mathf.FloorToInt(centre.x + reach);
        int bottom = Mathf.FloorToInt(centre.y - reach), top = Mathf.FloorToInt(centre.y + reach);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            var point = new Vector2(column + .5f, row + .5f);
            float distance = (point - centre).sqrMagnitude;
            if (distance > reach * reach) continue;

            WorldTile tile = Map.GetTile(column, row);
            if (tile == null || !tile.isOnFire() || order.WorldScope?.Allows(Operation, tile) == false) continue;

            if (!nearestOnly && !Extinguish(tile, point)) continue;

            if (distance >= nearestDistance) continue;
            nearest = tile;
            nearestPoint = point;
            nearestDistance = distance;
        }

        if (nearestOnly)
        {
            if (nearest == null || !Extinguish(nearest, nearestPoint))
            {
                Report("息火无火可择", centre, impactAt, Vector2.zero, kind: EffectEventKind.WorldResult);
                return;
            }
            Report("息火择中火格", nearestPoint, impactAt, Vector2.zero, nearest.tile_id,
                kind: EffectEventKind.WorldResult, strength: 1f);
        }

        if (nearest != null)
        {
            Vector2 forward = (centre - (Vector2)Source.current_position).normalized;
            ReportResult(SpellResultKind.GroundContact, nearestPoint, forward, nearest.tile_id, extinguished.Count);
        }
    }

    /// <summary>用原版入口止火，只有确认熄灭后才留下事件和蒸汽落点。</summary>
    /// <param name="tile">当前仍着火且允许处理的地块。</param>
    /// <param name="point">这块地的中心坐标。</param>
    private bool Extinguish(WorldTile tile, Vector2 point)
    {
        tile.stopFire();
        if (tile.isOnFire()) return false;

        extinguished.Add(point);
        Report("息火地块熄灭", point, impactAt, Vector2.zero, kind: EffectEventKind.WorldResult, strength: 1f);
        return true;
    }
}
