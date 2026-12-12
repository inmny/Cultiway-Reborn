using System.Collections.Generic;
using Cultiway.Core.Libraries;
using Cultiway.Content.Components;
using Cultiway.Content.UI.CreatureInfoPages;
using Cultiway.Content.Extensions;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.UI;

/// <summary>从玩法侧提供人物志摘要。附体时读取命魂的修为，装备取当前身体实际穿戴。</summary>
internal static class ActorProfileReader
{
    internal static ActorProfile Read(Actor actor)
    {
        var profile = new ActorProfile();
        var ae = actor.GetExtend();
        foreach (var item in ae.GetEquippedArtifacts())
        {
            if (!item.TryGetComponent(out SpecialItem artifact)) continue;
            var sprite = artifact.GetSprite();
            if (sprite == null) continue;
            profile.Artifacts.Add((item, sprite));
            if (profile.Artifacts.Count == ActorProfile.MaxArtifacts) break;
        }

        var context = SkillCasterContextService.Resolve(ae);
        var owner = context.IsValid ? context.Owner : ae;
        var path = Cultisyses.GetDisplayCultisys(owner);
        if (path == null)
            foreach (var candidate in ProgressionService.RegisteredCultisyses)
                if (candidate.IsOwnedBy(owner)) { path = candidate; break; }
        if (path == null) return profile;
        int level = path.GetCurrentLevel(owner);
        profile.PrimaryPath = path;
        profile.Path = path.GetName();
        profile.Realm = level >= 0 && level < path.LevelNumber ? path.GetLevelName(level) : profile.Path;
        profile.Emblem = path.IconPath;
        var progression = path.QueryProgression(owner);
        profile.Progress = CultisysPresentation.FormatProgression(progression);
        if (progression.Available && progression.Gate.State is ProgressionGateState.Blocked or ProgressionGateState.NotReady)
            profile.Requirement = CultisysPresentation.ResolveProgressionReason(progression);
        foreach (var other in ProgressionService.RegisteredCultisyses)
        {
            if (other == path || !other.IsOwnedBy(owner)) continue;
            int rank = other.GetCurrentLevel(owner);
            string name = rank >= 0 && rank < other.LevelNumber ? other.GetLevelName(rank) : other.GetName();
            profile.AdditionalRealms.Add(name);
        }
        if (path == Cultisyses.Xian)
        {
            profile.Resource = CultisysDisplayLine.CreateProgress("Cultiway.CultisysTooltip.Resource.Wakan",
                owner.GetCultisys<Xian>().wakan, owner.Base.stats[BaseStatses.MaxWakan.id]);
            // 详情页按实际选中的身体读取。附体时避免跳到另一个人的灵根或功法。
            bool sameActor = owner.Base == actor;
            string root = owner.HasElementRoot() ? owner.GetElementRoot().Type.GetName(path) : null;
            string manual = owner.GetMainCultibook()?.Name;
            profile.Facts.Add((new CultisysDisplayLine("Cultiway.Profile.Root", root),
                sameActor && root != null ? nameof(ElementRootPage) : null));
            profile.Facts.Add((new CultisysDisplayLine("Cultiway.Profile.Manual", manual),
                sameActor && manual != null ? nameof(CultibookPage) : null));
            return profile;
        }

        // 复用原有体系详情。法师以法力为首要资源，其余体系默认取首条进度。
        var details = new List<CultisysDisplayLine>();
        path.AppendDisplayDetails(owner, details);
        int primary = details.FindIndex(line => line.LabelKey == "Cultiway.CultisysTooltip.Resource.Mana");
        if (primary < 0) primary = details.FindIndex(line => line.HasProgress);
        if (primary >= 0) profile.Resource = details[primary];
        for (int i = 0; i < details.Count && profile.Facts.Count < 2; i++)
        {
            if (i == primary || details[i].LabelKey == path.DisplayStyle?.category_label_key) continue;
            profile.Facts.Add((details[i], null));
        }
        return profile;
    }
}
