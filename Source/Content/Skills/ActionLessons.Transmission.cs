using System.Collections.Generic;
using System;
using System.Linq;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Skills;

/// <summary>从技能身份查询静态动作、实际持握和学习资格。</summary>
public static partial class ActionLessons
{
    /// <summary>能力是否确实存在于当前世界。</summary>
    /// <param name="id">稳定能力编号。</param>
    public static bool Contains(string id) => id != null && definitions.ContainsKey(id);

    /// <summary>只读当前掌握，不创建或复制另一份定义。</summary>
    /// <param name="actor">实际生灵。</param>
    /// <param name="id">确定版本编号。</param>
    public static bool Knows(ActorExtend actor, string id) => actor != null &&
                                                              ActionLessons.TryKnown(actor, out var known) &&
                                                              known.Ids.Contains(id);

    /// <summary>装备偏好读取实际学会的盾架，包括已经学会的独立副本和改造。</summary>
    /// <param name="actor">实际掌握构造的人物。</param>
    /// <param name="form">要用于架挡的实际器形。</param>
    internal static bool KnowsHeldGuard(ActorExtend actor, string form) =>
        ActionLessons.TryKnown(actor, out var known) &&
        known.Ids.Any(id => compiled.TryGetValue(id, out var plan) &&
                            plan.Body?.WeaponForm == form && plan.Body.Guard.Enabled && plan.Power > 0f);

    /// <summary>学习前检查正式目录与人物身份。</summary>
    /// <param name="actor">实际读者。</param>
    /// <param name="id">书中记录的能力。</param>
    public static bool CanLearn(ActorExtend actor, string id) => Contains(id) && actor?.Base?.data != null && actor.Base.isAlive();

    /// <summary>直接读取当前正式计划生成说明，切换语言后不沿用旧说明缓存。</summary>
    /// <param name="id">当前世界的确定版本。</param>
    public static string Explain(string id) => ConstructionPresentation.Explain(PlanFor(id));

    /// <summary>目录只枚举已编译的正式动作，不向界面交出可写定义。</summary>
    internal static bool TryDefinition(string id, out AbilityDefinition value) => definitions.TryGetValue(id, out value);
    internal static IEnumerable<string> Lessons => compiled.Keys;

    internal static string LessonName(string id) => definitions[id].Name;
    internal static bool Martial(string id) => PlanFor(id).Body != null;
}
