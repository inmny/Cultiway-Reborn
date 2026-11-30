using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片叶送过指定友方的肩前，以原版人物的瘟疫特征为唯一结算对象。</summary>
internal static partial class ClearBlightCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClearBlight", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.clear_blight";
    internal const float Cost = 4f, Range = 7f;

    /// <summary>原版瘟疫特征编号。</summary>
    internal const string Plague = "plague";

    /// <summary>离手、到达肩后、翻到肩前及两种收势的世界秒数。</summary>
    internal const float ReleaseAt = .12f, TurnAt = .34f, ContactAt = .47f, ClearFor = .28f, EmptyFor = .14f;
    internal const float GrandClear = .62f;

    /// <summary>在付费前检查人物身上的原版瘟疫、友方关系、距离和世界许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">人物点选和可选的世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(source, actor, target) && actor.hasTrait(Plague);

    /// <summary>沿用共用的友方判定，用人物当前位置量点选距离。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="actor">指定受术者。</param>
    /// <param name="target">点选时的阵营和世界许可。</param>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && actor.data != null && actor.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        actor.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static Vector3 LeafAt(Vector3 launch, Actor recipient, float age, out Vector2 facing)
    {
        Vector3 foot = SpatialActorPose.Foot(recipient);
        float height = SpatialActorPose.Height(recipient);
        facing = recipient.flip ? Vector2.right : Vector2.left;
        Vector3 back = foot - (Vector3)facing * (.46f * height) + Vector3.forward * (.78f * height);
        Vector3 front = foot + (Vector3)facing * (.22f * height) + Vector3.forward * (.61f * height) -
                        Vector3.up * (.08f * height);
        if (age < TurnAt)
        {
            float flight = Mathf.InverseLerp(ReleaseAt, TurnAt, age);
            return Vector3.Lerp(launch, back, flight) + Vector3.forward * (.25f * Mathf.Sin(Mathf.PI * flight));
        }

        float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnAt, ContactAt, age));
        return Vector3.Lerp(back, front, turn) + Vector3.forward * (.13f * Mathf.Sin(Mathf.PI * turn));
    }

    internal static bool ClearPlague(Actor recipient)
    {
        if (!recipient.hasTrait(Plague)) return false;
        bool pendingRefill = recipient.event_full_stats;
        recipient.removeTrait(Plague);
        recipient.event_full_stats = pendingRefill;
        return !recipient.hasTrait(Plague);
    }
}
