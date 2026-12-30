using System;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>只有真实结出的两枚丹才可同照。妖丹碎裂、夺舍、离体以及换过根基都会使分念沉寂。</summary>
    internal static WayBond TwinReady(ActorExtend owner, TwinSoul twin)
    {
        if (!owner.TryGetComponent(out Xian x) || x.level < 2 || !owner.HasCultisys<Yao>() ||
            !owner.TryGetComponent(out YaoCore beast) || beast.Cracks != 0 || beast.Stability < 35 ||
            !owner.TryGetComponent(out Jindan pearl) || string.IsNullOrEmpty(pearl.formation.signature) ||
            string.IsNullOrEmpty(beast.CorePatternId) || !owner.HasComponent<YaoBody>() ||
            twin != null && (twin.Seed != pearl.formation.signature || twin.Pattern != beast.CorePatternId) ||
            YuanshenLifecycleService.IsBodiless(owner) || YuanyingPossessionService.IsEscapedSoul(owner.Base) ||
            YaoNirvanaService.CapturePhase(owner).HasValue) return null;
        return Read(owner)?.Tie(Cultisyses.Xian.id, Cultisyses.Yao.id);
    }

    /// <summary>自然收功时检验。先照见对方，妖丹稳定后才能分出本婴。分出的心神不能同时留在本婴内。</summary>
    private static void Nurture(ActorExtend owner, WayLedger book)
    {
        if (book.Pace == WayPace.Rest || book.Stress >= 62 || book.Scars > 0 ||
            TwinReady(owner, book.Twin) is not { Depth: >= 2 } bond) return;
        ref var core = ref owner.GetComponent<YaoCore>();
        if (book.Twin == null)
        {
            book.Twin = new TwinSoul
                { Seed = owner.GetComponent<Jindan>().formation.signature, Pattern = core.CorePatternId };
            ActorChronicle.Add(owner.Base, "TwinCores", core.CorePatternId);
        }

        var twin = book.Twin;
        if (twin.United || core.Stability < 48) return;
        twin.Feed = Math.Min(100000, twin.Feed + 1);
        if (owner.GetCultisys<Xian>().level < 3 || !owner.HasComponent<Yuanying>() || bond.Turns < 6 ||
            twin.Share > 0) return;
        ref var soul = ref owner.GetComponent<Yuanying>();
        if (soul.strength <= 0 || soul.source_jindan_signature != twin.Seed) return;
        twin.Share = soul.strength * .2f;
        soul.strength -= twin.Share;
        core.Stability -= 10;
        book.Stress = Math.Min(100, book.Stress + 16);
        owner.MarkCultiwayStatsDirty();
        ResultArt.Show(WaySign.Split, owner.Base);
        ActorChronicle.Add(owner.Base, "TwinAwake", core.CorePatternId);
    }

    /// <summary>两婴已经共同证道时可收回尚存的心神。归一后改为守关，不再代为反击。</summary>
    internal static bool Unite(ActorExtend owner, bool commit)
    {
        if (Read(owner) is not { Twin: { Share: > 0, United: false } twin, Scars: 0, Stress: < 40 } ||
            TwinReady(owner, twin) is not { Depth: >= 3 } || !owner.HasComponent<Yuanying>() ||
            owner.Base.isFighting() || twin.Replies < 1) return false;
        if (!commit) return true;
        owner.GetComponent<Yuanying>().strength += twin.Share;
        twin.United = true;
        twin.Share = 0;
        owner.MarkCultiwayStatsDirty();
        ResultArt.Show(WaySign.Joined, owner.Base);
        ActorChronicle.Add(owner.Base, "TwinOne", twin.Pattern);
        return true;
    }

    /// <summary>只在真实受伤后借原妖丹独自还手一次。消耗两种力量，遵守同处、敌对、真实所学与发射许可。</summary>
    internal static void Retaliate(ActorExtend owner, Actor enemy)
    {
        if (Read(owner) is not { Twin: { Share: > 0, United: false } twin, Stress: < 62, Scars: 0 } book ||
            book.Pace == WayPace.Rest || !owner.Base.isAlive() || !owner.HasComponent<Yuanying>() ||
            enemy == owner.Base || enemy?.data == null || !enemy.isAlive() ||
            !SkillTargetRelationResolver.IsHostile(owner.Base, enemy) ||
            !FormationSpace.Together(owner.Base, enemy, out var room, out _, out _) || room?.Clock.IsPaused == true ||
            PracticeShares.Today(owner) < twin.Next || TwinReady(owner, twin) is not { Depth: >= 2 } bond) return;
        var port = StoredSpell.Known(owner).Where(x =>
                x.Spell.Role == BasicSpellRole.Attack &&
                x.Spell.TargetMode != Core.Skills.ActiveAbilities.ActiveAbilityTargetMode.Self)
            .OrderBy(x => x.Spell.Cost).ThenBy(x => x.Spell.Id, StringComparer.Ordinal).FirstOrDefault();
        if (port == null) return;
        using var payment = SkillCastPayment.TryBegin(owner,
            new[] { SkillCastResources.Wakan, SkillCastResources.YaoPower },
            SkillCastResourceRequirementMode.AllOf, port.Spell.Cost);
        if (payment == null) return;
        float power = Math.Min(Power(owner, Cultisyses.Xian), Power(owner, Cultisyses.Yao));
        if (!StoredSpell.ReleaseAt(owner.Base, enemy, port.Spell.Id, port.Spell.Cost, OutletMotion.Inner, true,
                power)) return;
        payment.Commit();
        twin.Spell = port.Spell.Id;
        twin.Next = PracticeShares.Today(owner) + 10;
        twin.Replies = Math.Min(100000, twin.Replies + 1);
        var core = owner.GetComponent<YaoCore>();
        core.Stability = Math.Max(0, core.Stability - 2);
        owner.GetComponent<YaoCore>() = core;
        if (core.Stability < 35)
        {
            twin.Broken = Math.Min(100000, twin.Broken + 1);
            ActorChronicle.Add(owner.Base, "TwinSleep", twin.Pattern);
        }

        ResultArt.Show(WaySign.Reply, owner.Base);
        if (twin.Replies == 1) ActorChronicle.Add(owner.Base, "TwinReply", twin.Spell);
    }
}