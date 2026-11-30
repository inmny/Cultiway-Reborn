using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁定近处地面，四块贴地晶片各自向心扫过，靠近后同时压碎。</summary>
/// <param name="order">正式施放的伤害倍率和世界范围。</param>
/// <param name="shardWidth">晶片垂直于行进方向的宽度倍率。</param>
/// <param name="appearance">远景晶脊的放大与生长速度。</param>
/// <param name="targets">整阵只允许同一人受击一次时的共用名单。</param>
internal sealed class InwardCrystalCast(ActiveAbilityTarget order, float shardWidth = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.InwardCrystal", "element_root/entropy",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = static (_, aim) => CanForm(World.world, aim.Position, aim),
        AlsoCheckDefaultAim = true,
        Pattern = new("#c299ef")
        {
            Release = ReleaseAt, Effect = CrushAt, Power = true, Scale = true, Once = true,
            VisualScale = true, VisualGrowth = true, AimAtEnemies = true, Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, shared) => new InwardCrystalCast(aim, part.Slot.Scale, look, shared),
        },
    };

    /// <summary>供基础法术登记的编号、灵力和选点距离。</summary>
    internal const string AbilityId = "basic.inward_crystal";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>凝片、向心压拢和碎屑退尽的时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .14f, CrushAt = .35f, FadeFor = .23f;

    /// <summary>巨相留出立棱、贴地合拢和碎屑落回地面的时间。</summary>
    internal const float GrandReleaseAt = .31f, GrandCrushAt = .68f, GrandFadeFor = .38f;
    private float ReleaseTime => appearance.Target > 1f ? GrandReleaseAt : ReleaseAt;
    private float CrushTime => appearance.Target > 1f ? GrandCrushAt : CrushAt;
    private float FadeTime => appearance.Target > 1f ? GrandFadeFor : FadeFor;

    /// <summary>晶片中心从外缘走到内尖交叠处。贴地范围只碰得到低于晶片底面的脚。</summary>
    internal const float Outer = 1.4f, Inner = .30f, FootHeight = .12f, Damage = 16f;

    /// <summary>四块晶片共用的绘制和结算资料。四个轮廓都从向心尖端开始绕一圈。</summary>
    private readonly Shard[] shards = CreateShards();

    internal static Shard[] CreateShards() =>
    [
        new([new(-.43f, -.05f), new(-.17f, -.22f), new(.27f, -.19f), new(.38f, .03f),
            new(.12f, .23f), new(-.19f, .16f)]),
        new([new(-.40f, .04f), new(-.18f, -.18f), new(.21f, -.24f), new(.36f, -.03f),
            new(.20f, .18f), new(-.12f, .20f)]),
        new([new(-.44f, .01f), new(-.23f, -.21f), new(.23f, -.17f), new(.32f, .07f),
            new(.07f, .23f), new(-.22f, .17f)]),
        new([new(-.41f, -.04f), new(-.07f, -.23f), new(.29f, -.15f), new(.40f, .04f),
            new(.13f, .18f), new(-.17f, .21f)])
    ];

    /// <summary>敌人的前后脚位、本段最早触点，以及整次施放已经排入受击的人。</summary>
    private Dictionary<long, Vector3> previousFeet = new(), feet = new();
    private readonly Dictionary<long, Touch> contacts = new();
    private readonly HashSet<long> hit = new();

    /// <summary>本次锁定的位置、敌我规则、伤害与演出状态。</summary>
    private Vector2 centre, forward;
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private InwardCrystalDrawing drawing;
    private double started;
    private float time;
    private int pending;
    private bool stopped;

    /// <summary>一块晶片的地表轮廓和实际位置，碎开后保存落点与来向供绘制读取。</summary>
    /// <param name="outline">以向外和侧边为轴的凸形轮廓，单位为地块。</param>
    internal sealed class Shard(Vector2[] outline)
    {
        /// <summary>共用轮廓、向外轴以及晶片中心。</summary>
        internal readonly Vector2[] Outline = outline;
        internal Vector2 Outward, Position;

        /// <summary>碎裂的真实位置、高度和时间。未碎裂时刻为负。</summary>
        internal Vector3 BreakPoint;
        internal Vector2 AwayFromBlock;
        internal float BrokenAt = -1f;

        /// <summary>垂直于行进方向的地面轴。</summary>
        internal Vector2 Side => new(-Outward.y, Outward.x);

        /// <summary>把轮廓沿地面轴铺开，限定会碰到的脚位高度。</summary>
        /// <param name="position">晶片的地面中心。</param>
        internal AbilityCapsule At(Vector2 position)
        {
            Vector3 middle = new(position.x, position.y, (FootHeight - .04f) * .5f);
            var frame = Matrix4x4.identity;
            frame.SetColumn(0, (Vector3)Outward);
            frame.SetColumn(1, Vector3.forward * ((FootHeight + .04f) * .5f));
            frame.SetColumn(2, (Vector3)Side);
            frame.SetColumn(3, new Vector4(middle.x, middle.y, middle.z, 1f));
            return new AbilityCapsule(0, middle, middle, 0f, null, prism: new AbilityPrism(Outline, frame));
        }
    }

    /// <summary>本段中一块晶片最先贴到一双脚时的资料。</summary>
    /// <param name="piece">接触的晶片。</param>
    /// <param name="point">实际触脚的地图点和高度。</param>
    /// <param name="offset">触点相对晶片接触时中心的地面偏移。</param>
    /// <param name="fraction">当前行进段上实际接触的比例。</param>
    private readonly struct Touch(Shard piece, Vector3 point, Vector2 offset, float fraction)
    {
        /// <summary>晶片、触脚位置与这一段的接触比例。</summary>
        internal readonly Shard Piece = piece;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Offset = offset;
        internal readonly float Fraction = fraction;
    }

    /// <summary>接到正式点地入口，拒绝过远或不能成片的落点。</summary>
    /// <param name="input">施术者与实际瞄准点。</param>
    /// <param name="order">正式施放的世界范围。</param>
    internal static InwardCrystalCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        (input.Target - input.Source.current_position).sqrMagnitude <= Range * Range &&
        CanForm(World.world, input.Target, order) ? new InwardCrystalCast(order) : null;

    /// <summary>收拢开始后，已经离手的晶片在原地走完。</summary>
    protected override bool SurvivesSource => time >= ReleaseTime;

    /// <summary>固定瞄点与四条方向，记录外缘位置，先查每片是否有空间出现。</summary>
    /// <param name="input">实际施放位置与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        centre = input.Target;
        forward = (centre - Source.current_position).normalized;
        if (forward == Vector2.zero) forward = input.Right ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, Damage * order.RuntimeData.ResolveEffectScale(),
            new ElementComposition(entropy: 1f), damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new InwardCrystalDrawing(Root, centre, shards, unchecked((int)Id), appearance));
        Report("合晶锁点", centre, 0f, forward, kind: EffectEventKind.Preparing);

        Vector2 axis = forward;
        foreach (Shard shard in shards)
        {
            // 绘制和扫掠使用同一份加宽轮廓，保留每片原有的向心行程。
            for (int corner = 0; corner < shard.Outline.Length; corner++)
                shard.Outline[corner].y *= shardWidth;
            shard.Outward = axis;
            shard.Position = centre + axis * Outer;
            var shape = shard.At(shard.Position);
            FirstBlock(shape, shape, out Vector3 point, out Vector2 away, out string block);
            if (block == null)
                Report("合晶凝片", shard.Position, 0f, -axis, kind: EffectEventKind.Preparing);
            else
                Break(shard, point, 0f, away, block);
            axis = shard.Side;
        }

        ReadFeet(previousFeet);
        drawing.Draw(0f);
    }

    /// <summary>按前后脚位逐段扫掠，到点只碎剩下的晶片，等受击回执与余屑收尽。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float before = time;
        time = elapsed;
        if (before < CrushTime)
        {
            if (!CanForm(Map, centre, order))
            {
                Cancel();
                return;
            }

            ReadFeet(feet);
            if (before < ReleaseTime && time >= ReleaseTime)
                Report("合晶压拢", centre, ReleaseTime, forward, kind: EffectEventKind.Released);
            if (time >= ReleaseTime)
                Sweep(before, time, Mathf.Max(before, ReleaseTime), Mathf.Min(time, CrushTime));
            (previousFeet, feet) = (feet, previousFeet);
            if (time >= CrushTime) Crush();
        }

        if (time >= CrushTime + FadeTime && pending == 0)
        {
            Report("合晶散尽", centre, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(time);
    }

    /// <summary>采集当前敌人的真实脚位与离地高度。多读一点范围以保留进出边缘的人。</summary>
    /// <param name="output">复用本帧的脚位表。</param>
    private void ReadFeet(Dictionary<long, Vector3> output)
    {
        output.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Outer + 2f, enemies))
            if (!hit.Contains(actor.id) && targets?.CanAffect(actor.id) != false)
                output[actor.id] = new Vector3(actor.current_position.x, actor.current_position.y, actor.position_height);
    }

    /// <summary>分别裁短四段，再用共用扫掠与连续脚位求交，同一个人只保留实际最先一触。</summary>
    /// <param name="before">上次采集脚位的时刻。</param>
    /// <param name="now">本次采集脚位的时刻。</param>
    /// <param name="from">这一步开始生效的时刻。</param>
    /// <param name="to">这一步结束生效的时刻。</param>
    private void Sweep(float before, float now, float from, float to)
    {
        float feetFrom = Mathf.InverseLerp(before, now, from), feetTo = Mathf.InverseLerp(before, now, to);
        float reach = Mathf.Lerp(Outer, Inner, Mathf.InverseLerp(ReleaseTime, CrushTime, to));
        contacts.Clear();
        foreach (Shard shard in shards)
        {
            if (shard.BrokenAt >= 0f) continue;
            Vector2 end = centre + shard.Outward * reach;
            var first = shard.At(shard.Position);
            var last = shard.At(end);
            float limit = FirstBlock(first, last, out Vector3 wall, out Vector2 away, out string block);
            Bounds area = AbilityContactIndex.Swept(first, last);
            float until = Mathf.Min(1f, limit);
            foreach (var pair in feet)
            {
                Vector3 current = pair.Value;
                if (!previousFeet.TryGetValue(pair.Key, out Vector3 previous)) previous = current;
                var startFoot = PointAt(Vector3.Lerp(previous, current, feetFrom));
                var endFoot = PointAt(Vector3.Lerp(previous, current, feetTo));
                if (!area.Intersects(AbilityContactIndex.Swept(startFoot, endFoot)) ||
                    !AbilityPairSweep.FindWithin(first, last, startFoot, endFoot, 0f, until, limit,
                        out float at, out Vector3 point, out _) ||
                    contacts.TryGetValue(pair.Key, out Touch earlier) && at >= earlier.Fraction ||
                    !IsOpen(TileAt(Map, point), order)) continue;
                Vector2 offset = (Vector2)point - Vector2.Lerp(shard.Position, end, at);
                contacts[pair.Key] = new Touch(shard, point, offset, at);
            }

            shard.Position = Vector2.Lerp(shard.Position, end, until);
            if (block != null) Break(shard, wall, Mathf.Lerp(from, to, limit), away, block);
        }

        foreach (var pair in contacts.OrderBy(pair => pair.Value.Fraction).ThenBy(pair => pair.Key))
            Queue(pair.Key, pair.Value, Mathf.Lerp(from, to, pair.Value.Fraction));
    }

    /// <summary>求这一段最早的实心格或敌方屏障。相同位置上挡面先于触脚。</summary>
    /// <param name="first">晶片的起始形状。</param>
    /// <param name="last">未截短的末态。</param>
    /// <param name="point">最早碰到的挡面位置。</param>
    /// <param name="away">碎屑离开挡面的方向。</param>
    /// <param name="phase">实际阻挡的事件名。</param>
    private float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out Vector2 away,
        out string phase) => FirstBlock(first, last, Map, order, kingdom, Source.id, out point, out away, out phase);

    internal static float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, MapBox map,
        in ActiveAbilityTarget order, Kingdom kingdom, long source, out Vector3 point, out Vector2 away,
        out string phase)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 low = swept.min, high = swept.max;
        float limit = float.PositiveInfinity;
        point = default;
        away = default;
        phase = null;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (IsOpen(map.GetTile(column, row), order)) continue;
            Vector3 cell = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, cell, cell, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(first, last, wall, wall, out float fraction, out Vector3 touch, out _) ||
                fraction >= limit) continue;

            Vector2 fromCell = (Vector2)(touch - cell);
            away = Mathf.Abs(fromCell.x) >= Mathf.Abs(fromCell.y)
                ? new Vector2(fromCell.x < 0f ? -1f : 1f, 0f)
                : new Vector2(0f, fromCell.y < 0f ? -1f : 1f);
            Vector2 face = (Vector2)cell + away * .5f + new Vector2(
                away.x == 0f ? Mathf.Clamp(fromCell.x, -.5f, .5f) : 0f,
                away.y == 0f ? Mathf.Clamp(fromCell.y, -.5f, .5f) : 0f);
            point = new Vector3(face.x, face.y, Mathf.Clamp(touch.z, 0f, FootHeight));
            limit = fraction;
            phase = "合晶墙挡";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, source,
                out float barrierAt, out Vector3 barrier) && barrierAt < limit)
        {
            limit = barrierAt;
            point = barrier;
            away = ((Vector2)(first.A - last.A)).normalized;
            phase = "合晶屏障挡";
        }

        return limit;
    }

    /// <summary>碎片留在真实挡面，后续只播放碎屑。</summary>
    /// <param name="shard">发生阻挡的晶片。</param>
    /// <param name="point">挡面的实际位置。</param>
    /// <param name="at">实际抵达挡面的时间。</param>
    /// <param name="away">背离挡面的方向。</param>
    /// <param name="phase">墙格或屏障的记事名称。</param>
    private void Break(Shard shard, Vector3 point, float at, Vector2 away, string phase)
    {
        shard.BreakPoint = point;
        shard.BrokenAt = at;
        shard.AwayFromBlock = away == Vector2.zero ? shard.Outward : away;
        Report(phase, point, at, -shard.Outward, kind: EffectEventKind.Clash, height: point.z);
    }

    /// <summary>到中心的晶片同拍压碎，并一次记下抵达数量。只扫过的晶片能伤人。</summary>
    private void Crush()
    {
        int arrived = 0;
        foreach (Shard shard in shards)
        {
            if (shard.BrokenAt >= 0f) continue;
            shard.BreakPoint = centre;
            shard.BrokenAt = CrushTime;
            arrived++;
        }
        if (arrived > 0)
            Report("合晶压碎", centre, CrushTime, forward, kind: EffectEventKind.Active, strength: arrived);
        if (hit.Count == 0)
            Report("合晶落空", centre, CrushTime, forward);
    }

    /// <summary>触脚登记一次普通混沌受击，画面读实际触点，伤害事件读正式回执。</summary>
    /// <param name="target">被贴中的人物编号。</param>
    /// <param name="touch">实际触脚资料。</param>
    /// <param name="at">晶片碰到脚的时刻。</param>
    private void Queue(long target, Touch touch, float at)
    {
        if (targets?.CanAffect(target) == false) return;
        Vector3 point = touch.Point;
        Vector2 direction = -touch.Piece.Outward;
        if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world) return;
                bool wounded = result.HealthLost > 0;
                if (wounded) ReportResult(SpellResultKind.Damage, point, direction, target, result.HealthLost, height: point.z);
                bool shielded = result.ShieldAbsorbed > 0f;
                Report(wounded ? "合晶混沌伤" : shielded ? "合晶护盾吸收" : "合晶触而未伤", point,
                    (float)(Map.getCurWorldTime() - started), direction, target, result.HealthLost, result.ShieldAbsorbed,
                    wounded ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
                    strength: wounded ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            })) return;

        hit.Add(target);
        targets?.Mark(target);
        pending++;
        drawing.AddCrack(touch.Piece, point, touch.Offset, at);
        Report("合晶触脚", point, at, direction, target, kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>用脚点参与已有扫掠，缝边只按晶片本身的宽度计算。</summary>
    /// <param name="point">带高度的脚位。</param>
    internal static AbilityCapsule PointAt(Vector3 point) => new(0, point, point, 0f, null);

    /// <summary>用原版实际世界坐标找到地块。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="point">要核对的位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>地面、覆盖层、建筑和任务边界共同决定晶片能否通过。</summary>
    /// <param name="tile">当前被检查的地块。</param>
    /// <param name="order">正式施放的世界范围。</param>
    private static bool IsOpen(WorldTile tile, in ActiveAbilityTarget order) =>
        tile?.Type is { ground: true, liquid: false, block: false, wall: false, mountains: false } &&
        tile.top_type?.wall != true && tile.building?.isAlive() != true &&
        order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>落点必须仍在本次允许作用的开放地面上。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="point">想要压碎的中心。</param>
    /// <param name="order">正式施放的世界范围。</param>
    internal static bool CanForm(MapBox map, Vector2 point, in ActiveAbilityTarget order) =>
        map != null && order.WorldScope?.IsValid() != false && IsOpen(TileAt(map, point), order);

    /// <summary>中途退出时留下记录，由共用入口回收绘制。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Report("合晶中止", centre, time, forward, kind: EffectEventKind.Interrupted);
    }
}
