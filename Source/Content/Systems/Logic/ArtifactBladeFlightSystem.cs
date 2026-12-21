using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>推进实际借出的剑形法宝，在人物接触前确认位姿与屏障。</summary>
internal sealed class ArtifactBladeFlightSystem : QuerySystem<SkillExecution, SkillContext>
{
    /// <summary>退出实体查询后推进，收势和屏障结算可以安全结束会话。</summary>
    private readonly List<Entity> flights = new();

    /// <summary>同一轮先收集真实接触，结束几何采集后再结算伤害和反击。</summary>
    private readonly WorldObjectContactSweep sweep = new();
    private readonly List<(Entity Blade, List<WorldObjectContact> Hits,
        ConstructedAbilityService.BladeBarrier? Block)> contacts = new();

    /// <summary>只推进实际开始且尚未进入回收的飞行。</summary>
    internal ArtifactBladeFlightSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());
        Filter.AnyComponents(ComponentTypes.Get<ArtifactSpatialAttackMotion, ArtifactSwordArrayExecutionState>());
    }

    /// <summary>每轮收集一次，分段更新确认的原件位置。</summary>
    protected override void OnUpdate()
    {
        flights.Clear();
        Query.ForEachEntity((ref SkillExecution _, ref SkillContext __, Entity flight) =>
            flights.Add(flight));

        if (flights.Count == 0 || Tick.deltaTime <= 0) return;
        PixelWorldCast.Main.Include(World.world.getCurWorldTime() - Tick.deltaTime, AdvanceAll);
    }

    /// <summary>按场地给出的短段推进，确认后再读取下一段运动。</summary>
    private void AdvanceAll(ContactTimeline timeline, double from, double until)
    {
        float delta = (float)(until - from);
        float now = (float)until;
        try
        {
            foreach (Entity flight in flights)
            {
                if (flight.IsNull || flight.Tags.Has<TagRecycle>() || flight.GetComponent<SkillExecution>().end_requested) continue;
                if (flight.HasComponent<ArtifactSwordArrayExecutionState>())
                {
                    if (ArtifactSwordArrayExecution.Advance(flight, delta, now))
                        foreach (ArtifactSwordArrayBladeState bladeState in flight.GetComponent<ArtifactSwordArrayExecutionState>().blades)
                            Collect(bladeState.entity);
                    continue;
                }

                if (!ArtifactSpatialAttackExecution.Advance(flight, delta, now, out Entity blade)) continue;
                if (!flight.HasComponent<ArtifactSpatialProjection>())
                {
                    blade.GetComponent<Position>() = flight.GetComponent<Position>();
                    blade.GetComponent<Rotation>() = flight.GetComponent<Rotation>();
                }
                Collect(flight);
            }

            sweep.Resolve();
            foreach (var contact in contacts)
            {
                Entity blade = contact.Blade;
                bool stopped = false;
                bool Live() => !stopped && !blade.IsNull && !blade.Tags.Has<TagRecycle>() &&
                    blade.GetComponent<ColliderConfig>().Enabled;
                double At(float fraction) => from + (until - from) * fraction;
                void Check(float fraction)
                {
                    if (!Live() || !ConstructedAbilityService.FindBladeBarrier(blade, out var next)) return;
                    if (next.Fraction > fraction)
                    {
                        timeline.Schedule(At(next.Fraction), ContactTimeline.Order.Surface, blade.Id, 0,
                            () => Check(next.Fraction));
                        return;
                    }
                    stopped = true;
                    ArtifactSpatialAttackExecution.Block(blade, next);
                }
                if (contact.Block is { } wall)
                    timeline.Schedule(At(wall.Fraction), ContactTimeline.Order.Surface, blade.Id, 0,
                        () => Check(wall.Fraction));
                foreach (var hit in contact.Hits)
                    timeline.Schedule(At(hit.Fraction), ContactTimeline.Order.Contact, blade.Id, 0, () =>
                    {
                        if (Live() && !hit.Target.isRekt()) ArtifactSpatialAttackExecution.ConfirmContact(blade, hit);
                    });
            }
        }
        finally
        {
            contacts.Clear();
            sweep.Reset();
        }
    }

    /// <summary>先记录当轮真正相交的对象，再统一处理相应的命中规则。</summary>
    /// <param name="blade">原件或阵内的剑影。</param>
    private void Collect(Entity blade)
    {
        if (blade.IsNull || blade.Tags.Has<TagPrefab>() || blade.Tags.Has<TagRecycle>() ||
            !blade.GetComponent<ColliderConfig>().Enabled) return;
        bool blocked = ConstructedAbilityService.FindBladeBarrier(blade, out var blocker);
        var memory = blade.HasComponent<ArtifactBladePassage>()
            ? blade.GetComponent<SkillHitMemory>().TargetIds
            : blade.GetComponent<ArtifactSpatialAttackMotion>().hit_target_keys;
        contacts.Add((blade, sweep.Queue(blade, memory), blocked ? blocker : null));
    }
}
