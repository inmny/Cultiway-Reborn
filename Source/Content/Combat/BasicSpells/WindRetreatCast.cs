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

/// <summary>朝向点选处收身，保持朝向，沿连续干地急退一小步。</summary>
internal sealed class WindRetreatCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WindRetreat", "skills/haste_blessing",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new BasicSpellPattern("#a9dacc")
        {
            MaxParts = 3,
            Sequential = true,
            Scale = true,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = Windup,
            Results = [SpellResultKind.Arrived],
            Create = (input, aim, part, appearance, _) =>
                Create(input, aim, part.Slot.Power, part.Slot.Scale, appearance),
        },
    };

    /// <summary>基础法术与地块许可共用的编号。</summary>
    internal const string AbilityId = "basic.wind_retreat";

    /// <summary>建议的灵力消耗及最远点选距离。</summary>
    internal const float Cost = 4f, Range = WindStepCast.Range;

    /// <summary>完整后退距离和受理时至少要能退的距离，单位为地块。</summary>
    internal const float RetreatDistance = 1.7f, MinimumRetreat = .5f;

    /// <summary>原地收身和实际后退各自经过的世界秒数。</summary>
    internal const float Windup = .075f, Travel = .18f;

    /// <summary>本次急退的完整距离和行进时长，由步幅和步速共同决定。</summary>
    private readonly float retreatDistance;
    private readonly float travelTime;

    /// <summary>本阵位的风翼外观和成长速度。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>无任务时仍用引风步的逐格检查排除原版干坑。</summary>
    private static readonly ConstructionWorldScope dryGround = new(static () => true, AllowsDryGround);

    /// <summary>点选朝向及逐格使用的地面许可。</summary>
    private readonly Vector2 forward;
    private readonly ConstructionWorldScope ground;

    /// <summary>起脚位置和最后写回原版人物的实际脚点。</summary>
    private Vector2 origin, foot;

    /// <summary>整身朝向，纵向瞄准时保留原版左右朝向。</summary>
    private bool faceRight;

    /// <summary>短暂接管的站姿，以及落脚前仍由施放持有的画层。</summary>
    private BodyControlLease stance;
    private WindRetreatDrawing drawing;

    /// <summary>已经推进的世界秒数。</summary>
    private float time;

    /// <summary>记录受理时已经确认的朝向与地面许可。</summary>
    /// <param name="forward">沿点选方向的单位向量。</param>
    /// <param name="ground">包含干地限制和任务边界的地块许可。</param>
    /// <param name="speed">主位指定的行进速度倍率。</param>
    /// <param name="stride">相对原术的步幅。</param>
    /// <param name="appearance">风翼外观和成长速度。</param>
    private WindRetreatCast(Vector2 forward, ConstructionWorldScope ground, float speed, float stride,
        SpellAppearance appearance)
    {
        this.forward = forward;
        this.ground = ground;
        this.appearance = appearance;
        retreatDistance = RetreatDistance * stride;
        travelTime = Travel * stride / speed;
    }

    /// <summary>在灵力支付前检查站姿、点选和至少半格的后退余地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选位置及可选的任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        TryAim(source, target, out _, out _);

    /// <summary>从正式入口创建。点选失效时返回空值，让支付入口退回灵力。</summary>
    /// <param name="input">正式入口交付的原人物。</param>
    /// <param name="target">点选位置及可选的任务许可。</param>
    internal static WindRetreatCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, 1f, default);

    /// <summary>沿用点选和反向地面检查，以本次步速和步幅起手。</summary>
    /// <param name="input">共用入口提供的施术者。</param>
    /// <param name="target">点选位置及可选的任务许可。</param>
    /// <param name="speed">实际后退的速度倍率。</param>
    /// <param name="stride">相对原术的步幅。</param>
    /// <param name="appearance">风翼外观和成长速度。</param>
    private static WindRetreatCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float speed, float stride,
        SpellAppearance appearance) =>
        TryAim(input.Source, target, out Vector2 forward, out ConstructionWorldScope ground)
            ? new WindRetreatCast(forward, ground, speed, stride, appearance)
            : null;

    /// <summary>点选只决定面朝哪边，逐格检查实际经过的反向干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">玩家点选的地图位置。</param>
    /// <param name="forward">通过检查的面朝方向。</param>
    /// <param name="ground">本次用于检查后退路径的地面许可。</param>
    internal static bool TryAim(Actor source, in ActiveAbilityTarget target,
        out Vector2 forward, out ConstructionWorldScope ground)
    {
        forward = Vector2.zero;
        ground = dryGround;
        MapBox map = World.world;
        ConstructionWorldScope scope = target.WorldScope;
        if (map == null || target.Object != null || !CanStand(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || scope?.IsValid() == false)
            return false;

        Vector2 start = source.current_position, aim = target.Position;
        Vector2 offset = aim - start;
        float distance = offset.magnitude;
        if (!(distance > .0001f && distance <= Range) || TileAt(map, aim) == null) return false;

        if (scope != null)
            ground = new ConstructionWorldScope(scope.IsValid,
                (id, tile) => AllowsDryGround(id, tile) && scope.Allows(id, tile));
        forward = offset / distance;
        return WindStepCast.GroundStepPathIsOpen(source, map, start, start - forward * MinimumRetreat, ground, AbilityId);
    }

    /// <summary>沿用引风步的站稳要求，外来推拉接管身体时立即退出。</summary>
    /// <param name="actor">需要核对的人物。</param>
    private static bool CanStand(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    /// <summary>额外排除原版仍标为可行走地面的各级干坑。</summary>
    /// <param name="abilityId">地块许可所用的法术编号。</param>
    /// <param name="tile">引风步逐格检查的地块。</param>
    private static bool AllowsDryGround(string abilityId, WorldTile tile) =>
        tile.main_type != TileLibrary.pit_shallow_waters && tile.main_type != TileLibrary.pit_close_ocean &&
        tile.main_type != TileLibrary.pit_deep_ocean;

    /// <summary>接管站姿和朝向，取消旧寻路，从真实脚点起势。</summary>
    /// <param name="input">共用施放入口交付的资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = foot = Source.current_position;
        faceRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source.setPossessedMovement(false);
        Source._jump_time = 0f;
        PlaceFoot(origin);
        drawing = new WindRetreatDrawing(Root, origin, forward, retreatDistance, unchecked((int)Id), appearance);
        Report("风退收身", origin, time, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先核对站姿和脚点，再扫过下一段干地。落脚或遇挡时从实际脚点收势。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!HoldsFoot || !ground.IsValid())
        {
            Report("风退中断", Source.current_position, elapsed, -forward, kind: EffectEventKind.Interrupted);
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        time = elapsed;
        float progress = Mathf.InverseLerp(Windup, Windup + travelTime, time);
        if (progress <= 0f)
        {
            drawing.DrawWings(time / Windup, 0f, time);
            return;
        }

        float distance = retreatDistance * progress * (2f - progress);
        Vector2 next = origin - forward * distance;
        bool open = RouteIsOpen(next);
        Vector2 reached = open ? next : LastOpenFoot(next);
        if (!reached.Equals(foot))
        {
            bool leaving = foot.Equals(origin);
            PlaceFoot(reached);
            if (leaving) Report("风退离点", origin, time, -forward, kind: EffectEventKind.Released);
        }
        if (!open || progress >= 1f)
        {
            FinishStep(open, progress);
            return;
        }

        drawing.DrawWings(1f, progress, time);
    }

    /// <summary>脚点仍由本次掌管，且人物保持原版地面站姿。</summary>
    private bool HoldsFoot => stance?.IsHeld == true && CanStand(Source) && Source.current_position.Equals(foot);

    /// <summary>核对当前位置到候选脚点间接触的地块、模型和屏障。</summary>
    /// <param name="point">候选脚点。</param>
    private bool RouteIsOpen(Vector2 point) =>
        WindStepCast.GroundStepPathIsOpen(Source, Map, foot, point, ground, AbilityId);

    /// <summary>把已知受挡的小段逐次折半，停在挡点前最后确认安全的位置。</summary>
    /// <param name="blocked">已知走不到的候选脚点。</param>
    private Vector2 LastOpenFoot(Vector2 blocked)
    {
        Vector2 near = foot, far = blocked;
        for (int sample = 0; sample < 7; sample++)
        {
            Vector2 middle = (near + far) * .5f;
            if (RouteIsOpen(middle)) near = middle;
            else far = middle;
        }
        return near;
    }

    /// <summary>把地面位置交回原版人物和影子。整身变形只在画人物时发生。</summary>
    /// <param name="point">本次已经确认安全的真实脚点。</param>
    private void PlaceFoot(Vector2 point)
    {
        ApplyFacing();
        foot = Source.current_position = point;
        WorldTile tile = TileAt(Map, point);
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }

    /// <summary>查找脚点或瞄准点所属的原版地块。</summary>
    /// <param name="map">当前施放所属的地图。</param>
    /// <param name="point">要查询的地图位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>让原版朝向也同步到动作的方向，避免交回人物时还在翻身。</summary>
    private void ApplyFacing()
    {
        if (!Source.asset.can_flip) return;
        Source.setFlip(faceRight);
        Source.updateFlipRotation(.3f);
    }

    /// <summary>在真实终点归还站姿，让余屑独立散去。</summary>
    /// <param name="unblocked">是否沿原路线完成了整步。</param>
    /// <param name="progress">被挡或落脚时，动作已推进的比例。</param>
    private void FinishStep(bool unblocked, float progress)
    {
        ApplyFacing();
        stance.Dispose();
        Report(unblocked ? "风退落脚" : "风退受阻", foot, time, -forward,
            kind: unblocked ? EffectEventKind.Recovering : EffectEventKind.Interrupted,
            strength: Vector2.Distance(origin, foot));
        if (unblocked)
        {
            ReportResult(SpellResultKind.Arrived, Source.current_position, -forward, Source.id,
                height: Source.position_height);
            if (appearance.Target > 1f)
                Report("风退高翅落定", foot, time, -forward, kind: EffectEventKind.Recovering,
                    strength: Vector2.Distance(origin, foot));
        }
        Report("风退归还控制", foot, time, forward, kind: EffectEventKind.Completed);
        drawing.Settle(foot, Map.getCurWorldTime(), progress, time);
        PixelFxPresentation.Play(drawing);
        drawing = null;
        if (unblocked) Complete();
        else Cancel();
    }

    /// <summary>原版整身脚底固定，重心在起手向后压低，急退时加重后仰再回正。</summary>
    /// <param name="actor">原版正在绘制的人物。</param>
    /// <param name="renderer">人物当前的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || !HoldsFoot || renderer.sprite == null) return false;
        return PaintPose(actor, renderer, forward, faceRight, time, Mathf.InverseLerp(Windup, Windup + travelTime, time));
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, bool faceRight,
        float time, float travel)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float release = 1f - Mathf.SmoothStep(.15f, 1f, travel);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = -forward * (shoulder * load * release * (.20f + .20f * Mathf.Sin(Mathf.PI * travel)));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * .20f * load * release), shoulder,
            renderer.transform.position, scale, null, Vector2.zero, actor.asset.can_flip ? faceRight : null);
        return true;
    }

    /// <summary>提前退出时收走尚未交给特效时钟的画层。</summary>
    protected override void OnCancel() => drawing?.Dispose();
}
