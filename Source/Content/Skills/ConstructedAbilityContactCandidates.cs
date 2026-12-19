using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>把几何检查交给工作池，按发现顺序交回主线程确认人物、地块与来源。</summary>
public sealed partial class ConstructedAbilityService
{
    /// <summary>每块最多保留的几何输入数，避免密集范围积存整段候选。</summary>
    private const int ContactSweepBlock = 128;

    /// <summary>工作池只读取这里的世界形状和时段。</summary>
    private readonly List<ContactSweep> contactSweeps = new();

    /// <summary>与形状一一对应，只由主线程读取的实际游戏对象和交锋规则。</summary>
    private readonly List<ContactSweepTarget> contactSweepTargets = new();

    /// <summary>每个输入独占一个结果位置。没有接触时为空。</summary>
    private readonly ContactSweepHit?[] contactSweepHits = new ContactSweepHit?[ContactSweepBlock];

    /// <summary>只为本世界本批分组。特殊回调与跨批依赖在原先的确认点同步。</summary>
    private readonly InteractionGroups sweepGroups = new();

    private void PrepareSweepGroups(int count)
    {
        sweepGroups.Begin(count);
        for (int i = 0; i < count; i++) contactSweepTargets[i].Connect(sweepGroups, i);
        sweepGroups.Seal(count);
        FrameWorkTrace.Count("island.blocks");
        FrameWorkTrace.Count("island.groups", sweepGroups.Count);
        if (sweepGroups.Count > 1) FrameWorkTrace.Count("island.separate", count);
        if (VerifyPredictions)
        {
            int seen = 0;
            for (int g = 0; g < sweepGroups.Count; g++)
            for (int i = sweepGroups.First(g); i >= 0; i = sweepGroups.Next(i)) seen++;
            if (seen != count) throw new InvalidOperationException("接触任务分组不完整");
        }
    }

    /// <summary>主线程准备每个查询的缓存槽，工作池不解引用正在施放的人物。</summary>
    private readonly StrikeForecast[] forecasts = new StrikeForecast[ContactSweepBlock];
    private readonly bool[] reused = new bool[ContactSweepBlock];
    /// <summary>只有确定具备确认资格的普通候选才可以缩短本组后面的求交上界。</summary>
    private readonly bool[] boundsNext = new bool[ContactSweepBlock];
    private readonly float[] searchedUntil = new float[ContactSweepBlock];

    /// <summary>各组独立算到本段末端，原有顺序仅在汇总时使用。</summary>
    private void SolveGroup(int group)
    {
        for (int i = sweepGroups.First(group); i >= 0; i = sweepGroups.Next(i))
        {
            float horizon = timeline.Fraction(group);
            searchedUntil[i] = horizon;
            var cache = forecasts[i];
            var path = contactSweeps[i];
            reused[i] = cache != null && cache.Path.SameGeometry(path);
            if (reused[i]) contactSweepHits[i] = cache.Hit;
            else
            {
                contactSweepHits[i] = path.Find(horizon);
                // 截短的未命中不能作为长区间复用。
                if (cache != null && horizon == 1f)
                {
                    cache.Path = path;
                    cache.Hit = contactSweepHits[i];
                }
            }
            if (contactSweepHits[i] is { } found)
            {
                if (found.Time > horizon) contactSweepHits[i] = null;
                else if (boundsNext[i]) timeline.Limit(group, found.Time);
            }
        }
    }

