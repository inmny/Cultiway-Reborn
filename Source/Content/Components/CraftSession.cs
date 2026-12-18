using Cultiway.Content.Crafting;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>标识半成品所属的炼制会话，防止新任务接管旧半成品。</summary>
public struct CraftSession : IComponent
{
    public string session_id;
    public long actor_id;
    public long order_id;
    /// <summary>仅自动炼器记录使用者，零表示制作者自用。</summary>
    public long customer_id;
    /// <summary>本次已投入工序的截止日。旧档零值沿用原版剩余动作时间。</summary>
    public double ready_day;
    public CraftProcessType process;
}
