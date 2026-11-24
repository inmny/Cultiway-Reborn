using System;
using System.Collections.Generic;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV3.Visuals;
using Cultiway.Core.Visuals;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>真实地块接触提交世界操作或触发构造分支后的事实。</summary>
public readonly struct ConstructedWorldContact
{
    /// <summary>施放、原来源及当前归属。原版环境落地没有人物或构造实例，这三项为零。</summary>
    public readonly long CastId, SourceId, OwnerId;

    /// <summary>构造与实际操作编号；只触发接触分支时没有世界操作编号。</summary>
    public readonly string AbilityId, Action;

    /// <summary>实际部位及地块坐标。原版环境落地没有部位，编号为负一。</summary>
    public readonly int Node, X, Y;

    /// <summary>实际接触点与从作用面指向地块的方向；初始重叠可没有明确方向。</summary>
    [JsonIgnore] public readonly Vector3 Position, Normal;

    /// <summary>导出时只写坐标，不展开 Unity 向量计算属性。</summary>
    [JsonProperty(nameof(Position))] private float[] PositionCoordinates => new[] { Position.x, Position.y, Position.z };

    /// <summary>导出实际方向的三个分量。</summary>
    [JsonProperty(nameof(Normal))] private float[] NormalCoordinates => new[] { Normal.x, Normal.y, Normal.z };

    /// <summary>实际共同世界时点。</summary>
    public readonly double WorldTime;

    /// <summary>施放年龄。</summary>
    public readonly float Age;

    /// <summary>实际世界结果，失败尝试也记录，不能用显示代替成功。</summary>
    public readonly SkillEffectResult Result;

    /// <summary>是否只触发了地块接触分支。此时 Result 不计作世界操作成功。</summary>
    public bool TriggerOnly => Action == null;

    /// <summary>本地块已尝试操作次数；单纯触发分支时为零。</summary>
    public readonly int Attempts;

    /// <summary>本次真正交给永久结果的生成体积及其原支付份额，失败为零。</summary>
    public readonly double MaterialVolume, MaterialResource;

    /// <summary>只在主线程已经提交后创建。</summary>
    /// <param name="runningId">施放编号。</param><param name="source">原来源。</param><param name="owner">当前归属。</param>
    /// <param name="ability">构造编号。</param><param name="action">实际操作。</param><param name="node">实际部位。</param>
    /// <param name="x">地块横坐标。</param><param name="y">地块纵坐标。</param><param name="time">世界时间。</param>
    /// <param name="age">施放年龄。</param><param name="result">实际结果。</param><param name="attempts">已尝试次数。</param>
    /// <param name="materialVolume">真正交出的体积。</param><param name="materialResource">随材料退出的支付份额。</param>
    /// <param name="position">真实接触点。</param><param name="normal">真实接触方向。</param>
    internal ConstructedWorldContact(long runningId, long source, long owner, string ability, string action,
        int node, int x, int y, Vector3 position, Vector3 normal, double time, float age, SkillEffectResult result,
        int attempts, double materialVolume = 0, double materialResource = 0)
    {
        CastId = runningId;
        SourceId = source;
        OwnerId = owner;
        AbilityId = ability;
        Action = action;
        Node = node;
        X = x;
        Y = y;
        Position = position;
        Normal = normal;
        WorldTime = time;
        Age = age;
        Result = result;
        Attempts = attempts;
        MaterialVolume = materialVolume;
        MaterialResource = materialResource;
    }
}

/// <summary>世界操作与人物、交锋共用首次接触时间，不另设按画面更新的法术时钟。</summary>
public sealed partial class ConstructedAbilityService
{
    /// <summary>预估的剩余地块查询预算；负一表示正式运行，不限制正式结果。</summary>
    private int worldQueryBudget = -1;

    /// <summary>已经提交的实际世界接触，包括原版环境直接确认的落地。</summary>
    public static event Action<ConstructedWorldContact> WorldContactConfirmed;

