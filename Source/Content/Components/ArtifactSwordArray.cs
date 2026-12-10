using Cultiway.Content.Artifacts;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Components;

/// <summary>分光剑阵中单道剑影当前所处的动作阶段。</summary>
public enum ArtifactSwordArrayBladePhase
{
    Forming,
    Arrayed,
    Traversing,
    Returning,
}

/// <summary>单道剑影的瞬时轨迹状态。每道剑影由独立 SkillEntity 负责渲染和扫掠碰撞。</summary>
public struct ArtifactSwordArrayBladeState
{
    public Entity entity;
    public int slot_index;
    public ArtifactSwordArrayBladePhase phase;
    public Vector3 position;
    public Vector2 direction;
    public float pitch;
    public Vector3 phase_origin;
    public Vector2 phase_center;
    public Vector2 phase_destination;
    public Vector2 travel_direction;
    internal Vector2 departure_velocity;
    public float contact_height;
    public float approach_fraction;
    public float departure_fraction;
    public float phase_started_at;
    public float phase_duration;
    internal long target_id;
    internal bool swept_this_step;
}

/// <summary>
/// 一次分光剑阵 SkillExecution 的完整运行状态。所有剑影共用一个执行实体，由轨迹系统逐帧推进。
/// </summary>
public struct ArtifactSwordArrayExecutionState : IComponent
{
    public ArtifactSwordArrayBladeState[] blades = [];
    public Entity artifact;
    internal SpellReleaseCadence cadence;
    public int target_in_flight;
    public float started_at;
    public float duration;
    public float formation_duration;
    public float collapse_duration;
    public float attack_range;
    public float ring_angle;
    public float angular_speed;
    internal ArtifactFlightGeometry geometry;
    internal int[] slot_order;
    internal float blade_size;
    internal bool collapsing;
    internal bool recalled;

    public ArtifactSwordArrayExecutionState()
    {
    }
}
