using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送一片低斜的侧风刃，只在触及点选的原株时削去少量血量。</summary>
internal sealed class WindPruneCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WindPrune", "skills/haste_blessing",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#b6d5a0")
        {
            DistinctTiles = true,
            Sequential = true,
            Release = ReleaseAt,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, target, part, appearance, _) => Create(input, target, part.Slot.Power, appearance)
        },
    };

    /// <summary>基础法术编号、灵力消耗和最远点选距离。</summary>
    internal const string AbilityId = "basic.wind_prune";
    internal const float Cost = 4f, Range = 4f;

    /// <summary>一次最多削去的血量，树至少保留一点血量。</summary>
    internal const int Damage = 3;

    /// <summary>收风、飞行和余势使用原版世界时间。</summary>
    internal const float ReleaseAt = .10f, Speed = 12f, FlightLimit = .48f, Recovery = .29f;

    /// <summary>记住原株和根格，识别原地换树和原版对象回收。</summary>
    private readonly Building tree;
    private readonly BuildingData treeData;
    private readonly long treeId;
    private readonly WorldTile picked, root;
    private readonly ConstructionWorldScope scope;
    private readonly HashSet<Building> seen = new();

    /// <summary>主位强度决定削去的血量，强于普通刃时从肩高送往上冠。</summary>
    private readonly float power;
    /// <summary>巨相的目标大小和从小到大的时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>实际刃尖、停点、朝向、来向及图层。</summary>
    private Vector3 tip, contact;
    private Vector2 forward, outward;
    private WindPruneDrawing drawing;
    /// <summary>在远景中连起贴地风压、折刃与飞叶的专用画层。</summary>
    private WindPruneGrandDrawing grandDrawing;

    /// <summary>当前时点、实际停下的帧，以及停下的原因。</summary>
    private float time, stoppedAt = -1f, travelled;
    private bool released, blocked;
    private int healthLost;
    private Kingdom kingdom;

    /// <summary>在受理时锁定通过检查的原版树。</summary>
    /// <param name="tile">玩家实际点中的格子。</param>
    /// <param name="scope">本次用来核对动态许可的范围。</param>
    /// <param name="power">实际阵位的作用量倍率。</param>
    /// <param name="appearance">阵位的外观大小和增长时间。</param>
    private WindPruneCast(WorldTile tile, ConstructionWorldScope scope, float power, SpellAppearance appearance)
    {
        picked = tile;
        tree = tile.building;
        treeData = tree.data;
        treeId = treeData.id;
        root = tree.current_tile;
        this.scope = scope;
        this.power = power;
        this.appearance = appearance;
    }

    /// <summary>正式受理在扣灵力之前检查点选。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">地图点和施术许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => Select(source, target) != null;

    /// <summary>从共用基础法术入口创建本次施放。</summary>
    /// <param name="input">正式入口提供的施术者与归属。</param>
    /// <param name="target">地图点和施术许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f);

    /// <summary>在相同点选限制下创建指定强度的裁枝。</summary>
    /// <param name="input">正式入口提供的施术者与归属。</param>
    /// <param name="target">地图点和施术许可。</param>
    /// <param name="power">实际阵位的作用量倍率。</param>
    /// <param name="appearance">阵位的外观大小和增长时间。</param>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float power,
        SpellAppearance appearance = default) =>
        Select(input.Source, target) is { } tile ? new WindPruneCast(tile, target.WorldScope, power, appearance) : null;

    /// <summary>严格使用实际点中的格子，树的占地和原根格都需得到许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">地图点和施术许可。</param>
    internal static WorldTile Select(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return null;
        Vector2 aim = target.Position;
        if (!((aim - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = WallSparkContact.TileAt(map, aim);
        Building candidate = tile?.building;
        if (!CanPrune(candidate) || !InRange(source, candidate.current_tile) ||
            !Allows(target.WorldScope, tile, candidate.current_tile)) return null;
        return tile;
    }

    /// <summary>只允许处于正常状态、留有可削血量的原版树。</summary>
    /// <param name="candidate">点选格上当前的建筑。</param>
    internal static bool CanPrune(Building candidate) =>
        candidate?.data != null && candidate.asset is { building_type: BuildingType.Building_Tree,
            main_path: "buildings/trees/" } && candidate.isUsable() && candidate.isNormal() &&
        candidate.isAnimationState(BuildingAnimationState.Normal) && !candidate.chopped &&
        candidate.current_tile?.building == candidate && candidate.getHealth() > 1;

    /// <summary>确认实际点中格及原株根格仍在本次许可内。</summary>
    /// <param name="scope">本次动态许可。</param>
    /// <param name="tile">点中的占地格。</param>
    /// <param name="root">原株根格。</param>
    private static bool Allows(ConstructionWorldScope scope, WorldTile tile, WorldTile root) =>
        scope == null || scope.Allows(AbilityId, tile) && (tile == root || scope.Allows(AbilityId, root));

    /// <summary>从当前施术者脚位量到原根格。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="root">原株根格。</param>
    private static bool InRange(Actor source, WorldTile root) =>
        ((Vector2)root.posV3 - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>收风前记录真实身位和朝向。</summary>
    /// <param name="input">本次施术者与归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        kingdom = input.Opponents ?? Source.kingdom;
        forward = ((Vector2)root.posV3 - Source.current_position).normalized;
        if (forward == Vector2.zero) forward = input.Right ? Vector2.right : Vector2.left;
        tip = Launch();
        if (appearance.Target > 1f)
            grandDrawing = Own(new WindPruneGrandDrawing(Root, unchecked((int)Id)));
        else
            drawing = Own(new WindPruneDrawing(Root, unchecked((int)Id)));
        Note("裁枝收风", tip, 0f, EffectEventKind.Preparing, treeId);
    }

    /// <summary>普通刃从低位送出，重刃从肩高送向上冠。</summary>
    private Vector3 Launch() => LaunchFrom(Source, power > 1f);

    /// <summary>从人物的实际脚点和身体高度取得裁枝起点。</summary>
    internal static Vector3 LaunchFrom(Actor caster, bool high) => SpatialActorPose.Foot(caster) +
        Vector3.forward * (high
            ? Mathf.Clamp(SpatialActorPose.Height(caster) * .78f, .45f, 1.3f)
            : Mathf.Clamp(SpatialActorPose.Height(caster) * .37f, .25f, .62f));

    /// <summary>推进实体飞行，再按停下的原因播放局部余势。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f) Fly(elapsed);
        time = elapsed;
        float age = stoppedAt < 0f ? -1f : elapsed - stoppedAt;
        if (age >= (grandDrawing == null ? Recovery : WindPruneGrandDrawing.Recovery))
        {
            Note("裁枝收尽", contact, elapsed, EffectEventKind.Completed, treeId);
            Complete();
            return;
        }

        if (grandDrawing != null)
            grandDrawing.Draw(tip, forward, elapsed, released, travelled, age, contact, outward, healthLost > 0,
                blocked, appearance.At(elapsed, appearance.Seconds));
        else
            drawing.Draw(tip, forward, elapsed, released, travelled, age, contact, outward, healthLost > 0, blocked);
    }

    /// <summary>在每一段真实行程开始前复核原株和许可，再取最先碰到的实体。</summary>
    /// <param name="elapsed">当前推进到的世界秒数。</param>
    private void Fly(float elapsed)
    {
        if (picked.building != tree || tree.data != treeData || treeData.id != treeId ||
            tree.current_tile != root || !CanPrune(tree))
        {
            Stop("裁枝失株空收", tip, elapsed, elapsed, EffectEventKind.Interrupted, treeId);
            return;
        }
        if (scope?.IsValid() == false || !Allows(scope, picked, root) || !released && !InRange(Source, root))
        {
            Stop("裁枝失许空收", tip, elapsed, elapsed, EffectEventKind.Interrupted, treeId);
            return;
        }

        if (!released)
        {
            tip = Launch();
            if (elapsed < ReleaseAt) return;
            released = true;
            Note("裁枝出手", tip, ReleaseAt, EffectEventKind.Released, treeId);
        }

        float until = Mathf.Min(elapsed, ReleaseAt + FlightLimit);
        float fromTime = Mathf.Max(ReleaseAt, time);
        if (!WindPruneContact.TryTreeSection(tree, power > 1f, out var section))
        {
            Stop("裁枝掠空", tip, elapsed, elapsed, EffectEventKind.Interrupted, treeId);
            return;
        }
        Vector3 next = Vector3.MoveTowards(tip, section.A, Speed * (until - fromTime));
        Vector2 step = (Vector2)(next - tip);
        if (step.sqrMagnitude > .000001f) forward = step.normalized;
        var first = WindPruneContact.First(Map, tip, next, section, tree, scope, kingdom, Source.id, seen);
        if (first.Fraction <= 1f)
        {
            travelled += step.magnitude * first.Fraction;
            tip = Vector3.Lerp(tip, next, first.Fraction);
            outward = first.Outward;
            float at = Mathf.Lerp(fromTime, until, first.Fraction);
            if (first.Tree)
                Hit(first.Point, at, elapsed);
            else
            {
                blocked = !first.Restricted;
                Stop(blocked ? "裁枝受挡" : "裁枝越界空收", first.Point, at, elapsed,
                    blocked ? EffectEventKind.Clash : EffectEventKind.Interrupted, first.Id);
            }
            return;
        }

        travelled += step.magnitude;
        tip = next;
        if (until >= ReleaseAt + FlightLimit)
            Stop("裁枝掠空", tip, until, elapsed, EffectEventKind.Interrupted, treeId);
    }

    /// <summary>只对原株调用原版建筑受击，回读成功削去的血量后才允许画飞叶。</summary>
    /// <param name="point">实际碰到树的边缘。</param>
    /// <param name="at">路径扫到边缘的时点。</param>
    /// <param name="elapsed">本帧实际发布结算的时点。</param>
    private void Hit(Vector3 point, float at, float elapsed)
    {
        Stop("裁枝触树", point, at, elapsed, EffectEventKind.Contact, treeId);
        int before = tree.getHealth();
        tree.getHit(Mathf.Min(Mathf.RoundToInt(Damage * power), before - 1), pFlash: false, pAttackType: AttackType.Other,
            pSkipIfShake: false, pCheckDamageReduction: false);
        healthLost = before - tree.getHealth();
        if (healthLost > 0)
        {
            Note("裁枝削血", point, at, EffectEventKind.WorldResult, treeId, healthLost);
            ReportResult(SpellResultKind.Damage, point, forward, treeId, healthLost, height: point.z);
        }
    }

    /// <summary>关掉有效飞行，从已确认的点进入收势。</summary>
    /// <param name="phase">实录中的结果名称。</param>
    /// <param name="point">真实结束点。</param>
    /// <param name="at">扫掠所得时点。</param>
    /// <param name="elapsed">游戏表现能够开始收束的时点。</param>
    /// <param name="kind">实录的事件类型。</param>
    /// <param name="id">相关树、挡格或挡物的编号。</param>
    private void Stop(string phase, Vector3 point, float at, float elapsed, EffectEventKind kind, long id)
    {
        stoppedAt = elapsed;
        contact = point;
        Note(phase, point, at, kind, id);
    }

    /// <summary>用原版整身贴图做一次轻收和斜送，脚位由原版保留。</summary>
    /// <param name="actor">正在绘制的人物。</param>
    /// <param name="renderer">人物的原版整身画层。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && PaintGesture(actor, renderer, forward, time, released);

    /// <summary>沿用原来的轻收与斜送动作，脚位仍由原版人物保留。</summary>
    internal static bool PaintGesture(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool released)
    {
        if (time >= .28f || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .08f, time) * (1f - Mathf.InverseLerp(.08f, .15f, time));
        float push = released
            ? Mathf.InverseLerp(.09f, .15f, time) * (1f - Mathf.InverseLerp(.15f, .28f, time))
            : 0f;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * (.19f * push - .10f * pull),
            renderer.sprite.bounds.size.y * scale * .56f, renderer.transform.position, scale, null,
            Vector2.zero, flipX: Mathf.Abs(forward.x) > .02f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>把触点地面坐标、离地高度和实际扣血一并交给实录。</summary>
    /// <param name="phase">阶段或结果名称。</param>
    /// <param name="point">实际点。</param>
    /// <param name="at">本次施放经过的时间。</param>
    /// <param name="kind">实录的事件类型。</param>
    /// <param name="id">原版对象或格子编号。</param>
    /// <param name="health">已回读的削血量。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long id, int health = 0) =>
        Report(phase, point, at, forward, id, health, kind: kind, height: point.z);
}