    /// <summary>在原版已确认环境落地时提交共用世界结果，保持原版的落地时点。</summary>
    /// <param name="tile">原版回调给出的实际落点。</param>
    /// <param name="ability">环境入口的稳定编号。</param>
    /// <param name="action">该入口绑定的实际地块操作。</param>
    internal static void ConfirmEnvironmentContact(WorldTile tile, string ability, ConstructionWorldAction action)
    {
        if (tile == null) return;
        double time = World.world.getCurWorldTime();
        SkillEffectResult result = SkillEffectResult.None;
        if (action.CanApply(tile) &&
            !TryCommitWorldAction(action, new ConstructionWorldContext(tile, 0, ability, 0f, time), out result)) return;

        WorldContactConfirmed?.Invoke(new ConstructedWorldContact(0, 0, 0, ability, action.Id,
            -1, tile.pos.x, tile.pos.y, tile.posV3, Vector3.zero, time, 0f, result, 1));
    }

    /// <summary>本部位一项操作的独立目标数量及总次数，不与人物接触混用编号。</summary>
    private sealed class WorldContactTotals
    {
        /// <summary>已经接受的不同地块及总尝试次数。</summary>
        internal int Tiles, Attempts;

        /// <summary>大范围一次性操作的已尝试地块，每一位对应一个地块。</summary>
        private uint[] tried;

        /// <summary>标记已经确认的尝试，返回该格是否首次尝试。</summary>
        /// <param name="tile">按行排列的地块编号。</param>
        internal bool MarkTried(int tile)
        {
            tried ??= new uint[(MapBox.width * MapBox.height + 31) >> 5];
            int word = tile >> 5;
            uint bit = 1u << (tile & 31);
            bool first = (tried[word] & bit) == 0;
            tried[word] |= bit;
            return first;
        }

        /// <summary>单格查找与顺序扫描共享同一份尝试记录。</summary>
        /// <param name="tile">按行排列的地块编号。</param>
        internal bool HasTried(int tile) => tried != null && (tried[tile >> 5] & (1u << (tile & 31))) != 0;

        /// <summary>跳过已尝试的地块，同时保留所有还可能受作用的地块。</summary>
        /// <param name="tile">本次搜索起点。</param><param name="end">当前行范围外的第一个编号。</param>
        internal int NextUntried(int tile, int end)
        {
            if (tried == null) return tile;
            int word = tile >> 5;
            uint available = ~tried[word] & (uint.MaxValue << (tile & 31));
            while (available == 0)
            {
                if ((++word << 5) >= end) return end;
                available = ~tried[word];
            }
            tile = word << 5;
            while ((available & 1) == 0) { available >>= 1; tile++; }
            return tile;
        }
    }

    /// <summary>小范围保留原有分块查询，大范围单次作用跳过已确认的格子。</summary>
    /// <param name="running">当前施放。</param><param name="rule">实际世界操作。</param>
    private static bool UsesOrderedWorldContacts(RunningCast running, CompiledConstructionWorldEffect rule) =>
        running.TerrainOnlyProcess && rule.Contact.Mode == ConstructionContactMode.Once && rule.MaximumTiles >= 1024;

    /// <summary>在同一时点复用静止的普通地面作用面。其他参与者和地表起伏仍走共同预测。</summary>
    private bool CanReuseStationaryWorldPath(in ShapeMotion shape)
    {
        RunningCast running = shape.Running;
        if (!shape.Continuous || shape.To.Node != 0 || shape.To.Until != 1f ||
            GroundProvider != null || terrain != null || actors.Count != 0 ||
            casts.Count != 1 || active.Count != 1 || active[0] != running ||
            !running.TerrainOnlyProcess || running.Replaced || running.TrackTarget != null ||
            !running.Cast.IsCurrent(shape.From) || !running.Cast.IsCurrent(shape.To) ||
            running.Cast.ContactSweepForce(0) > 0f || running.Cast.Plan.HasWorldContactEvents) return false;

        CompiledForm form = running.Cast.Plan.Nodes[0];
        if (!form.KeepRestPose || form.Growth.x >= 0f || form.Gather != null || form.ReleaseAt >= 0f ||
            form.Spin.sqrMagnitude != 0f || form.Changes.Length != 0 || form.Fracture != null ||
            form.Flow != null || form.Recovery != null || form.Residue != null ||
            form.Conduction != null || form.EventOperations.Length != 0 || form.Resource.Contacts.Length != 1) return false;

        var rules = running.Cast.Impact(0).WorldEffects;
        if (rules.Count != 1 || !rules[0].TileCentreOnly || rules[0].MaterialVolume != 0 ||
            !UsesOrderedWorldContacts(running, rules[0])) return false;

        AbilityCapsule from = shape.From, to = shape.To;
        return from.Prism == null && to.Prism == null &&
               from.A.Equals(to.A) && from.B.Equals(to.B) && from.Radius == to.Radius &&
               from.HalfExtents.Equals(to.HalfExtents) &&
               (!from.SweepPose.HasValue || !to.SweepPose.HasValue ||
                from.SweepPose.Value.Rotation.Equals(to.SweepPose.Value.Rotation));
    }