    /// <summary>计算已准备的块，再按原顺序生成候选。小块不派发工作线程。</summary>
    /// <param name="step">本段预测的共同世界秒数。</param>
    /// <param name="first">已确认可参与比较的最早普通候选。</param>
    /// <param name="include">主线程统一接收候选的入口。</param>
    private void CollectContactSweeps(float step, ref ContactChoice? first, Action<ContactChoice> include)
    {
        int count = contactSweeps.Count;
        if (count == 0) return;
        FrameWorkTrace.Count("contact.sweeps", count);
        // 满块也可能横跨多个战场。只有确实连为大团时才按几何工作量拆分。
        bool grouped = count >= 2;
        if (grouped)
        {
            PrepareSweepGroups(count);
            grouped = sweepGroups.Count > 1 && sweepGroups.Largest <= count * 3 / 4;
        }
        float until = first?.Fraction ?? 1f;
        int work = 0;
        if (count >= 8)
            for (int i = 0; i < count; i++) work += contactSweeps[i].Cost;
        bool parallel = work >= 512 || count == ContactSweepBlock;
        if (grouped)
        {
            if (parallel) FrameWorkTrace.Count("contact.parallel", count);
            for (int i = 0; i < count; i++)
            {
                forecasts[i] = contactSweeps[i].Simple ? contactSweepTargets[i].Forecast() : null;
                boundsNext[i] = contactSweepTargets[i].CanLimitTime();
            }
            timeline.Begin(SimulationTime.WorldKey, predictionStart, predictionSeconds, sweepGroups.Count);
            AbilityBatch.RunIndependent(sweepGroups.Count, parallel ? work : 0, SolveGroup);
            if (FrameWorkTrace.WorkCounted != null)
            {
                double firstTime = timeline.Until(0);
                for (int group = 1; group < timeline.Count; group++) firstTime = Math.Min(firstTime, timeline.Until(group));
                int independent = 0;
                for (int group = 0; group < timeline.Count; group++)
                    if (timeline.Until(group) > firstTime) independent++;
                FrameWorkTrace.Count("front.ahead", independent);
            }
            if (FrameWorkTrace.FrontPredicted is { } observe)
            {
                for (int group = 0; group < timeline.Count; group++)
                {
                    int start = sweepGroups.First(group);
                    Bounds extent = contactSweeps[start].Bounds();
                    int tasks = 1;
                    for (int i = sweepGroups.Next(start); i >= 0; i = sweepGroups.Next(i))
                    {
                        extent.Encapsulate(contactSweeps[i].Bounds());
                        tasks++;
                    }
                    observe(predictionStart, timeline.Until(group), extent, tasks);
                }
            }
            int retained = 0;
            for (int i = 0; i < count; i++)
            {
                forecasts[i] = null;
                if (reused[i]) retained++;
            }
            FrameWorkTrace.Count("island.retained", retained);
        }
        else if (parallel)
        {
            // 不同区间各自独占输出，昂贵的模型检查不会拖住后续全批。
            FrameWorkTrace.Count("contact.parallel", count);
            AbilityBatch.RunIndependent(count, work, Evaluate);
        }
        for (int i = 0; i < count; i++)
        {
            float latest = first?.Fraction ?? 1f;
            ContactSweepHit? candidate = grouped || parallel ? contactSweepHits[i] : contactSweeps[i].Find(latest);
            // 先保留同刻候选。不同组只在汇总时受到已经确认的较早上界约束。
            if (grouped && candidate is { } found && found.Time > (parallel ? until : latest)) candidate = null;
            if (VerifyPredictions)
            {
                var serial = contactSweeps[i].Find(parallel ? until : latest, true);
                if (grouped && serial.HasValue && serial.Value.Time > searchedUntil[i]) serial = null;
                if (!System.Nullable.Equals(candidate, serial))
                    throw new System.InvalidOperationException("分组求交与顺序检查不一致");
                FrameWorkTrace.Count("verify.sweep");
            }
            if (candidate is { } hit) include(contactSweepTargets[i].Resolve(hit, step));
        }
        contactSweeps.Clear();
        contactSweepTargets.Clear();

        void Evaluate(int index) => contactSweepHits[index] = contactSweeps[index].Find(until);
    }

    /// <summary>滑动形状与接触时间窗口。所有内容在工作前取得。</summary>
    /// <param name="leftStart">左侧从可接触时刻开始的形状。</param>
    /// <param name="leftEnd">本步末端左侧形状。</param>
    /// <param name="rightStart">右侧从同一时刻开始的形状。</param>
    /// <param name="rightEnd">本步末端右侧形状。</param>
    /// <param name="from">可搜索的起点。</param>
    /// <param name="until">允许接触的末端。</param>
    /// <param name="exclusiveUntil">下一规则开始的时点，原规则不含该时点。</param>
    /// <param name="leftSpeed">左侧同一完整路径测得的速度上界。</param>
    /// <param name="rightSpeed">右侧同一完整路径测得的速度上界。</param>
    private readonly struct ContactSweep(AbilityCapsule leftStart, AbilityCapsule leftEnd,
        AbilityCapsule rightStart, AbilityCapsule rightEnd, float from, float until = 1f,
        float exclusiveUntil = float.PositiveInfinity, float leftSpeed = float.NaN, float rightSpeed = float.NaN)
    {
        /// <summary>旋转枢轴或网格由原求交重新采样，简单几何逐值比较，不用近似相等。</summary>
        internal Bounds Bounds()
        {
            var bounds = AbilityContactIndex.Swept(leftStart, leftEnd);
            bounds.Encapsulate(AbilityContactIndex.Swept(rightStart, rightEnd));
            return bounds;
        }
        internal bool Simple => Plain(leftStart) && Plain(leftEnd) && Plain(rightStart) && Plain(rightEnd);
        private static bool Plain(in AbilityCapsule shape) => shape.Prism == null && !shape.SweepPose.HasValue;
        private static bool Same(in AbilityCapsule a, in AbilityCapsule b) => a.A.Equals(b.A) && a.B.Equals(b.B) &&
            a.Radius == b.Radius && a.HalfExtents.Equals(b.HalfExtents);
        internal bool SameGeometry(in ContactSweep other) => other.Matches(leftStart, leftEnd, rightStart, rightEnd,
            from, until, exclusiveUntil, leftSpeed, rightSpeed);
        private bool Matches(in AbilityCapsule a, in AbilityCapsule b, in AbilityCapsule c, in AbilityCapsule d,
            float start, float end, float exclusive, float speedA, float speedB) =>
            from == start && until == end && exclusiveUntil == exclusive && leftSpeed.Equals(speedA) &&
            rightSpeed.Equals(speedB) && Same(leftStart, a) && Same(leftEnd, b) && Same(rightStart, c) && Same(rightEnd, d);

        internal int Cost => leftEnd.Prism != null || rightEnd.Prism != null ? 32 :
            leftEnd.IsBox || rightEnd.IsBox ? 8 : 2;

        /// <summary>只用已取得的几何数据查找一个接触。</summary>
        internal ContactSweepHit? Find(float latest = 1f, bool reference = false)
        {
            float end = latest < until ? latest : until;
            if (!AbilityPairSweep.FindMeasured(leftStart, leftEnd, rightStart, rightEnd, from, end, exclusiveUntil,
                    reference ? float.NaN : leftSpeed, reference ? float.NaN : rightSpeed, out float at, out Vector3 point, out Vector3 normal)) return null;
            float fraction = Mathf.Lerp(from, 1f, at);
            return fraction <= end && fraction < exclusiveUntil ? new ContactSweepHit(fraction, point, normal) : null;
        }
    }

