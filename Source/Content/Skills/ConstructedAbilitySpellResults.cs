using Cultiway.Content.Combat;
using Cultiway.Core.Combat;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>可见的附魔兵器共用一张画层与同一个取样缓冲。</summary>
    private WorldSpellBrush weaponSpellBrush;
    private readonly List<AbilityCapsule> decorationShapes = new();

    /// <summary>只有实际作用才会把状态回执交给这次构造的技能。</summary>
    private static void PublishStatusResult(RunningCast running, CastAuthority owner, StatusReceipt receipt, Vector3 point)
    {
        if (!receipt.Changed) return;
        point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
        Vector2 direction = running.Direction;
        var result = receipt.ToSpellResult(point, direction);
        if (owner.Id == running.SourceId) running.SpellResult?.Invoke(result, direction);
    }

    /// <summary>使用四代法术的世界坐标与结果格式交接真实构造触点。</summary>
    private static void PublishSpellResult(RunningCast running, SpellEventKind kind, Vector3 point,
        long target = 0, float amount = 0f, SpellSubject subject = SpellSubject.Unspecified, Vector2? forward = null,
        bool? guardHeld = null, SpellGroundFootprint? ground = null, Vector2? foot = null, Vector3 velocity = default)
    {
        if (guardHeld.HasValue && target > 0 && subject == SpellSubject.Actor && amount > 0f &&
            World.world.units.get(target) is { data: not null } other)
        {
            if (guardHeld.Value) Core.Combat.Tactical.CombatWorldService.OfferOpening(running.Source, other, "Guard", .55f);
            else Core.Combat.Tactical.CombatWorldService.OfferOpening(other, running.Source, "Breach", .72f);
        }
        if (running.SpellResult == null) return;
        point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
        Vector2 direction = forward ?? (Vector2)running.Direction;
        if (!foot.HasValue && target != 0 && subject is SpellSubject.Actor or SpellSubject.Unspecified &&
            World.world.units.get(target) is { data: not null } actor) foot = SpatialActorPose.Foot(actor);
        running.SpellResult(new SpellEvent(kind, point, target, amount, direction, subject, guardHeld: guardHeld,
            ground: ground, recipientFoot: foot, appliedVelocity: velocity), direction);
    }

    /// <summary>使用刚确认的兵器形状绘制原有词条装饰。</summary>
    private void PaintWeaponSpellDecorations(RunningCast running, double time)
    {
        if (running.SpellDecorations is not { Length: > 0 } ||
            !SpatialVisualEffects.IsRelevant(running.Source.current_position, 2f)) return;
        BodyPose pose = running.Cast.BodyPose.Value;
        decorationShapes.Clear();
        if (running.Body.Weapon != null) running.Body.AppendWeaponObstacleShapes(pose, decorationShapes);

        // 每件装备取离握点最远的一段。枪杆、盾把和手臂无需铺满粒子。
        var shape = new AbilityCapsule(-1, pose.EffectorPoint,
            pose.EffectorPoint + (Vector3)(Vector2)running.Direction * .25f, .05f, null);
        float furthest = -1f;
        foreach (var sample in decorationShapes)
        {
            float distance = ((sample.A + sample.B) * .5f - pose.EffectorPoint).sqrMagnitude;
            if (distance <= furthest) continue;
            shape = sample;
            furthest = distance;
        }
        Vector3 point = (shape.A + shape.B) * .5f;
        point.z -= terrain?.Sample(point.x, point.y) ?? 0f;
        Vector2 span = shape.B - shape.A;
        Vector2 forward = span.sqrMagnitude > .0001f ? span.normalized : (Vector2)running.Direction;
        Vector3 half = new(Mathf.Max(.05f, shape.Radius),
            Mathf.Max(.10f, span.magnitude * .5f),
            Mathf.Max(.08f, Mathf.Abs(shape.B.z - shape.A.z) * .5f));
        var frame = new SpellFrame(point, forward, Vector3.one, running.Cast.Age, 1f, unchecked((int)running.Id));
        var volume = new SpellVolume(point, half, forward, true);
        if (weaponSpellBrush == null)
        {
            weaponSpellBrush = new WorldSpellBrush(PixelWorldCast.WorldEffectRoot(World.world));
            weaponSpellBrush.Begin((float)time);
        }
        foreach (string tag in running.SpellDecorations)
            if (SpellV4Decorations.Painters.TryGetValue(tag, out SpellDecoration draw)) draw(frame, volume, weaponSpellBrush);
    }

    /// <summary>随原世界释放实际绘制资源。</summary>
    private void ClearWeaponSpellDecorations()
    {
        weaponSpellBrush?.Dispose();
        weaponSpellBrush = null;
        decorationShapes.Clear();
    }
}