    /// <summary>仍在当前地图查询最早的格子；只复用形状，不复用任何地块的适用结果。</summary>
    private ContactChoice? FindStationaryWorldContact(in ShapeMotion path, float step)
    {
        using var observation = FrameWorkTrace.Measure("combat", "find.world.stationary");
        ContactChoice? first = null;
        FindWorldContacts(path, step, contact =>
        {
            if (contact.Fraction == 0f) first = contact;
        });
        return first;
    }

    /// <summary>真实地块表面薄箱，不把模型高空投影当作地面接触。</summary>
    /// <param name="tile">实际地块。</param><param name="centreOnly">是否只采样地块中心。</param>
    private AbilityCapsule WorldTileShape(WorldTile tile, bool centreOnly = false)
    {
        float x = tile.pos.x + .5f, y = tile.pos.y + .5f;
        var point = new Vector3(x, y, terrain?.Sample(x, y) ?? 0f);
        return new AbilityCapsule(-1, point, point, 0, "physical",
            halfExtents: new Vector3(centreOnly ? 0f : .5f, centreOnly ? 0f : .5f, .015f));
    }

    /// <summary>只在真正声明世界操作的作用面附近找地块，频率与几何都使用共同预测段。</summary>
    /// <param name="shape">实际前后作用面。</param><param name="step">共同预测世界步长。</param>
    /// <param name="include">与其他接触一起选择最早结果。</param>
    /// <param name="bodyStage">指定身体作用，负一沿用当前实例。</param>
    /// <param name="oldScope">原作用只接受边界前的真实路径。</param>
    /// <param name="endpointOnly">新作用只接受边界处接触。</param>
    /// <param name="queue">正式模拟批量检查时的入口，单块预览直接确认。</param>
    private void FindWorldContacts(in ShapeMotion shape, float step, Action<ContactChoice> include,
        int bodyStage = -1, bool oldScope = false, bool endpointOnly = false,
        Action<ContactSweep, ContactSweepTarget> queue = null)
    {
        RunningCast running = shape.Running;
        if (running.Cast.Role(shape.To.Node) == ConstructionContactRole.Decoration) return;
        int stage = bodyStage < 0 ? running.Cast.BodyStage : bodyStage;
        if (!running.Cast.ContactInterval(shape.To.Node, stage, out float from, out float until) ||
            !TouchPath(shape, step, out float touchFrom)) return;
        from = Mathf.Max(from, touchFrom);
        float exclusive = oldScope ? 1f : float.PositiveInfinity;
        IReadOnlyList<CompiledConstructionWorldEffect> effects = running.Cast.ImpactAtStage(shape.To.Node, stage).WorldEffects;
        float ready = running.Cast.WorldContactReadyAt(shape.To.Node, shape.To.Shape);
        bool signal = ready <= running.Cast.Age;
        if (effects.Count == 0 && !signal) return;
        Vector3 min = shape.Bounds.min, max = shape.Bounds.max;
        // 只有地块中心可接触时，不枚举仅与外边沿相接的邻格。预估仍沿用原有预算和枚举顺序。
        bool centres = !signal && worldQueryBudget < 0 && effects.Count == 1 && effects[0].TileCentreOnly;
        int left = Mathf.Max(0, centres ? Mathf.CeilToInt(min.x - .5f) : Mathf.FloorToInt(min.x));
        int bottom = Mathf.Max(0, centres ? Mathf.CeilToInt(min.y - .5f) : Mathf.FloorToInt(min.y));
        int right = Mathf.Min(MapBox.width - 1, Mathf.FloorToInt(max.x - (centres ? .5f : 0f)));
        int top = Mathf.Min(MapBox.height - 1, Mathf.FloorToInt(max.y - (centres ? .5f : 0f)));
        bool orderedOnce = centres && shape.To.Node >= 0 &&
                           UsesOrderedWorldContacts(running, effects[0]) && !running.Cast.IsRay(shape.To.Node);
        WorldContactTotals orderedTotals = null;
        if (orderedOnce)
        {
            int node = shape.To.Node;
            running.WorldTotals.TryGetValue((node, -1, 0, running.Owner(node).Id, running.Cast.Reflections(node)),
                out orderedTotals);
            var rule = effects[0];
            // 一次性规则用完容量后，没有任何地块能再次进入候选。
            if (orderedTotals?.Tiles >= rule.MaximumTiles ||
                rule.Contact.MaximumTotal > 0 && orderedTotals?.Attempts >= rule.Contact.MaximumTotal) return;
        }

        for (int y = bottom; y <= top; y++)
        for (int x = left; x <= right; x++)
        {
            int row = y * MapBox.width;
            if (orderedTotals != null)
            {
                x = orderedTotals.NextUntried(row + x, row + right + 1) - row;
                if (x > right) break;
            }
            WorldTile tile = World.world.GetTileSimple(x, y);
            if (signal)
            {
                float earliest = !shape.Continuous || endpointOnly ? 1f :
                    Mathf.Max(from, ready > running.Cast.Age - step ?
                        Mathf.Clamp01((ready - (running.Cast.Age - step)) / step) : 0f);
                AbilityCapsule surface = WorldTileShape(tile);
                if (shape.To.Node < 0 && running.Cast.Plan.Body.Part.IsJoint)
                {
                    BodySurfacePose end = running.Cast.BodyPose.Value.Joint.Contact;
                    BodySurfacePose start = BodySurfacePose.Lerp(running.BeforeJoint.Contact, end, earliest);
                    if (BodySurfacePose.Find(start, end, surface, surface, "surface", out float at, out var anchor, out var normal))
                    {
                        float fraction = Mathf.Lerp(earliest, 1f, at);
                        if (fraction <= until && fraction < exclusive)
                            include(new ContactChoice(shape, default, null, fraction,
                                anchor.Point(BodySurfacePose.Lerp(start, end, at)), -normal, step, tile: tile, worldEffect: -1));
                    }
                }
                else Submit(new ContactSweep(Slice(shape.From, shape.To, earliest), shape.To, surface, surface,
                        earliest, until, exclusive), new ContactSweepTarget(shape, tile: tile, worldEffect: -1));
            }
            for (int effect = 0; effect < effects.Count; effect++)
            {
                if (worldQueryBudget == 0) return;
                if (worldQueryBudget > 0) worldQueryBudget--;
                CompiledConstructionWorldEffect rule = effects[effect];
                if (!centres && rule.TileCentreOnly &&
                    (x + .5f < min.x || x + .5f > max.x || y + .5f < min.y || y + .5f > max.y)) continue;
                // 真实地块不适用时无需读取接触记忆，也不采样地表。
                if (!rule.Action.CanApply(tile)) continue;
                float earliest = orderedOnce ? from :
                    Mathf.Max(from, WorldContactFraction(running, shape.To.Node, effect, row + x, rule, step, stage, from));
                if (earliest > 1 || earliest > until || !WorldOperationAllowed(running, shape.To.Node, shape.To.Shape, rule, tile)) continue;
                AbilityCapsule surface = WorldTileShape(tile, rule.TileCentreOnly);
                bool pulse = rule.Contact.Mode == ConstructionContactMode.Pulse;
                // 外部跟随在本步采集时已跳到真实目标，前后形状相同。周期可在步内到点，不扫过转移空隙。
                bool endpoint = endpointOnly || !shape.Continuous && !(pulse && running.TrackTarget != null);
                if (pulse && endpoint && earliest < 1f - .000001f) continue;
                if (endpoint) earliest = 1;
                AbilityCapsule start = Slice(shape.From, shape.To, earliest);
                var sweep = new ContactSweep(start, pulse ? start : shape.To, surface, surface, earliest, until, exclusive);
                var target = new ContactSweepTarget(shape, tile: tile, worldEffect: effect);
                if (!orderedOnce)
                {
                    Submit(sweep, target);
                    continue;
                }
                if (sweep.Find() is not { } hit || hit.Time > shape.To.Until ||
                    !running.Cast.CanSweepAt(shape.To.Node, hit.Time)) continue;
                include(target.Resolve(hit, step));
                // 同一形体按纵格、横格排序。在最早允许时点命中后，后面的格子无法抢先。
                if (hit.Time == earliest) return;
            }
        }

        void Submit(ContactSweep sweep, ContactSweepTarget target)
        {
            if (queue != null) queue(sweep, target);
            else if (sweep.Find() is { } hit) include(target.Resolve(hit, step));
        }
    }