    /// <summary>可以由工作池写入的接触点，不携带任何游戏对象。</summary>
    /// <param name="time">接触时点占本步的比例。</param>
    /// <param name="point">世界接触位置。</param>
    /// <param name="normal">接触面的朝向。</param>
    private readonly struct ContactSweepHit(float time, Vector3 point, Vector3 normal)
    {
        /// <summary>接触时点占本步的比例。</summary>
        internal readonly float Time = time;
        /// <summary>世界接触位置。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>接触面的朝向。</summary>
        internal readonly Vector3 Normal = normal;
    }

    /// <summary>把纯几何结果与主线程持有的接触对象合并。</summary>
    /// <param name="left">本次作用的形状。</param>
    /// <param name="right">参与交锋的对方形状。</param>
    /// <param name="actor">本次接触的人物。</param>
    /// <param name="actorStart">人物在本步原起点的形状，用来确定射线的真实距离。</param>
    /// <param name="actorEnd">人物在本步末端的形状。</param>
    /// <param name="tile">世界操作对应的地块。</param>
    /// <param name="worldEffect">地块作用序号。</param>
    /// <param name="quenching">是否使用真实灭火规则。</param>
    /// <param name="reaction">接触产生的材料反应。</param>
    /// <param name="worldRecord">参与反应的持久世界材料记录。</param>
    /// <param name="worldShape">参与反应的世界材料形状。</param>
    /// <param name="worldSource">是否由已有世界材料发起反应。</param>
    private readonly struct ContactSweepTarget(ShapeMotion left, ShapeMotion? right = null,
        ActorMotion actor = default, AbilityCapsule actorStart = default, AbilityCapsule actorEnd = default,
        WorldTile tile = null, int worldEffect = 0, bool quenching = false, ThermalReaction reaction = ThermalReaction.None,
        long worldRecord = 0, AbilityCapsule worldShape = default, bool worldSource = false)
    {
        /// <summary>同一施放总是归入同组。每条链独占自己的预测缓存。</summary>
        internal bool CanLimitTime() => actor.Id != 0 && !right.HasValue && left.To.Until >= 1f &&
            (left.To.Node >= 0 || TouchesAtEnd(left)) && !left.Running.Cast.IsRay(left.To.Node) &&
            left.Running.Cast.CanSweepAt(left.To.Node, 1f);
        internal StrikeForecast Forecast() => left.Running.Forecast ??= new StrikeForecast();

        /// <summary>只从实际构造、接触和控制关系推导依赖，保留两端的来源及受击方。</summary>
        internal void Connect(InteractionGroups groups, int index)
        {
            Link(left.Running);
            if (right.HasValue) Link(right.Value.Running);
            groups.Include(index, InteractionGroups.Resource.Actor, actor.Id);
            if (tile != null) groups.Include(index, InteractionGroups.Resource.Tile, tile.data.tile_id);
            if (worldRecord > 0) groups.Include(index, InteractionGroups.Resource.Material, worldRecord);

            void Link(RunningCast running)
            {
                groups.Include(index, InteractionGroups.Resource.Cast, running.Id);
                groups.Include(index, InteractionGroups.Resource.Actor, running.SourceId);
                groups.Include(index, InteractionGroups.Resource.Actor, running.SpatialSourceId);
                groups.Include(index, InteractionGroups.Resource.Actor, running.TargetId);
                if (running.Connection?.Active == true) groups.Include(index, InteractionGroups.Resource.Actor, running.Connection.TargetId);
                if (running.WeaponConstraint?.Active == true) groups.Include(index, InteractionGroups.Resource.Actor, running.WeaponConstraint.Owner.SourceId);
            }
        }

        /// <summary>组装原有候选，包括仍在主线程计算的射线接触距离。</summary>
        /// <param name="hit">已确认的几何位置。</param><param name="step">本次共同世界秒数。</param>
        internal ContactChoice Resolve(in ContactSweepHit hit, float step) => new(left, actor, right, hit.Time,
            hit.Point, hit.Normal, step, quenching, worldRecord, worldShape, reaction, worldSource, tile, worldEffect,
            actorShape: actor.Id != 0 ? Slice(actorStart, actorEnd, hit.Time) : default);
    }
}
