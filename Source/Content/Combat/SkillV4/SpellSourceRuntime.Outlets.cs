using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>只在预备期取样。天然落击保持竖直，落点术另存投送出口，飞行术实际移到出口。</summary>
    private void ResolveOutlet(Outlet port, SpellInstance part, float now)
    {
        Group group = port.Owner;
        SpellSource source = part.Recipe.Source;
        var step = part.Step;
        Vector3 natural = source.Outlet(step);
        if (source.Kind == SpellSourceKind.Cloud || source.Delivery is SpellDelivery.Overhead or SpellDelivery.Drop)
        {
            port.Point = natural;
            return;
        }

        float age = Max(0f, now - group.Begins);
        Vector3 forward = group.Aim.Forward;
        float extent = source.Expanded ? 1.35f : 1f;
        Vector3 anchor = group.Aim.Source;
        Vector3 up = Vector3.forward;
        Vector3 point = default;
        switch (source.Kind)
        {
            case SpellSourceKind.Companion:
            case SpellSourceKind.Device:
            case SpellSourceKind.Dharma:
                if (!group.Station.Sample(now, out point)) group.Invalid = true;
                else group.Centre = point;
                break;
            case SpellSourceKind.Borrow:
            case SpellSourceKind.Imprint:
                point = port.Mark.Point;
                AimFromHost(port, part);
                step = part.Step;
                break;
            case SpellSourceKind.Array:
                // 在阵面内分布出手位，不能把目标阵形当成出口阵形。
                group.Centre = anchor + forward * 1.1f + up * (3.7f * extent);
                float angle = port.Slot * 2.39996f + .62f;
                float radius = part.Recipe.Count == 1 ? 0f : 1.77f * extent * Sqrt((port.Slot + .5f) / part.Recipe.Count);
                point = group.Centre + (Vector3.right * Cos(angle) + up * Sin(angle)) * radius;
                break;
            case SpellSourceKind.Gate:
                // 各门轮流承接阵位。门数有上限，弹数由配方决定。
                if (part.Recipe.Swarm is { } swarm)
                {
                    Vector3 centre = world.LocalCaster?.Foot ?? SpatialActorPose.Foot(world.Caster);
                    point = centre + up * 1.55f + swarm.Offset(port.Slot, age, group.Aim.Forward);
                }
                else point = group.Gates[port.Slot % group.Gates.Length];
                break;
            case SpellSourceKind.Vein:
                point = step.Origin;
                if (source.Delivery != SpellDelivery.Surface)
                    point = step.Aim - forward * (source.Delivery == SpellDelivery.Site ? .6f : 2.65f) * extent;
                point.z = source.Height;
                break;
            case SpellSourceKind.Core:
                point = CorePosition(group, age);
                break;
            case SpellSourceKind.Avatar:
                group.Centre = (world.LocalCaster?.Foot ?? SpatialActorPose.Foot(world.Caster)) - forward * 1.75f + up * (3.9f * extent);
                point = Palm(group, age);
                break;
            case SpellSourceKind.Artifact:
                if (world.Local != null)
                    point = world.Models.Artifact(anchor, source.Expanded, age, group.Pulse < 0 ? -1f : now - group.Pulse, 1f, ground: null);
                else if (!SampleBody(group, out point)) group.Invalid = true;
                break;
        }
        if (source.Delivery == SpellDelivery.Flight && source.Kind is SpellSourceKind.Borrow or SpellSourceKind.Vein)
        {
            float baseClearance = part.Frame.Position.z - part.Volume.Bottom;
            point.z = Max(point.z, baseClearance + .12f);
        }
        port.Point = point;
        if (!source.DeliversProjectile) return;
        Vector2 toward = step.Aim - point;
        part.MoveOrigin(point, toward.sqrMagnitude > .0001f ? toward.normalized : step.Forward);
    }

    /// <summary>门数受编排约束，无论齐发还是逐拍都只生成一次，依次轮转。</summary>
    private static Vector3[] GateLocations(Group group, int count)
    {
        int total = Min(group.Source.Expanded ? 6 : 3, count);
        var result = new Vector3[total];
        for (int i = 0; i < total; i++)
        {
            float turn = i * (2f * PI / total) + .38f;
            Vector2 offset = group.Aim.Forward * Cos(turn) + group.Aim.Side * Sin(turn);
            Vector3 point = group.Aim.Target + (Vector3)offset * (group.Source.Expanded ? 5.4f : 4.25f);
            point.z = group.Source.Height - 1.1f;
            result[i] = point;
        }
        return result;
    }

    /// <summary>显化与实际离手共用掌心挂点。</summary>
    private static Vector3 Palm(Group group, float age)
    {
        float reach = group.Source.Expanded ? 3.4f : 2.5f;
        float windup = SmoothStep(.38f, 1f, age / .54f);
        return group.Centre + (Vector3)group.Aim.Forward * (reach * windup) +
            Vector3.forward * (.12f + .16f * Sin(age * 3f) + (1f - windup) * 1.3f);
    }

    /// <summary>以连续世界时间沿战场上方的偏心轨道移动，同一拍的各份共用一个核心。</summary>
    private static Vector3 CorePosition(Group group, float age)
    {
        float angle = age * 2.05f - .75f;
        Vector3 centre = Vector3.Lerp(group.Aim.Source, group.Aim.Target, .62f);
        return centre + new Vector3(3.8f * Cos(angle), 1.65f * Sin(angle), 4.4f + .48f * Sin(angle * 2f)) *
            (group.Source.Expanded ? 1.35f : 1f);
    }

    /// <summary>浮器只能取用当前运转且没有独立外放的原件。</summary>
    internal static Entity FindItem(Actor actor)
    {
        foreach (Entity item in actor.GetExtend().GetOperatingArtifacts())
            if (!item.HasComponent<ArtifactIndependentMotion>() && !item.HasComponent<ArtifactDeployment>() &&
                !ArtifactBodyDrawing.UsesActiveBody(item) && ArtifactAppearanceRenderer.TryGetSpatialPose(item, out _))
                return item;
        return default;
    }

    /// <summary>正式受理前检查器身，避免没有法宝时空放。</summary>
    internal static bool CanBorrow(Actor actor) => !FindItem(actor).IsNull;

    /// <summary>一次编排只借用一件器身。换装、收回或被其他动作接管时，余拍终止。</summary>
    private bool SampleBody(Group group, out Vector3 point)
    {
        point = default;
        if (group.Invalid) return false;
        if (group.Borrowed == null)
        {
            Entity item = FindItem(world.Caster);
            if (item.IsNull) return false;
            ColorUtility.TryParseHtmlString(group.Colors.Wisp, out Color glow);
            group.Borrowed = ArtifactBodyDrawing.Borrow(item, world.Caster, glow, group.Aim.Target, group.Source.Expanded);
        }
        var body = group.Borrowed;
        if (body == null || !body.Item.IsAvailable() || ArtifactBodyDrawing.Find(body.Item) != body ||
            body.Item.HasComponent<ArtifactIndependentMotion>() || body.Item.HasComponent<ArtifactDeployment>()) return false;
        foreach (Entity equipped in world.Caster.GetExtend().GetOperatingArtifacts())
            if (equipped == body.Item) return body.TrySampleOutlet(World.world.getCurWorldTime(), out point, WorldSpellBrush.HeightProjection);
        return false;
    }

    /// <summary>地脉从可用的地格出手。没有地面的地方不生成虚假的裂口。</summary>
    internal bool CanRelease(SpellInstance part)
    {
        if (!outlets.TryGetValue(part.Step.Index, out var port) || port.Owner.Invalid || port.Owner.End >= 0f) return false;
        if (port.Owner.Station != null && Vector2.Distance(port.Point, part.Step.Aim) > part.Recipe.Source.Reach + .001f) return false;
        if (port.Owner.Source.Kind != SpellSourceKind.Vein) return true;
        if (world.Local is { } local)
        {
            var cell = Vector2Int.FloorToInt(port.Point);
            if (!local.Wall(cell) && !local.Wet(cell)) return true;
            local.MissingDryGround = true;
            return false;
        }
        var tile = World.world.GetTile(FloorToInt(port.Point.x), FloorToInt(port.Point.y));
        return tile != null && !tile.Type.block && !tile.Type.liquid && tile.top_type?.wall != true;
    }

    /// <summary>只交还本次借用的模型。</summary>
    private static void Retire(Group group, float now)
    {
        group.End = now;
        group.Binding?.StopWatching?.Invoke();
        if (group.Borrowed is { Closing: false } body) body.End(World.world.getCurWorldTime());
    }

    /// <summary>地图退出或主动取消时也释放临时显化。</summary>
    internal void Close()
    {
        foreach (Group group in groups)
        {
            if (group.End < 0f) Retire(group, 0f);
        }
    }
}