    /// <summary>世界接触单独记忆地块和操作，分件形状仍去重到同一部位。</summary>
    /// <param name="running">当前施放。</param><param name="node">实际部位。</param>
    /// <param name="effect">该作用面的操作序号。</param><param name="tile">稳定地块编号。</param>
    /// <param name="rule">实际频率和容量。</param><param name="step">共同预测步长。</param>
    /// <param name="bodyStage">预测中需要确认的身体作用实例。</param>
    /// <param name="earliest">作用窗口内最早允许的路径进度。</param>
    private float WorldContactFraction(RunningCast running, int node, int effect, int tile,
        CompiledConstructionWorldEffect rule, float step, int bodyStage, float earliest)
    {
        long owner = running.Owner(node).Id;
        int reflection = running.Cast.Reflections(node);
        int stage = node < 0 ? bodyStage : -1;
        var key = (node, stage, effect, owner, reflection);
        running.WorldTotals.TryGetValue(key, out WorldContactTotals totals);
        if (rule.Contact.MaximumTotal > 0 && totals?.Attempts >= rule.Contact.MaximumTotal)
            return float.PositiveInfinity;
        if (rule.Contact.Mode == ConstructionContactMode.Once && totals?.HasTried(tile) == true)
            return float.PositiveInfinity;
        running.WorldHits.TryGetValue((node, stage, effect, tile, owner, reflection), out ContactMemory memory);
        if (memory == null && totals?.Tiles >= rule.MaximumTiles) return float.PositiveInfinity;
        if (rule.Contact.MaximumPerTarget > 0 && memory?.Count >= rule.Contact.MaximumPerTarget) return float.PositiveInfinity;
        if (rule.Contact.Mode == ConstructionContactMode.Pulse)
            return PulseFraction(rule.Contact, memory, running.Cast.Age - step, step, earliest);
        if (memory == null) return 0;
        return rule.Contact.Mode switch
        {
            ConstructionContactMode.Once => float.PositiveInfinity,
            ConstructionContactMode.Interval => Mathf.Max(0,
                (memory.Age + rule.Contact.Interval - (running.Cast.Age - step)) / step),
            ConstructionContactMode.Reentry => WorldReentryFraction(running, node, effect, tile, memory, bodyStage),
            _ => throw new InvalidOperationException("已编译世界接触规则无效")
        };
    }

