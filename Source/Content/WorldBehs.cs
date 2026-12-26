using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>山河志和旧存档共用的潮汐状态。月结负责更新，余时仍以模拟秒展示。</summary>
public struct WakanTideStatus : IComponent
{
    public float switch_timer;
    public bool rise;
}
