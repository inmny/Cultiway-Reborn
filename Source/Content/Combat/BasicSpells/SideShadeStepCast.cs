using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>保留原来的正面，在点选的一侧贴地踏出一步。</summary>
internal sealed class SideShadeStepCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SideShadeStep", "element_root/neg",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new BasicSpellPattern("#b998cc")
        {
            MaxParts = 2,
            CanTraversePart = (caster, from, aim, _) => CanTraverse(caster, from, aim),
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = Windup,
            Results = [SpellResultKind.Arrived],
            Create = (input, aim, part, appearance, _) => Create(input, aim, part.Slot.Power, appearance),
        },
    };

    /// <summary>基础法术、地块许可和录制使用的编号。</summary>
    internal const string AbilityId = "basic.side_shade_step";

    /// <summary>建议的灵力消耗和最远点选距离。</summary>
    internal const float Cost = 4f, Range = WindStepCast.Range;

    /// <summary>干地上的完整侧移距离，单位为地格。</summary>
    internal const float StepDistance = 1f;

    /// <summary>整身收劲和踏步各自经过的世界秒数。</summary>
    internal const float Windup = .065f;
    internal const float Travel = .22f;

    /// <summary>本次侧移的行进时长，主位可改变步速。</summary>
    private readonly float travelTime;

    /// <summary>脚边暗影可展开为折幕。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>在引风步的检查之上继续排除干坑和山地。</summary>
    private static readonly ConstructionWorldScope dryGround = new(static () => true, AllowsDryGround);

    /// <summary>点选定下的侧向、起步朝向和本次地面许可。</summary>
    private readonly Vector2 side;
    private readonly bool faceRight;
    private readonly ConstructionWorldScope ground;

    /// <summary>真实起点和最后一次写回原版人物的脚点。</summary>
    private Vector2 origin, foot;

    /// <summary>短暂接管的站姿与贴地余形。</summary>
    private BodyControlLease stance;
    private SideShadeStepDrawing drawing;

    /// <summary>本次动作已推进的世界秒数。</summary>
    private float time;

    /// <summary>保存通过检查的侧向、原版朝向和地面许可。</summary>
    /// <param name="side">垂直于正面的实际步向。</param>
    /// <param name="faceRight">人物起步前的原版朝向。</param>
    /// <param name="ground">本次使用的干地许可。</param>
    /// <param name="speed">主位指定的行进速度倍率。</param>
    /// <param name="appearance">本次折影的外观大小与展开用时。</param>
    private SideShadeStepCast(Vector2 side, bool faceRight, ConstructionWorldScope ground, float speed,
        SpellAppearance appearance)
    {
        this.side = side;
        this.faceRight = faceRight;
        this.ground = ground;
        this.appearance = appearance;
        travelTime = Travel / speed;
    }

    /// <summary>支付前检查站姿、侧向点选和整步干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地面点选及可选的任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        TryAim(source, source.current_position, target, out _, out _);

    /// <summary>逐段预查指定脚点，路线每段只能沿地图纵轴走完整一格。</summary>
    /// <param name="source">沿整条路线连续侧移的人物。</param>
    /// <param name="from">该段预定起点，实际出手时使用人物脚点。</param>
    /// <param name="target">该段预定终点及原有的地面许可。</param>
    private static bool CanTraverse(Actor source, Vector2 from, in ActiveAbilityTarget target)
    {
        Vector2 offset = (Vector2)target.Position - from;
        return Mathf.Abs(offset.x) <= .001f && Mathf.Abs(Mathf.Abs(offset.y) - StepDistance) <= .001f &&
            TryAim(source, from, target, out _, out _);
    }

    /// <summary>正式入口重新核对点选和地面后创建施放。</summary>
    /// <param name="input">共用入口提供的施术者。</param>
    /// <param name="target">点选位置及可选的任务许可。</param>
    internal static SideShadeStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, new SpellAppearance(1f, 0f));

    /// <summary>沿用选侧和干地检查，以本次主位速度起手。</summary>
    /// <param name="input">共用入口提供的施术者。</param>
    /// <param name="target">点选位置及可选的任务许可。</param>
    /// <param name="speed">实际侧移的速度倍率。</param>
    /// <param name="appearance">本次折影的外观大小与展开用时。</param>
    private static SideShadeStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float speed,
        SpellAppearance appearance) =>
        TryAim(input.Source, input.Source.current_position, target, out Vector2 side, out ConstructionWorldScope ground)
            ? new SideShadeStepCast(side, input.Source.flip, ground, speed, appearance)
            : null;

    /// <summary>原版人物按左右朝向站立，取点选在地图纵轴的一侧作为步向。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="start">检查该步时使用的起点。</param>
    /// <param name="target">玩家选中的地面坐标。</param>
    /// <param name="side">通过检查的步向。</param>
    /// <param name="ground">包含干地限制和任务边界的地面许可。</param>
    internal static bool TryAim(Actor source, Vector2 start, in ActiveAbilityTarget target, out Vector2 side,
        out ConstructionWorldScope ground)
    {
        side = Vector2.zero;
        ground = dryGround;
        MapBox map = World.world;
        ConstructionWorldScope scope = target.WorldScope;
        if (map == null || target.Object != null || !CanStand(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || scope?.IsValid() == false)
            return false;

        Vector2 aim = target.Position;
        Vector2 offset = aim - start;
        if (!(Mathf.Abs(offset.y) > Mathf.Abs(offset.x) && offset.sqrMagnitude <= Range * Range) ||
            TileAt(map, aim) == null)
            return false;

        side = offset.y > 0f ? Vector2.up : Vector2.down;
        if (scope != null)
            ground = new ConstructionWorldScope(scope.IsValid,
                (id, tile) => AllowsDryGround(id, tile) && scope.Allows(id, tile));
        return WindStepCast.GroundStepPathIsOpen(source, map, start, start + side * StepDistance, ground, AbilityId);
    }

    /// <summary>共用步法的站稳要求，受外力接管时交还站姿。</summary>
    /// <param name="actor">需要核对的人物。</param>
    private static bool CanStand(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    /// <summary>逐格排除原版仍可能标为陆地的干坑和山地。</summary>
    /// <param name="abilityId">地块许可收到的法术编号。</param>
    /// <param name="tile">引风步检查到的地块。</param>
    private static bool AllowsDryGround(string abilityId, WorldTile tile) =>
        !tile.Type.mountains && tile.main_type != TileLibrary.pit_shallow_waters &&
        tile.main_type != TileLibrary.pit_close_ocean && tile.main_type != TileLibrary.pit_deep_ocean;

    /// <summary>取得站姿并停下旧寻路，从真实脚下开始收身。</summary>
    /// <param name="input">原版共用施放入口交付的资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = foot = Source.current_position;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, faceRight ? Vector3.right : Vector3.left);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source.setPossessedMovement(false);
        Source._jump_time = 0f;
        PlaceFoot(origin);
        drawing = new SideShadeStepDrawing(Root, origin, side, appearance);
        Report("斜影步收身", origin, 0f, side, kind: EffectEventKind.Preparing);
    }

    /// <summary>核对站姿，再逐段扫过干地。完成或遇挡时从实际脚点立刻收步。</summary>
    /// <param name="elapsed">从开始施放算起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!HoldsFoot || !ground.IsValid())
        {
            FinishStep("斜影步中断", EffectEventKind.Interrupted, Source.current_position, elapsed);
            return;
        }
        if (elapsed <= time) return;

        time = elapsed;
        ApplyFacing();
        float progress = Mathf.InverseLerp(Windup, Windup + travelTime, time);
        Vector2 next = origin + side * (StepDistance * Mathf.SmoothStep(0f, 1f, progress));
        bool open = RouteIsOpen(foot, next);
        Vector2 reached = open ? next : LastOpenFoot(next);
        if (!reached.Equals(foot))
        {
            bool leaving = foot.Equals(origin);
            PlaceFoot(reached);
            if (leaving) Report("斜影步蹬地", origin, time, side, kind: EffectEventKind.Released);
        }

        if (!open) FinishStep("斜影步受阻", EffectEventKind.Interrupted, foot, time);
        else if (progress >= 1f) FinishStep("斜影步落脚", EffectEventKind.Recovering, foot, time);
        else if (progress > 0f || appearance.Target > 1f) drawing.DrawTrail(foot, time - Windup);
    }

    /// <summary>动作仍由本次施放控制，且脚点未被外部位移改写。</summary>
    private bool HoldsFoot => stance?.IsHeld == true && CanStand(Source) && Source.current_position.Equals(foot);

    /// <summary>沿用引风步对实际经过地块、模型和屏障的共同检查。</summary>
    /// <param name="from">本段的起点。</param>
    /// <param name="to">本段想抵达的位置。</param>
    private bool RouteIsOpen(Vector2 from, Vector2 to) =>
        WindStepCast.GroundStepPathIsOpen(Source, Map, from, to, ground, AbilityId);

    /// <summary>把受挡小段折半，停在墙前最近的安全脚点。踩到的格子被改成墙时，沿已走过的路线找回安全脚点。</summary>
    /// <param name="blocked">本帧已经确认受挡的候选脚点。</param>
    private Vector2 LastOpenFoot(Vector2 blocked)
    {
        Vector2 safe = foot;
        if (!RouteIsOpen(foot, foot))
        {
            if (!RouteIsOpen(origin, origin)) return foot;
            safe = origin;
            blocked = foot;
        }

        Vector2 from = safe;
        for (int sample = 0; sample < 7; sample++)
        {
            Vector2 middle = (safe + blocked) * .5f;
            if (RouteIsOpen(from, middle)) safe = middle;
            else blocked = middle;
        }
        return safe;
    }

    /// <summary>将通过检查的脚点交还原版位置、地块和显示逻辑。</summary>
    /// <param name="point">实际抵达的位置。</param>
    private void PlaceFoot(Vector2 point)
    {
        foot = Source.current_position = point;
        WorldTile tile = TileAt(Map, point);
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>按原版地图坐标查询地块。</summary>
    /// <param name="map">当前人物所属地图。</param>
    /// <param name="point">脚点或选点的地图坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>维持原版左右朝向，侧移时整身仍朝原来的正面。</summary>
    private void ApplyFacing()
    {
        if (!Source.asset.can_flip) return;
        Source.setFlip(faceRight);
        Source.updateFlipRotation(.3f);
    }

    /// <summary>立刻释放站姿并记录结果。余形从最后实际脚点继续散开。</summary>
    /// <param name="phase">本次结束的实际原因。</param>
    /// <param name="kind">落脚或中断所用的事件类别。</param>
    /// <param name="point">人物结束时的实际脚点。</param>
    /// <param name="elapsed">本次控制结束的世界秒数。</param>
    private void FinishStep(string phase, EffectEventKind kind, Vector2 point, float elapsed)
    {
        if (stance?.IsHeld == true)
        {
            stance.Dispose();
            Report(phase, point, elapsed, side, kind: kind, strength: Vector2.Distance(origin, foot));
            if (kind == EffectEventKind.Recovering)
                ReportResult(SpellResultKind.Arrived, Source.current_position, side, Source.id,
                    height: Source.position_height);
            Report("斜影步归还控制", point, elapsed, faceRight ? Vector2.right : Vector2.left,
                kind: EffectEventKind.Completed);
        }
        if (drawing != null && !foot.Equals(origin))
        {
            drawing.Settle(foot, Map.getCurWorldTime(), Mathf.Max(0f, time - Windup));
            PixelFxPresentation.Play(drawing);
            drawing = null;
        }
        if (kind == EffectEventKind.Recovering) Complete();
        else Cancel();
    }

    /// <summary>原版整身先朝反侧压身，再把肩送向落脚侧，最后回正。脚底贴着原版脚点。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || !HoldsFoot || renderer.sprite == null) return false;
        return PaintPose(actor, renderer, side, faceRight, time, Mathf.InverseLerp(Windup, Windup + travelTime, time));
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 side, bool faceRight,
        float time, float progress)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float press = load * (1f - Mathf.SmoothStep(0f, 1f, progress / .31f));
        float follow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.09f, .5f, progress));
        float straighten = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, progress));
        float stride = follow * (1f - straighten);
        float plant = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.54f, 1f, progress));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = side * (shoulder * (.33f * stride - .16f * press));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * (.19f * press + .15f * plant)),
            shoulder, renderer.transform.position, scale, null, new Vector2(-.18f * stride, 0f),
            actor.asset.can_flip ? faceRight : null);
        return true;
    }

    /// <summary>提前退出或换世界时收走尚未交给共用时钟的余形。</summary>
    protected override void OnCancel() => drawing?.Dispose();
}
