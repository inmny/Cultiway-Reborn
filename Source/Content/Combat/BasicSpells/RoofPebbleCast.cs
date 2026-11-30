using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>檐砾固定一座原版人类住宅，只在下降末段触到原屋屋面时削减生命。</summary>
internal sealed partial class RoofPebbleCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RoofPebble", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d8ae86")
        {
            Release = RoofPebbleCast.Release,
            Sequential = true,
            DistinctTiles = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, target, part, appearance, _) => Create(input, target, part.Slot.Power, appearance)
        },
    };

    /// <summary>基础法术的编号、灵力消耗和点选半径。</summary>
    internal const string AbilityId = "basic.roof_pebble";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>石身半径、出手时点、回身时点和两种收势的时长。</summary>
    internal const float Radius = .22f;
    internal const float Release = .15f, Recover = .33f, Scatter = .36f, Withdraw = .12f, Step = .018f;

    /// <summary>受理当下选中的格子、原版房屋及建筑身份。</summary>
    private readonly WorldTile picked, footing;
    private readonly Building house;
    private readonly BuildingData identity;
    private readonly BuildingAsset material;
    private readonly long houseId;
    private readonly ConstructionWorldScope scope;

    /// <summary>重砾比普通砾石举得更高，滞空更久。</summary>
    private readonly float power;
    /// <summary>巨相的页岩分层及增长时长。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>实际石心轨迹、最后画出的岩心、接触结果及当前画层。</summary>
    private RoofPebbleDrawing drawing;
    /// <summary>巨相沿同一真实石心绘制页岩山脊。</summary>
    private RoofPebbleGrandDrawing grandDrawing;
    private Vector2 direction;
    private Vector3 launch, aim, centre;
    private float time, duration, stopAt = -1f;
    private Touch impact;
    private bool released, empty;
    /// <summary>离手前记录挡面查询用的来源身份。</summary>
    private Kingdom kingdom;
    private long sourceId;

    /// <summary>原版受击后回读的实际生命差。</summary>
    internal int HealthLost { get; private set; }

    /// <summary>离手后石头独立飞行。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>锁定受理时的原屋和本次点选权限。</summary>
    /// <param name="tile">点中的建筑占地格。</param>
    /// <param name="scope">本次可选的世界许可。</param>
    /// <param name="power">法阵主位的作用倍率。</param>
    /// <param name="appearance">本阵位的外观参数。</param>
    private RoofPebbleCast(WorldTile tile, ConstructionWorldScope scope, float power, SpellAppearance appearance)
    {
        picked = tile;
        house = tile.building;
        footing = house.current_tile;
        identity = house.data;
        material = house.asset;
        houseId = house.id;
        this.scope = scope;
        this.power = power;
        this.appearance = appearance;
    }

    /// <summary>正式支付前只读检查点选位置、建筑种类和可读屋面。</summary>
    /// <param name="source">准备出手的人物。</param>
    /// <param name="target">地图点选和世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TargetTile(source, target) != null;

    /// <summary>由基础法术登记入口创建实际施放。</summary>
    /// <param name="input">共用入口交来的来源和朝向。</param>
    /// <param name="target">原始点选及本次世界许可。</param>
    internal static RoofPebbleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default);

    /// <summary>从同一个住宅选点入口创建普通或重砾飞行。</summary>
    /// <param name="input">实际施术来源。</param>
    /// <param name="target">点中的住宅占地和世界许可。</param>
    /// <param name="power">法阵主位的作用倍率。</param>
    /// <param name="appearance">本阵位的外观参数。</param>
    private static RoofPebbleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float power,
        SpellAppearance appearance) =>
        TargetTile(input.Source, target) is { } tile ? new RoofPebbleCast(tile, target.WorldScope, power, appearance) : null;

    /// <summary>只接受四格内、仍可使用的原版人类住宅占地。</summary>
    /// <param name="source">从脚下量距的人物。</param>
    /// <param name="target">本次地图点选。</param>
    private static WorldTile TargetTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            !(((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = TileAt(World.world, target.Position);
        Building candidate = tile?.building;
        if (!IsHouse(candidate) || candidate.current_tile is not { } foot || foot.building != candidate ||
            !Permitted(target.WorldScope, tile, foot)) return null;
        return ReadRoof(candidate.calculateMainSprite()) != null ? tile : null;
    }

    /// <summary>核对原版住宅编号、已建成状态及完好的屋身。</summary>
    /// <param name="building">格子当前登记的建筑。</param>
    internal static bool IsHouse(Building building) =>
        building?.data != null && building.asset is
        {
            city_building: true, building_type: BuildingType.Building_Civ, type: "type_house", flora: false,
            id: "house_human_0" or "house_human_1" or "house_human_2" or "house_human_3" or "house_human_4" or "house_human_5"
        } && building.isUsable() && building.isNormal() && !building.isUnderConstruction() &&
        building.isAnimationState(BuildingAnimationState.Normal);

    /// <summary>同时检查点中的格子和原建筑的地基。</summary>
    /// <param name="scope">本次行动的动态许可。</param>
    /// <param name="picked">点选格。</param>
    /// <param name="foot">地基格。</param>
    private static bool Permitted(ConstructionWorldScope scope, WorldTile picked, WorldTile foot) =>
        scope == null || scope.IsValid() && scope.Allows(AbilityId, picked) &&
        (picked == foot || scope.Allows(AbilityId, foot));

    /// <summary>物件池复用、同格重建、升级或倒塌都会使原点选失效。</summary>
    private bool SameHouse() => picked.building == house && footing.building == house && house.current_tile == footing &&
        ReferenceEquals(house.data, identity) && house.id == houseId && house.asset == material &&
        IsHouse(house) && Permitted(scope, picked, footing);

    /// <summary>从正式世界取起手与屋面瞄点，整身带动肩前岩石。</summary>
    /// <param name="input">正式受理提供的默认朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = ((Vector2)footing.posV3 - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? Source.kingdom;
        sourceId = Source.id;
        int seed = unchecked((int)Id);
        if (appearance.Target > 1f) grandDrawing = Own(new RoofPebbleGrandDrawing(Root, seed, appearance));
        else drawing = Own(new RoofPebbleDrawing(Root, seed));
        ReadAim();
        CaptureBodies();
        RememberBodies();
        Note("檐砾起手", centre, 0f, EffectEventKind.Preparing, houseId);
    }

    /// <summary>从整身挂点抬起石身，瞄准原版屋顶实色连续的那一列。</summary>
    private bool ReadAim()
    {
        if (RoofFor(house) is not { } roof) return false;
        aim = roof.Aim();
        float distance = Vector2.Distance(Source.current_position, aim);
        launch = LaunchAt(Source, direction, aim, distance);
        duration = FlightTime(distance) + .45f * Mathf.Max(0f, power - 1f);
        centre = launch;
        return true;
    }

    internal static Vector3 LaunchAt(Actor source, Vector2 direction, Vector3 aim, float distance)
    {
        Vector3 launch = SpatialActorPose.Hand(source, direction, Mathf.Min(.32f, distance * .22f));
        launch.z = Mathf.Max(launch.z + GroundAt(launch) + .15f, aim.z + Radius + .14f);
        return launch;
    }

    internal static float FlightTime(float distance) => Mathf.Lerp(.33f, .48f, Mathf.Clamp01(distance / Range));

    /// <summary>先确认原屋，再沿短弧逐段找首触点，最后只播放已经确定的收势。</summary>
    /// <param name="elapsed">自受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stopAt < 0f)
        {
            if (!SameHouse() || !released && !ReadAim() || released && RoofFor(house) == null)
                EmptyAt(elapsed);
            else
            {
                CaptureBodies();
                if (elapsed >= Release)
                {
                    if (!released)
                    {
                        released = true;
                        Note("檐砾离手", launch, Release, EffectEventKind.Released, houseId);
                    }

                    float end = Mathf.Min(elapsed, Release + duration);
                    for (float start = Mathf.Max(time, Release); start < end && stopAt < 0f;)
                    {
                        float next = Mathf.Min(end, start + Step);
                        Sweep(start, next, elapsed);
                        start = next;
                    }
                    if (stopAt < 0f && end >= Release + duration) EmptyAt(end);
                }
                RememberBodies();
            }
        }

        time = elapsed;
        float age = time - stopAt;
        float scatter = grandDrawing == null ? Scatter : RoofPebbleGrandDrawing.Scatter;
        if (stopAt >= 0f && age >= (empty ? Withdraw : scatter))
        {
            Note("檐砾收尽", empty ? centre : impact.Point, time, EffectEventKind.Completed, houseId);
            Complete();
        }
        else if (stopAt >= 0f && !empty)
        {
            if (grandDrawing != null)
                grandDrawing.Breaking(impact.Point, impact.Normal, direction, stopAt, age, impact.Roof, GroundAt);
            else
                drawing.Breaking(centre, impact.Point, impact.Normal, direction, Progress(stopAt), age, impact.Roof, GroundAt);
        }
        else
        {
            float form = empty ? 1f - Mathf.Clamp01(age / Withdraw) : Mathf.InverseLerp(.02f, .09f, time);
            if (grandDrawing != null) grandDrawing.Flight(centre, GroundAt(centre), direction, Progress(time), time, form);
            else drawing.Flight(centre, GroundAt(centre), direction, Progress(time), form);
        }
    }

    /// <summary>石头先抬半格，平移在末段收短，重量沿下折的一拍落到屋面。</summary>
    /// <param name="at">施放内的时点。</param>
    private Vector3 CentreAt(float at) => Curve(launch, aim, direction, Progress(at), power);

    internal static Vector3 Curve(Vector3 launch, Vector3 aim, Vector2 direction, float progress, float power = 1f)
    {
        float travel = progress * (1.55f - .55f * progress);
        Vector3 point = Vector3.Lerp(launch, aim, travel);
        float bow = .14f * Mathf.Sin(Mathf.PI * progress);
        point += new Vector3(-direction.y * bow, direction.x * bow, 0f);
        float rise = .64f + 1.6f * Mathf.Max(0f, power - 1f);
        point.z = Mathf.Lerp(launch.z, aim.z, progress) +
            rise * Mathf.Sin(Mathf.PI * progress) - .54f * Mathf.Pow(progress, 5f);
        return point;
    }

    /// <summary>把施放时间换成石头离手后的飞行比例。</summary>
    /// <param name="at">施放内的时点。</param>
    private float Progress(float at) => released ? Mathf.Clamp01((at - Release) / duration) : 0f;

    /// <summary>许可或原屋失效时，从最后实际出现的位置收走岩石。</summary>
    /// <param name="at">发现目标失效的时点。</param>
    private void EmptyAt(float at)
    {
        stopAt = at;
        empty = true;
        Note("檐砾空收", centre, at, EffectEventKind.WorldResult, houseId);
    }

    /// <summary>每颗石头只结算一次。只有原屋下降触面会调用原版建筑受击。</summary>
    /// <param name="hit">首个接触的实际表面点、法线和对象。</param>
    /// <param name="at">接触发生的时点。</param>
    private void Break(Touch hit, float at)
    {
        if (hit.Roof && (!SameHouse() || scope != null &&
                (TileAt(Map, hit.Point) is not { } tile || !scope.Allows(AbilityId, tile))))
        {
            EmptyAt(at);
            return;
        }

        stopAt = at;
        impact = hit;
        Note(hit.Roof ? "檐砾触屋面" : "檐砾碰挡面", hit.Point, at,
            hit.Roof ? EffectEventKind.Contact : EffectEventKind.Clash, hit.Target);
        if (!hit.Roof) return;

        int damage = Mathf.RoundToInt((6 + (int)(-Id % 3)) * power);
        HealthLost = HitRoof(house, SourceAlive ? Source : null, damage);
        if (HealthLost > 0)
        {
            Note("檐砾削屋", hit.Point, at, EffectEventKind.Damage, houseId, HealthLost);
            ReportResult(SpellResultKind.Damage, hit.Point, direction, houseId, HealthLost,
                height: hit.Point.z - GroundAt(hit.Point));
        }
    }

    internal static int HitRoof(Building house, Actor source, int damage)
    {
        int before = house.getHealth();
        damage = Mathf.Min(before - 1, damage);
        if (damage > 0)
            house.getHit(damage, pFlash: false, pAttackType: AttackType.Other, pAttacker: source,
                pSkipIfShake: false, pCheckDamageReduction: false);
        return before - house.getHealth();
    }

    /// <summary>用原版整身贴图表示收肩、送石和回正。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">人物原版整身画层。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && PaintCaster(actor, renderer, direction, time);
    }

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 direction, float time)
    {
        if (time >= Recover || renderer.sprite == null) return false;
        float gather = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, Release, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, Release, time)) *
            (1f - Mathf.InverseLerp(Release, Recover, time));
        Vector3 shift = (Vector3)direction * (.12f * push - .08f * gather) +
            Vector3.forward * (.05f * push - .04f * gather);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .55f,
            renderer.transform.position, scale, null, new Vector2(.07f * push, -.06f * gather),
            flipX: Mathf.Abs(direction.x) > .01f ? direction.x > 0f : actor.flip);
        return true;
    }

    /// <summary>取实际地图坐标所在格。</summary>
    /// <param name="map">所属世界。</param>
    /// <param name="point">地图平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>共同世界高度的地表基准。</summary>
    /// <param name="at">地图平面位置。</param>
    internal static float GroundAt(Vector2 at) => ConstructedAbilityService.BodyTerrain?.Sample(at.x, at.y) ?? 0f;

    /// <summary>实录保持触点、离地高度、对象编号和回读后的扣血同源。</summary>
    /// <param name="phase">已发生的动作。</param>
    /// <param name="point">实际世界空间点。</param>
    /// <param name="at">本次施放内的时点。</param>
    /// <param name="kind">实录事件类型。</param>
    /// <param name="target">接触对象或原屋编号。</param>
    /// <param name="health">原版受击后读回的生命差。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target, int health = 0) =>
        Report(phase, point, at, direction, target, health, kind: kind, height: point.z - GroundAt(point));
}
