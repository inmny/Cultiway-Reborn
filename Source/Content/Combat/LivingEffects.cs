using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat;

/// <summary>人物的永久成长统一进入同一份存档和属性刷新。</summary>
internal static class LivingEffects
{
    /// <summary>调用方确认来源、次数和上限后，提交本次实际属性。</summary>
    internal static bool Grow(
        ActorExtend actor,
        IReadOnlyDictionary<string, float> attributes,
        float multiplier)
    {
        if (attributes == null || attributes.Count == 0) return false;
        ref var record = ref actor.GetOrAddComponent<PermanentStats>();
        record.Stats ??= new BaseStats();
        foreach (var entry in attributes) record.Stats[entry.Key] += entry.Value * multiplier;
        actor.MarkCultiwayStatsDirty();
        return true;
    }
}
