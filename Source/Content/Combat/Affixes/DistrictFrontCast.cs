using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>沿词条指定的地形走法推进，基础术决定画面和接触效果。</summary>
internal sealed partial class DistrictFrontCast(SpellPatternPlan plan, SpellPatternSlot slot, Vector2 origin,
    float opening, HashSet<long> shared = null) : PixelWorldCast
{
    private const int Density = 6;
    private static readonly Vector2Int[] Neighbours = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];
    private static readonly Rgba32[] Fire =
    [
        new(84, 33, 35), new(157, 43, 27), new(224, 71, 27), new(251, 132, 36), new(255, 220, 111)
    ];

    private readonly List<Cell> ordered = new();
    private readonly HashSet<long> touched = shared ?? new();
    private readonly bool fire = plan.Recipe.Spell == FlameRingCast.AbilityId;
    private readonly bool radial = plan.Recipe.Front == SpellPatternFront.Radial;
    private readonly SpellAppearance appearance = new(plan.Recipe.Appearance(slot), plan.Recipe.VisualGrowth);
    private float VisualScale => appearance.Target;
    private readonly bool carriesHeat = plan.Remote && !plan.Recipe.Prelude &&
        plan.Recipe.Spell == FlameRingCast.AbilityId && plan.Recipe.Front == SpellPatternFront.Radial;
    private readonly bool kicksSand = plan.Remote && !plan.Recipe.Prelude &&
        plan.Recipe.Spell == DuneFanCast.AbilityId && plan.Recipe.Front == SpellPatternFront.Sector;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private PixelWorldCanvas art, crestArt;
    private Cell[] cells;
    private Vector2Int minimum;
    private float reach, front, lastResolved, reportAt, lastFrame = -1f;
    private int width, next, pending;
    private bool released;

    protected override bool SurvivesSource => released;

    /// <summary>固定起点和可达地面，匹配实际墙影与空隙。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        reach = plan.Carrier.Radius * slot.Scale;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source,
            (fire ? 38f : 26f) * plan.Target.RuntimeData.ResolveEffectScale() * slot.Power,
            fire ? ElementComposition.Static.Fire : ElementComposition.Static.Earth,
            damageOrigin: plan.Target.RuntimeData.DamageOrigin);

        Vector2Int start = Vector2Int.FloorToInt(origin);
        int radius = Mathf.CeilToInt(reach) + (VisualScale > 1f && !appearance.NeedsScaleDrawing ? 8 : 5);
        minimum = start - Vector2Int.one * radius;
        width = radius * 2 + 1;
        cells = new Cell[width * width];
        if (radial) ArrangeRadial();
        else ArrangeSector(start);
        ordered.Sort((first, second) => first.Arrival.CompareTo(second.Arrival));
        art = Own(new PixelWorldCanvas(Root, fire ? "焰环 · 城区火唇" : "砂展 · 贴地砂浪",
            RenderSortingLayerNames.Objects_4, -59, width * Density, width * Density, Density));
        Vector2 centre = (Vector2)minimum + Vector2.one * (width * .5f);
        art.Place(centre, false);
        if (appearance.NeedsScaleDrawing || fire && VisualScale > 1f)
            growthCrest = Own(new PixelWorldSections(Root, fire ? "焰环 · 火冠" : "砂展 · 连续巨相",
                RenderSortingLayerNames.EffectsTop_5, 1));
        else
        {
            crestArt = Own(new PixelWorldCanvas(Root, fire ? "焰环 · 外翻火舌" : "砂展 · 砂脊",
                RenderSortingLayerNames.EffectsTop_5, 1, width * Density, width * Density, Density));
            crestArt.Place(centre, false);
        }
        Report(fire ? "焰环压红" : "砂展收身", origin, 0f, plan.Forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>为直向外推的每个方向保留最先碰到的墙影。</summary>
    private void ArrangeRadial()
    {
        for (int row = 0; row < width; row++)
        for (int column = 0; column < width; column++)
        {
            Vector2Int tile = minimum + new Vector2Int(column, row);
            Vector2 point = Centre(tile);
            float distance = (point - origin).magnitude;
            if (distance < FlameRingCast.InnerRadius || distance > reach || !RayOpen(point)) continue;
            Add(tile, distance, null);
        }
    }

    /// <summary>只从已相连的实地向相邻地块展开，穿过城门后各支可重新合拢。</summary>
    private void ArrangeSector(Vector2Int start)
    {
        Add(start, 0f, null);
        for (int index = 0; index < ordered.Count; index++)
        {
            Cell parent = ordered[index];
            foreach (Vector2Int direction in Neighbours)
            {
                Vector2Int nextCell = parent.Tile + direction;
                Vector2 delta = Centre(nextCell) - origin;
                float distance = delta.magnitude;
                if (distance > reach || Vector2.Dot(delta, plan.Forward) < distance * .71f ||
                    At(nextCell) != null || !Open(nextCell)) continue;

                int steps = parent.Steps + 1;
                Vector2Int offset = nextCell - start;
                float detour = Mathf.Max(0f, steps - Mathf.Abs(offset.x) - Mathf.Abs(offset.y));
                float arrival = Mathf.Max(parent.Arrival + .16f, distance + detour * .43f);
                if (arrival <= reach) Add(nextCell, arrival, parent);
            }
        }
    }

    private void Add(Vector2Int tile, float arrival, Cell parent)
    {
        var cell = new Cell(tile, arrival, parent);
        cells[Index(tile)] = cell;
        ordered.Add(cell);
    }

    private bool RayOpen(Vector2 point)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt((point - origin).magnitude * 3f));
        for (int step = 1; step <= steps; step++)
            if (!Open(Vector2Int.FloorToInt(Vector2.Lerp(origin, point, (float)step / steps)))) return false;
        return true;
    }

    private bool Open(Vector2Int key)
    {
        var tile = Map.GetTile(key.x, key.y);
        return DistrictSpellCast.OpenGround(tile) && plan.Target.WorldScope?.Allows(plan.Recipe.Spell, tile) != false;
    }

    private static Vector2 Centre(Vector2Int tile) => (Vector2)tile + Vector2.one * .5f;

    private int Index(Vector2Int tile) => (tile.y - minimum.y) * width + tile.x - minimum.x;

    private Cell At(Vector2Int tile) => tile.x >= minimum.x && tile.x < minimum.x + width &&
        tile.y >= minimum.y && tile.y < minimum.y + width ? cells[Index(tile)] : null;

    private SpellFrontContact ContactAt(Vector2 point)
    {
        var key = Vector2Int.FloorToInt(point);
        Cell cell = At(key);
        if (cell == null || !Open(key)) return SpellFrontContact.Blocked;
        if (cell.Reached) return SpellFrontContact.Reached;
        return Ended || cell.Arrival <= front ? SpellFrontContact.Blocked : SpellFrontContact.Waiting;
    }

    /// <summary>当推进到地块时复查通路，再用同一个当前前沿结算实际敌人。</summary>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= lastFrame) return;
        lastFrame = elapsed;
        if (plan.Target.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (elapsed < opening)
        {
            Draw(elapsed);
            return;
        }

        if (!released)
        {
            released = true;
            Report(fire ? "焰环上折" : "砂展推开", origin, elapsed, plan.Forward, kind: EffectEventKind.Released);
        }
        front = (radial ? FlameRingCast.InnerRadius : 0f) + (elapsed - opening) * (fire ? 8.7f : 10.4f);
        while (next < ordered.Count && ordered[next].Arrival <= front)
        {
            Cell cell = ordered[next++];
            cell.Reached = radial ? RayOpen(Centre(cell.Tile)) : Open(cell.Tile) && (cell.Parent?.Reached ?? true);
            if (!cell.Reached) continue;
            if (cell.Arrival >= reportAt)
            {
                reportAt = cell.Arrival + 3f;
                Report(fire ? "焰环前沿推进" : "砂展前沿推进", Centre(cell.Tile), elapsed, plan.Forward,
                    kind: EffectEventKind.Active, strength: cell.Arrival);
            }
            if (fire && (cell.Tile.x * 13 + cell.Tile.y * 7) % 13 == 0 &&
                Map.GetTileSimple(cell.Tile.x, cell.Tile.y) is { Type: { burnable: true } } tile)
                CombatScorches.Mark(tile, 1);
        }

        if (elapsed - lastResolved >= .045f && front <= reach + 3.1f)
        {
            lastResolved = elapsed;
            Strike(elapsed);
        }
        Draw(elapsed);
        float recovery = fire ? Mathf.Max(8.5f, FireTailDepth(VisualScale) + .5f) : 8.5f;
        if (front <= reach + recovery || pending != 0) return;
        Report(fire ? "焰环收尽" : "砂展散尽", origin, elapsed, plan.Forward, kind: EffectEventKind.Completed);
        Complete();
    }

    /// <summary>波沿经过脚下时只结算一次，已扫过的内侧可以重新站人。</summary>
    private void Strike(float elapsed)
    {
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, reach + 1f, enemies))
        {
            Vector2 position = actor.current_position;
            Vector2Int key = Vector2Int.FloorToInt(position);
            var cell = At(key);
            if (cell?.Reached != true || front - cell.Arrival > 2.9f || actor.isInAir() || actor.position_height > .04f ||
                actor.isAffectedByLiquid() || actor.asset.is_boat || !Open(key) || touched.Contains(actor.id)) continue;

            long target = actor.id;
            Vector2 direction = (position - origin).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, position, 1f, result =>
            {
                pending--;
                if (Ended || result.SettledCount == 0) return;
                if (result.HealthLost > 0 || result.ShieldAbsorbed > 0f)
                    Report(fire ? "焰环受伤" : "砂展结算", position, elapsed, direction, target,
                        result.HealthLost, result.ShieldAbsorbed, result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.Clash);
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, position, direction, target, result.HealthLost,
                        null, ContactAt);
            })) continue;
            touched.Add(target);
            pending++;
            Report(fire ? "焰环触敌" : "砂展触敌", position, elapsed, direction, target, kind: EffectEventKind.Contact);
        }
    }

    /// <summary>以实地的前沿距离给出亮脊、背面与余尾，墙和水保持可辨。</summary>
    private void Draw(float elapsed)
    {
        art.Clear();
        if (carriesHeat && elapsed < opening + .18f)
            DrawIgnition(elapsed);
        if (kicksSand && elapsed < opening + .24f)
            DrawSandKick(elapsed);
        if (!released)
        {
            if (carriesHeat || kicksSand)
            {
                art.Publish();
                return;
            }
            float grow = Mathf.SmoothStep(0f, 1f, elapsed / opening);
            Vector2 at = Screen(origin);
            string bright = fire ? "#f8a956" : "#c89755";
            string dark = fire ? "#9d3b2d" : "#7c5042";
            if (radial)
            {
                for (int step = 0; step < 44; step++)
                {
                    float angle = step * Mathf.PI * 2f / 44f;
                    Vector2 point = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (16f + grow * 3f);
                    art.Disc(point, 2.7f, 2f, step % 5 == 0 ? bright : dark, grow * .85f);
                }
            }
            else
            {
                Vector2 side = new(-plan.Forward.y, plan.Forward.x);
                for (int step = -8; step <= 8; step++)
                {
                    float spread = step / 8f;
                    Vector2 point = Screen(origin + plan.Forward * (2.8f - Mathf.Abs(spread)) * grow + side * (spread * 4f));
                    art.Disc(point, 4.8f, 2.4f, step % 3 == 0 ? bright : dark, grow * .73f);
                }
            }
            art.Publish();
            return;
        }

        crestArt?.Clear();
        float size = growthCrest == null ? VisualScale : fire ? BeginGrowingFire(elapsed) : BeginGrowingSand(elapsed);
        float tailDepth = fire ? FireTailDepth(size) : growthCrest == null ? 9f : GrowingSandDepth(size);
        float edgeLimit = fire ? tailDepth + .1f : growthCrest == null ? 8.9f : tailDepth;
        float dustFade = growthCrest == null ? 1f : 1f - Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(reach, reach + 8.5f, front));
        int stride = width * Density;
        for (int index = 0; index < next; index++)
        {
            Cell cell = ordered[index];
            float passed = front - cell.Arrival;
            if (!cell.Reached || passed > edgeLimit + .4f) continue;
            if (passed < 2.8f)
            {
                if (growthCrest != null && fire) DrawGrowingFire(cell, passed, elapsed, size);
                else if (growthCrest != null) DrawGrowingSand(cell, passed, elapsed, size);
                else if (VisualScale > 1f) DrawSandWall(cell, passed, elapsed);
                else DrawCrest(cell, passed, elapsed);
            }
            Vector2 delta = Centre(cell.Tile) - origin;
            int startX = (cell.Tile.x - minimum.x) * Density;
            int startY = (cell.Tile.y - minimum.y) * Density;
            art.DistrictFront(new Vector4(startX, stride - startY - Density, delta.x, delta.y),
                    new Vector4(passed, elapsed, edgeLimit, tailDepth),
                    new Vector4(dustFade, fire ? 1f : 0f, Density));
        }
        art.Publish();
        crestArt?.Publish();
        if (!fire) growthCrest?.Shade(section => ShadeGrowingSand(section, elapsed));
        growthCrest?.Publish();
    }

    private float BeginGrowingFire(float elapsed)
    {
        growthCrest.Begin(Map.camera);
        return appearance.At(elapsed - opening, Mathf.Min(appearance.Seconds, reach / 8.7f));
    }

    private float FireTailDepth(float size) => Mathf.Min(reach, 4.5f + (size - 1f) * 1.25f);

    private void DrawGrowingFire(Cell cell, float passed, float elapsed, float size)
    {
        Vector2 foot = Centre(cell.Tile);
        Vector2 outward = (foot - origin).normalized;
        var bounds = new Rect(foot - new Vector2(1.5f, 1.2f), new Vector2(3f, 2.2f + 1.56f * size));
        int seed = (cell.Tile.x * 73) ^ (cell.Tile.y * 37);
        growthCrest.Paint(bounds, section => FlameRingCast.DrawDistrictGrandCrest(section.Canvas,
            section.Pixel(foot), outward, passed, elapsed, size, section.Density, seed));
    }

    /// <summary>爆点的火舌贴地翻开，外缘抵达实际火沿起始处，内侧同步散开。</summary>
    private void DrawIgnition(float elapsed)
    {
        float spread = Mathf.Clamp01(elapsed / opening);
        float fade = 1f - Mathf.InverseLerp(opening * .72f, opening + .18f, elapsed);
        float reachNow = Mathf.Lerp(.72f, FlameRingCast.InnerRadius + .08f, spread * (2f - spread));
        for (int step = 0; step < 28; step++)
        {
            float angle = step * (Mathf.PI * 2f / 28f);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float fold = .64f + .36f * Mathf.Sin(angle * 7f + elapsed * 19f);
            Vector2 edge = origin + direction * (reachNow + fold * .22f);
            if (!RayOpen(edge)) continue;

            Vector2 tangent = new(-direction.y, -direction.x);
            float widthAtEdge = Mathf.Lerp(1.7f, 3.5f, spread);
            Vector2 frontAt = Screen(edge);
            Vector2 rootAt = Screen(origin + direction * reachNow * Mathf.Lerp(.16f, .74f, spread));
            art.Poly("#722821", fade * .92f, rootAt, frontAt - tangent * widthAtEdge,
                frontAt + tangent * widthAtEdge);
            art.Poly("#e65c25", fade * (.62f + fold * .28f), rootAt,
                frontAt - tangent * (widthAtEdge * .64f), frontAt + tangent * (widthAtEdge * .44f));
            if (fold > .65f)
                art.Bar(frontAt - tangent * 1.5f, frontAt + tangent * 1.2f, 1.5f, "#ffcf73", fade * fold);
        }
    }

    private void DrawSandKick(float elapsed)
    {
        float spread = Mathf.Clamp01(elapsed / opening);
        float fade = 1f - Mathf.InverseLerp(opening * .7f, opening + .24f, elapsed);
        Vector2 side = new(-plan.Forward.y, plan.Forward.x);
        Vector2 foot = Screen(origin);
        art.Disc(foot, 4.5f, 3f, "#765640", fade);
        for (int strand = -4; strand <= 4; strand++)
        {
            float wing = strand / 4f;
            Vector2 tip = origin + plan.Forward * Mathf.Lerp(.55f, 2.25f - .38f * Mathf.Abs(wing), spread) +
                side * (wing * Mathf.Lerp(.20f, 1.35f, spread));
            if (!RayOpen(tip)) continue;
            Vector2 edge = Screen(tip);
            art.Bar(foot, edge, 2.2f, "#a27a53", fade * .9f);
            art.Disc(edge, 2.1f, 1.5f, strand % 2 == 0 ? "#f4d097" : "#c69c66", fade);
        }
    }

    /// <summary>把已抵达的相邻浪头连成一面砂墙，门洞或断开的地面会切开浪身。</summary>
    private void DrawSandWall(Cell cell, float passed, float elapsed)
    {
        float lift = SandLift(cell, passed, elapsed);
        if (lift < 1.5f) return;
        Vector2 foot = Screen(Centre(cell.Tile));
        Vector2 lean = new(-plan.Forward.x * .42f, -1f + plan.Forward.y * .20f);
        Vector2 rim = foot + lean * lift;
        float opacity = Mathf.Clamp01(lift / 9f);
        for (int index = 0; index < 2; index++)
        {
            Cell adjacent = At(cell.Tile + Neighbours[index]);
            if (adjacent?.Reached != true || Mathf.Abs(adjacent.Arrival - cell.Arrival) > 1.40f) continue;
            float otherLift = SandLift(adjacent, front - adjacent.Arrival, elapsed);
            if (otherLift < 1.5f) continue;
            Vector2 otherFoot = Screen(Centre(adjacent.Tile));
            Vector2 otherRim = otherFoot + lean * otherLift;
            float cover = Mathf.Min(opacity, otherLift / 9f);
            Vector2 fold = Vector2.Lerp(foot, rim, .62f);
            Vector2 otherFold = Vector2.Lerp(otherFoot, otherRim, .62f);
            crestArt.Poly("#806048", cover * .82f, foot, foot + lean * 3f, rim, otherRim,
                otherFoot + lean * 3f, otherFoot);
            crestArt.Poly("#bd9665", cover * .91f, fold, rim, otherRim, otherFold);
            crestArt.Bar(rim, otherRim, 1.46f, "#e6be83", cover * .93f);
            crestArt.Bar(Vector2.Lerp(rim, otherRim, .18f), Vector2.Lerp(rim, otherRim, .76f),
                .66f, "#f6d99b", cover);
        }
        crestArt.Poly("#ba8c61", opacity * .73f,
            Vector2.Lerp(foot, rim, .61f) + Vector2.left * 1.1f, rim + Vector2.left * 2.1f,
            rim + Vector2.right * 2.5f, Vector2.Lerp(foot, rim, .71f) + Vector2.right * 1.4f);
        crestArt.Disc(rim, 2.2f, 1.22f, "#ecc387", opacity * .9f);
        float drift = Mathf.Repeat(elapsed * 2.9f + cell.Tile.x * .61f + cell.Tile.y * .37f, 1f);
        float dust = opacity * Mathf.Sin(drift * Mathf.PI);
        Vector2 spray = rim + lean * (drift * 12f) + Vector2.right * Mathf.Sin(cell.Tile.y + elapsed * 10f) * drift * 4f;
        crestArt.Disc(spray, 2.7f - 1.3f * drift, 1.25f, "#dcb780", dust * .66f);
        crestArt.Disc(Vector2.Lerp(rim, spray, .57f) + Vector2.right * 2.5f, 1.4f, .85f, "#f1d297", dust * .76f);
    }

    /// <summary>波头抬起后回落，撞墙时更陡，起伏随实际前沿前进。</summary>
    private float SandLift(Cell cell, float passed, float elapsed)
    {
        float swell = Mathf.Clamp01(1f - Mathf.Abs(passed - .77f) / 1.92f);
        float fold = .83f + .17f * Mathf.Sin(cell.Tile.x * 1.7f + cell.Tile.y * 1.13f - elapsed * 14f);
        return (10f + (VisualScale - 1f) * 9.3f) * swell * fold * (ByWall(cell) ? 1.22f : 1f);
    }

    private bool ByWall(Cell cell)
    {
        foreach (Vector2Int offset in Neighbours)
        {
            var at = cell.Tile + offset;
            var tile = Map.GetTile(at.x, at.y);
            if (tile?.Type.block == true || tile?.top_type?.wall == true) return true;
        }
        return false;
    }

    /// <summary>只在已抵达的前沿抬出砂脊或火舌，墙前的浪头沿墙面翻高。</summary>
    private void DrawCrest(Cell cell, float passed, float elapsed)
    {
        int seed = cell.Tile.x * 131 + cell.Tile.y * 59;
        bool wall = ByWall(cell);
        if (!wall && seed % (fire ? 3 : 4) != 0) return;

        float swell = Mathf.Clamp01(1f - Mathf.Abs(passed - .66f) / 1.96f);
        float local = .76f + .24f * Mathf.Sin(seed + elapsed * 12f);
        float lift = (wall ? 16f : fire ? 10.8f : 8.8f) * swell * local;
        if (lift < 1.5f) return;
        Vector2 foot = Screen(Centre(cell.Tile));
        Vector2 tip = foot - new Vector2(fire ? -2f + local : -4.2f, lift);
        float span = (fire ? 3.6f : 4.9f) * local;
        crestArt.Poly(fire ? "#a63b25" : "#7a6350", swell * (fire ? .90f : .72f),
            foot + new Vector2(-span, 1f), foot + new Vector2(span, 2f), tip + Vector2.right * span * .35f, tip);
        crestArt.Poly(fire ? "#ffe080" : "#eacb93", swell * (fire ? .94f : .72f),
            foot + Vector2.right * span * .48f, tip - Vector2.up * 1.1f, tip + Vector2.left * span * .52f,
            foot - Vector2.right * span * .35f);
    }

    private Vector2 Screen(Vector2 world) =>
        new((world.x - minimum.x) * Density, (minimum.y + width - world.y) * Density);

    /// <summary>一次施放中，同一块地的到达时点和实际通路。</summary>
    private sealed class Cell(Vector2Int tile, float arrival, Cell parent)
    {
        internal readonly Vector2Int Tile = tile;
        internal readonly float Arrival = arrival;
        internal readonly Cell Parent = parent;
        internal readonly int Steps = parent == null ? 0 : parent.Steps + 1;
        internal bool Reached;
    }
}