    /// <summary>同段内离开又进入也合并全部分件区间，不依赖画面帧数。</summary>
    /// <param name="running">实际施放。</param><param name="node">实际部位。</param>
    /// <param name="effect">当前世界原理索引。</param><param name="tile">稳定地块编号。</param>
    /// <param name="memory">此地块接触记忆。</param>
    /// <param name="bodyStage">预测中需要确认的身体作用实例。</param>
    private float WorldReentryFraction(RunningCast running, int node, int effect, int tile, ContactMemory memory, int bodyStage)
    {
        if (!memory.Touching) return 0;
        if (memory.Evaluation != contactEvaluation)
        {
            AbilityCapsule surface =
                WorldTileShape(World.world.GetTileSimple(tile % MapBox.width, tile / MapBox.width),
                    running.Cast.ImpactAtStage(node, bodyStage).WorldEffects[effect].TileCentreOnly);
            memory.Fraction = NextReentry(running, default, surface, surface, node, bodyStage);
            memory.Evaluation = contactEvaluation;
        }

        return memory.Fraction;
    }

    /// <summary>在共同起点检查真实离开，不能将下一帧当作重新进入。</summary>
    /// <param name="running">实际施放。</param>
    private void RefreshWorldReentry(RunningCast running)
    {
        if (!running.Cast.Plan.HasWorldReentry) return;
        foreach (var pair in running.WorldHits)
        {
            var key = pair.Key;
            // 原阶段可能声明另一组原理；旧记忆不能拿新阶段的操作索引访问或重复生效。
            if (key.Node < 0 && key.Stage != running.Cast.BodyStage) continue;
            ContactMemory memory = pair.Value;
            if (!memory.Touching || running.Cast.Impact(key.Node).WorldEffects[key.Effect].Contact.Mode !=
                ConstructionContactMode.Reentry) continue;
            memory.Touching = false;
            WorldTile tile = World.world.GetTileSimple(key.Tile % MapBox.width, key.Tile / MapBox.width);
            AbilityCapsule surface =
                WorldTileShape(tile, running.Cast.Impact(key.Node).WorldEffects[key.Effect].TileCentreOnly);
            foreach (AbilityCapsule shape in running.Before)
                if (shape.Node == key.Node &&
                    AbilityPairSweep.Find(shape, shape, surface, surface, out _, out _, out _))
                {
                    memory.Touching = true;
                    break;
                }
        }
    }

