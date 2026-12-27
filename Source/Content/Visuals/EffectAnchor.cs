using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>在绘制时找回端点。事件的原始地块仍交给玩法处理，跨档只保存端点类型和编号。</summary>
internal struct EffectAnchor
{
    /// <summary>旧记录没有附着对象，按地面痕迹绘制。</summary>
    internal enum Target { Ground, Person, Structure }
    /// <summary>端点附着对象的类型。</summary>
    public Target Kind;
    /// <summary>主世界永久编号。访客须同时核对所属的世界。</summary>
    public long Id;

    /// <summary>随人物移动的特效不持有演员或场景引用。</summary>
    internal static EffectAnchor Person(long id) => new() { Kind = Target.Person, Id = id };

    /// <summary>建筑被拆后不把原来的标记留给同一地块上的新建筑。</summary>
    internal static EffectAnchor Structure(long id) => new() { Kind = Target.Structure, Id = id };

    /// <summary>仅在绘制线程读取最终显示位置。人物离界、回收或进入建筑时撤去跟随标记。</summary>
    /// <param name="space">效果所在世界，零为主世界。</param>
    /// <param name="ground">固定地面端点的显示坐标。</param>
    /// <param name="point">当前帧用于绘图的位置。</param>
    internal readonly bool Project(long space, Vector2 ground, out Vector2 point)
    {
        point = ground;
        if (Kind == Target.Ground) return true;
        if (Id <= 0) return false;
        if (Kind == Target.Structure)
        {
            if (space != 0 || World.world.buildings.get(Id) is not { } building ||
                !building.isNormal() || building.current_tile == null) return false;
            point = building.current_tile.posV3;
            return true;
        }
        if (Kind != Target.Person) return false;
        var actor = World.world.units.get(Id);
        if (actor?.data?.id != Id || !actor.isAlive()) return false;
        var worlds = ModClass.I.SubWorldManager;
        if (space == 0)
        {
            if (worlds.IsAway(actor) || !actor.is_visible || actor.isInsideSomething()) return false;
            point = actor.cur_transform_position;
            return true;
        }
        if (!worlds.TryGetVisitor(Id, out long current, out _) || current != space ||
            !worlds.TryProject(actor, out var foot)) return false;
        point = new Vector2(foot.x, foot.y + foot.z);
        return true;
    }
}
