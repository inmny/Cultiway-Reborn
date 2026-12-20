using Cultiway.Core.ActorAI;
using Cultiway.Core.Pathfinding;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>小世界移动实体的终身组件，保存移动意图、未来路线和已经认领的当前移动段。</summary>
internal struct SubWorldMovement : IComponent
{
    internal SubWorldMovement(float moveSpeedTilesPerSecond, int currentTileIndex)
    {
        this = default;
        MoveSpeedTilesPerSecond = moveSpeedTilesPerSecond;
        CurrentTileIndex = currentTileIndex;
        TargetTileIndex = -1;
        NextTileIndex = -1;
    }

    /// <summary>由实体物种在入场和读档时恢复。</summary>
    internal bool Flying;
    /// <summary>移动和战斗共用最后一次有效的左右朝向。</summary>
    internal bool FacingRight;
    /// <summary>原版独立动画仅在这样的生物身上分配。</summary>
    internal AerialAction Animation;
    /// <summary>访客的游走冷却按所在世界计算。</summary>
    internal double NextRoam;
    /// <summary>真实人物的受控状态，同一移动步只读一次。</summary>
    internal bool MovementLocked;
    /// <summary>游走方向序列。</summary>
    internal int RoamTurn;
    internal float MoveSpeedTilesPerSecond;
    internal int CurrentTileIndex;
    internal int TargetTileIndex;

    internal PathHandle Handle;
    internal long NavigationRevision;

    internal int NextTileIndex;
    internal PathTileFlags PlannedTileFlags;

    /// <summary>入场、原地换形和读档共用一次图集绑定。读档时保留原有飞行动作的进度。</summary>
    internal void BindAppearance(Actor actor)
    {
        if (!actor.asset.has_override_sprite && actor.asset.has_sprite_renderer) actor.checkAnimationContainer();
        Animation ??= AerialAction.Create(actor);
        Animation?.Bind(actor);
        if (Animation != null) FacingRight = Animation.Right;
        Flying = Animation?.Airborne ?? actor.asset.flying;
    }

    internal void SetTarget(int targetTileIndex)
    {
        TargetTileIndex = targetTileIndex;
    }

    internal void BindRoute(PathHandle handle, long navigationRevision)
    {
        Handle = handle;
        NavigationRevision = navigationRevision;
    }

    internal void ClearRoute()
    {
        Handle = default;
        NavigationRevision = 0;
    }

    internal void CommitStep(PathStep step)
    {
        NextTileIndex = step.TileId;
        PlannedTileFlags = step.PlannedTileFlags;
    }

    internal void ClearCommittedStep()
    {
        NextTileIndex = -1;
        PlannedTileFlags = default;
    }

    internal void BeginRetreat()
    {
        ClearRoute();
        NextTileIndex = CurrentTileIndex;
        PlannedTileFlags = default;
    }

    internal void StopAtCommittedDestination()
    {
        TargetTileIndex = NextTileIndex;
        ClearRoute();
    }

    internal void CompleteIntent()
    {
        TargetTileIndex = -1;
        ClearRoute();
        ClearCommittedStep();
    }
}