    /// <summary>只在回到首次接触时点后修改原版世界，失败尝试也遵守真实频率。</summary>
    /// <param name="hit">与其他作用共同排序的接触。</param>
    private static void ResolveWorldContact(in ContactChoice hit)
    {
        RunningCast running = hit.Left.Running;
        int node = hit.Left.To.Node, effect = hit.WorldEffect;
        if (effect < 0)
        {
            long triggerOwner = running.Owner(node).Id;
            if (running.Cast.ConfirmWorldContact(node, hit.Left.To.Shape, hit.Point))
            {
                if (node >= 0) SpatialCombatFeedback.Sound(Combat.CombatContactFeedback.SoundFor(running.Cast.Matter(node)), hit.Point);
                WorldContactConfirmed?.Invoke(new ConstructedWorldContact(running.Id, running.SourceId, triggerOwner,
                    running.Cast.Plan.Id, null, node, hit.Tile.pos.x, hit.Tile.pos.y, hit.Point, hit.Normal,
                    LogicTime, running.Cast.Age, SkillEffectResult.None, 0));
            }
            return;
        }
        CompiledConstructionWorldEffect rule = running.Cast.Impact(node).WorldEffects[effect];
        if (!rule.Action.CanApply(hit.Tile) || !WorldOperationAllowed(running, node, hit.Left.To.Shape, rule, hit.Tile)) return;
        long owner = running.Owner(node).Id;
        int attempts = RecordWorldAttempt(running, node, effect, hit.Tile);
        if (!TryCommitWorldAction(rule.Action,
                new ConstructionWorldContext(hit.Tile, owner, running.Cast.Plan.Id, rule.Duration, LogicTime,
                    rule.ProcessTime),
                out SkillEffectResult result)) return;
        double materialVolume = 0, materialResource = 0;
        if (result.Changed)
            materialVolume = running.Cast.UseWorldMaterial(node, hit.Left.To.Shape, rule.MaterialVolume,
                hit.Point, out materialResource);
        if (rule.MaterialVolume == 0) running.Cast.ConfirmWorldEffect(node, result.Changed);
        running.Cast.RecordActionContact(node, hit.Point, AbilityActionContactKind.World);
        if (result.Changed)
        {
            running.WorldChanges++;
            ShowTimeWear(hit.Tile, result, LogicTime);
            if (!AddWorldUtilityVisual(running, node, hit.Tile, result.Flags, LogicTime) &&
                (node < 0 || !UtilityConstructionMigration.HasTerrainPulse(running.Cast.Plan.Id) ||
                !AddTerrainChange(running, node, hit.Tile, result.Flags, LogicTime)))
                ShowWorldChange(result.Flags, hit.Tile.posV3);
        }
        WorldContactConfirmed?.Invoke(new ConstructedWorldContact(running.Id, running.SourceId, owner,
            running.Cast.Plan.Id, rule.Action.Id, node, hit.Tile.pos.x, hit.Tile.pos.y, hit.Point, hit.Normal,
            LogicTime, running.Cast.Age, result, attempts, materialVolume, materialResource));
    }

