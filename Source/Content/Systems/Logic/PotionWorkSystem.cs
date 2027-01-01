using Cultiway.Core;
using Cultiway.Content.ExternalPotions;

namespace Cultiway.Content.Systems.Logic;

/// <summary>低频处理非战斗技能，战斗选择仍由战斗系统负责。</summary>
internal sealed class PotionWorkSystem : ThrottledSystem
{
    /// <inheritdoc/>
    protected override float IntervalSeconds => 1f;
    /// <inheritdoc/>
    protected override void OnThrottledUpdate() => PotionWorld.Update();
}
