using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Components;

/// <summary>
/// 飞剑持续空间攻击当前所处的运动阶段。
/// </summary>
public enum ArtifactSpatialAttackPhase
{
    Pursuing,
    Piercing,
    Cruising,
    Returning,
    Opening,
}

/// <summary>
/// 法宝本体飞行攻击完成一次穿刺后的后续行为。
/// </summary>
public enum ArtifactSpatialAttackMode
{
    /// <summary>持续寻找目标并反复穿刺，直到外部生命周期要求归位。</summary>
    ContinuousHunt,

    /// <summary>只追踪指定目标，完成穿刺或失去目标后立即归位。</summary>
    StrikeAndReturn,
}

/// <summary>
/// 法宝本体空间攻击执行会话的运动状态。目标与施法者存放在通用 SkillContext 中，命中由 SkillServices 碰撞系统处理。
/// </summary>
public struct ArtifactSpatialAttackMotion : IComponent
{
    /// <summary>只推进出手后实际经过的时段。</summary>
    public float started_at;

    public ArtifactSpatialAttackMode mode;
    public Vector2 direction;
    /// <summary>品质参数给出的巡航基准速度。</summary>
    public float speed;
    /// <summary>经过朝向和运动阶段修正后的实际速度。</summary>
    public float current_speed;
    public float turn_rate;
    public float control_range;
    public float pierce_distance;
    public float repeat_cooldown;
    public float pierce_remaining;
    public float reacquire_in;
    public float repeat_ready_at;
    /// <summary>单次出击最迟开始归位的世界时间；持续寻敌模式不使用。</summary>
    public float return_at;
    /// <summary>剑体实际碰撞后附加的冲击力。</summary>
    public float impact_force;
    public float orbit_sign;
    public long last_target_key;
    public bool has_last_target;
    public HashSet<long> hit_target_keys;
    public ArtifactSpatialAttackPhase phase;
    /// <summary>同一组合模型提供显示和刃段；旧无模型资料沿用原执行。</summary>
    internal ArtifactFlightGeometry geometry;
    internal readonly bool spatial_model => geometry.Model != null;
    internal float launch_size, flight_age;
    /// <summary>起手取同一器身原来的位置，并用当前驾驭者作锚点。</summary>
    internal SpellOpening opening;
    internal Vector3 start_offset;
    internal Vector2 opening_forward;
    internal float opening_age;
    internal bool release_pending;
    internal ArtifactFlightOpeningRing opening_ring;
    internal Combat.PreparedProjectileGuard opening_guard;
    internal int ring_slot;
    /// <summary>收回原件时，从完整飞行尺寸过渡到随身尺寸的比例。</summary>
    internal float return_span;
}