    /// <summary>共用实际地块提交。只有地表确实改变才更新共同地形，旧世界结束时不再交付结果。</summary>
    /// <param name="action">已经确认适用的实际地块操作。</param>
    /// <param name="context">本次原落点、来源与结算时点。</param>
    /// <param name="result">实际完成的变化。</param>
    private static bool TryCommitWorldAction(ConstructionWorldAction action, in ConstructionWorldContext context,
        out SkillEffectResult result)
    {
        long generation = worldGeneration;
        WorldTile tile = context.Tile;
        TileType previousMain = tile.main_type;
        TopTileType previousTop = tile.top_type;
        int previousHeight = tile.Height;
        result = action.Apply(context);
        if (generation != worldGeneration) return false;
        if (previousMain != tile.main_type || previousTop != tile.top_type || previousHeight != tile.Height)
            simulation.RefreshTerrainAt(tile);
        return true;
    }

    /// <summary>从实际改变的地块取材质和位置；纯触发与空结果不出粒子。</summary>
    /// <param name="flags">已提交结果的变化类别。</param><param name="position">变化地块的世界位置。</param>
    private static void ShowWorldChange(SkillEffectOutcomeFlags flags, Vector3 position)
    {
        var profile = flags switch
        {
            _ when (flags & SkillEffectOutcomeFlags.WaterFilled) != 0 => SkillWorldVisualProfiles.FillWater,
            _ when (flags & SkillEffectOutcomeFlags.WaterDrained) != 0 => SkillWorldVisualProfiles.DrainWater,
            _ when (flags & SkillEffectOutcomeFlags.TerrainRaised) != 0 => SkillWorldVisualProfiles.RaiseTerrain,
            _ when (flags & SkillEffectOutcomeFlags.TerrainLowered) != 0 => SkillWorldVisualProfiles.LowerTerrain,
            _ when (flags & SkillEffectOutcomeFlags.FloraCreated) != 0 => SkillWorldVisualProfiles.NatureGrowthField,
            _ when (flags & SkillEffectOutcomeFlags.CropFertilized) != 0 => SkillWorldVisualProfiles.Fertilize,
            _ => null,
        };
        if (profile != null) SkillWorldVisualRuntime.ShowLocal(profile, position);
    }

    /// <summary>预估与正式提交共用同一接触次数、间隔和不同地块预算，不在这里改变世界。</summary>
    /// <param name="running">实际或独立预估施放。</param><param name="node">部位。</param>
    /// <param name="effect">操作序号。</param><param name="target">真实地块。</param>
    private static int RecordWorldAttempt(RunningCast running, int node, int effect, WorldTile target)
    {
        long owner = running.Owner(node).Id;
        int reflection = running.Cast.Reflections(node);
        int tile = target.pos.x + target.pos.y * MapBox.width;
        int stage = node < 0 ? running.Cast.BodyStage : -1;
        var totalKey = (node, stage, effect, owner, reflection);
        if (!running.WorldTotals.TryGetValue(totalKey, out WorldContactTotals totals))
            running.WorldTotals.Add(totalKey, totals = new WorldContactTotals());
        if (node >= 0 && running.Cast.Impact(node).WorldEffects.Count == 1 &&
            running.Cast.Impact(node).WorldEffects[effect] is { TileCentreOnly: true } rule &&
            UsesOrderedWorldContacts(running, rule))
        {
            // 一次性作用只需知道这格是否尝试过。预估和正式查询都能读这份记录。
            if (totals.MarkTried(tile)) totals.Tiles++;
            totals.Attempts++;
            return 1;
        }

        var key = (node, stage, effect, tile, owner, reflection);
        if (!running.WorldHits.TryGetValue(key, out ContactMemory memory))
            running.WorldHits.Add(key, memory = new ContactMemory());
        if (memory.Count == 0) totals.Tiles++;
        totals.Attempts++;
        memory.Count++;
        memory.Age = running.Cast.Age;
        memory.Touching = true;
        return memory.Count;
    }

    /// <summary>查询和实际提交均检查当前任务，前一个结果可能已经改变城市或保护条件。</summary>
    /// <param name="running">本次施放。</param><param name="node">真实部位。</param><param name="shape">真实接触形状。</param>
    /// <param name="rule">实际原理。</param>
    /// <param name="tile">当前地块。</param>
    private static bool WorldOperationAllowed(RunningCast running, int node, int shape, CompiledConstructionWorldEffect rule, WorldTile tile)
        => running.Cast.CanUseWorldMaterial(node, shape, rule.MaterialVolume) &&
           (running.WorldScope == null ? !rule.RequireScope :
               running.WorldScope.IsValid() && running.WorldScope.Allows(rule.Action.Id, tile));
}
