using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>随异象存档的修法，零值保留旧档通用升境。</summary>
internal enum PracticeLine : byte { None, Blood, Echo, Ossuary, Nest, Battle, Hunger, Dream, Fate, Sword, Strings, Stones, Footpath, Balance, Script, Landscape, Elixir, Healing, Forging, Printing, Pattern, StringsOfFate, Grove, Beast, Kitchen, Cellar, Loom, Oracle, Compass, Dipper, Smelting, Papermaking, Distilling }

/// <summary>常驻形体和自然破境读取同一份已生效的修法，不依赖镜头或绘制状态。</summary>
internal static class ImmortalPractice
{
    /// <summary>寄念必须确实留在持有器中，才可在没有其他修法时成为主相。</summary>
    internal static PracticeLine Select(ActorExtend owner)
    {
        var path = Practice(owner);
        return path == PracticeLine.None && Pledges.Occupied(owner) > 0 ? PracticeLine.Echo : path;
    }

    /// <summary>先看已读到的主篇。主篇没有特征时，只取承载内的辅修和已经觉醒的根基。</summary>
    private static PracticeLine Practice(ActorExtend owner)
    {
        if (owner.Base.asset.civ && CultivateMethods.Active(owner)?.Course is { } rhythm) return rhythm.Line;
        if (GeneralSettings.EnableCultibookSystems && owner.TryGetComponent(out ActorCultibookState state) &&
            state.MainCultibook is { Pattern: { } plan } book)
        {
            var study = state.Notes?.Current;
            if (book.Clause is { } term && (study?.Depth(plan, state.MainMastery) ?? 1) >= term.Chapter &&
                FromClause(term) is { } main && main != PracticeLine.None) return main;
            if (state.Notes?.Aids is { Length: > 0 })
            {
                var flow = new ManualFlow(owner, book, state);
                if (flow.WholeSource?.Clause is { } whole) return FromClause(whole);
                if (flow.CanGuard) return PracticeLine.Battle;
            }
        }
        if (!CoreFormationEffectResolver.TryGetFormation(owner, out var source)) return PracticeLine.None;
        foreach (var atom in source.Snapshot.atoms)
        {
            if (!atom.IsActive(source.Stage)) continue;
            if (atom.atom_id == CoreFormationAtoms.BloodSea.id) return PracticeLine.Blood;
            if (atom.atom_id == CoreFormationAtoms.BattleWard.id) return PracticeLine.Battle;
            if (atom.atom_id == CoreFormationAtoms.PathSword.id ||
                atom.atom_id == CoreFormationAtoms.ManifestSwordEmbryo.id) return PracticeLine.Sword;
        }
        return PracticeLine.None;
    }

    /// <summary>用条款的用途和共命约定辨认修法。学习暗传或担保并不表示已经结约。</summary>
    internal static PracticeLine FromClause(PracticeClause clause) => clause.Use switch
    {
        PracticeUse.Vitality => PracticeLine.Blood,
        PracticeUse.Incubate => clause.SharedHarm > 0 ? PracticeLine.Nest : PracticeLine.Ossuary,
        PracticeUse.Guard => PracticeLine.Battle,
        PracticeUse.Digest => PracticeLine.Hunger,
        _ => clause.Pledge switch
        {
            PledgeRight.Tithe => PracticeLine.Dream,
            PledgeRight.Assure => PracticeLine.Fate,
            _ => PracticeLine.None
        }
    };
}
