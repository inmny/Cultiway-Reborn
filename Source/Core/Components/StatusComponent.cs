using Cultiway.Core;
using Cultiway.Core.Libraries;
using Friflo.Engine.ECS;
using Friflo.Json.Fliox;

namespace Cultiway.Core.Components;

public struct StatusComponent : IComponent
{
    public string id;
    private StatusEffectAsset _type;
    [Ignore]
    public StatusEffectAsset Type
    {
        get
        {
            if (_type == null) _type = ModClass.L.StatusEffectLibrary.get(id);

            return _type;
        }
    }
    
    /// <summary>
    /// 状态施加方信息，用于计算powerlevel差距
    /// </summary>
    [Ignore]
    public BaseSimObject Source;
    /// <summary>施加时的人物编号，防止对象池重用后新人物继承旧来源身份。</summary>
    [Ignore]
    public long SourceActorId;

    internal void SetSource(BaseSimObject source)
    {
        Source = source;
        SourceActorId = (source as Actor)?.data.id ?? 0;
    }
    [Ignore]
    public float? SourcePowerLevel;

    /// <summary>确认刷新后递增，供已经锁定某一批状态的技能核对。</summary>
    [Ignore] internal int ApplicationRevision;

    /// <summary>首次产生周期作用时建立，刷新沿用，读档重新计数。</summary>
    [Ignore] internal StatusPulseCounter Pulses;
}

/// <summary>受击排队时保留原实例的计数，实体先被回收也能确认晚到的实扣血。</summary>
/// <param name="instance">发起作用的状态实例。</param><param name="id">状态编号。</param>
internal sealed class StatusPulseCounter(Entity instance, string id)
{
    /// <summary>原实例，包含实体版本。</summary>
    internal readonly Entity Instance = instance;
    /// <summary>状态编号。</summary>
    internal readonly string Id = id;
    /// <summary>该实例实际扣血或恢复的累计次数。</summary>
    internal long Serial;
}
