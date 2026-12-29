using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Cultiway.Const;

namespace Cultiway.Content;

/// <summary>功课的合练规则。境界决定能接几次、能听多远，实际扣血仍由伤害系统负责。</summary>
internal sealed class PracticeResponse(int entry, int reach, float share)
{
    /// <summary>有余韵的第一境可以接一次，此后逐境多留一次。</summary>
    internal int Capacity(int level) => Math.Clamp(level - entry + 1, 0, 3);

    /// <summary>离体以后多听一处，更高一境可借当地外声传得更远。</summary>
    internal int Radius(int level) => reach * Capacity(level);

    /// <summary>先看本人愿意承担的比例，再看实际气血。不得主动献出最后一点生命。</summary>
    internal float Offer(int level, float damage, int health) =>
        (float)Math.Floor(Math.Min(health * .12f, damage * share * (1 + (Capacity(level) - 1) * .5f)));

    /// <summary>只认现场还在主修的本人。入门前的闲演、失传、换书和旧档空记录不接手。</summary>
    internal static bool Current(ActorExtend owner, out RhythmStudy playing)
    {
        playing = null;
        if (!GeneralSettings.EnableCultibookSystems || owner?.Base == null || !owner.TryGetComponent(out CultivationPracticeState practice) ||
            practice.rhythm is not { Heard: > 0 } study || !owner.HasCultisys<Xian>() ||
            CultivateMethods.Active(owner)?.id != study.Method) return false;
        playing = study;
        return true;
    }

    /// <summary>仅真实伤损打断。重伤散尽余韵，再次受伤只延长到应有的恢复期。</summary>
    internal static void Interrupt(ActorExtend owner, BaseSimObject attacker, float lost,
        ElementComposition composition, AttackType kind)
    {
        if (lost <= 0 || !Current(owner, out var study) || !owner.Base.isAlive()) return;
        float ratio = lost / Math.Max(1, owner.Base.getMaxHealth());
        if (ratio < .005f && lost < 25) return;
        bool broken = ratio >= .1f;
        int level = owner.GetCultisys<Xian>().CurrLevel;
        double duration = broken ? study.Period : study.Period / (level == 0 ? 2d : 3d);
        if (broken) study.Reserve = 0;
        if (duration <= study.Recovery) return;
        SchoolPractice.Doubt(owner,"Startle");
        if (SchoolPractice.Remedy(owner,"Startle",1)>0) duration=Math.Max(study.Recovery,duration*.5);
        study.Recovery = duration;
        study.Shocks++;
        ResultArt.Show(broken ? PracticeArt.Break : PracticeArt.Startle, owner.Base);
    }

    /// <summary>两人都明确同意，或默许同门及道侣。主动独修随时生效。</summary>
    private static bool Agrees(ActorExtend a, RhythmStudy left, ActorExtend b, RhythmStudy right)
    {
        if (left.Choice < 0 || right.Choice < 0) return false;
        return left.Choice > 0 && right.Choice > 0 || a.Base.lover == b.Base ||
            a.sect != null && a.sect == b.sect;
    }

    /// <summary>近处可以直接应和。远处的两端都须有真实外声，最高境也能借水势。</summary>
    private static bool Carries(Actor actor, PracticeRhythm rhythm, bool water)
    {
        SiteAspect terrain = rhythm.Landscape | (water ? SiteAspect.Water : 0);
        var worlds = ModClass.I.SubWorldManager;
        if (!worlds.IsAway(actor))
            return actor.current_tile is { } tile && (rhythm.Overtone(null, tile) > 0 || CultivationField.Quality(tile, terrain) > 0);
        return worlds.TryGetVisitor(actor.id, out long roomId, out long local) &&
            worlds.TryGet(roomId, out var room) && room.TryGetActor(local, out var entity) &&
            CultivationField.LocalQuality(room.Grid, entity.GetComponent<SubWorldMovement>().CurrentTileIndex, terrain) > 0;
    }

    /// <summary>只在确有余伤时，从当场有限候选中选最近的一位，等距按身份排定。不缓存跨界搭档。</summary>
    private ActorExtend Partner(ActorExtend owner, RhythmStudy study, BaseSimObject attacker)
    {
        var self = owner.Base;
        var worlds = ModClass.I.SubWorldManager;
        if (!FormationSpace.Together(self, self, out var room, out _, out _) || room?.Clock.IsPaused == true)
            return null;
        var rhythm = CultivateMethods.Active(owner).Rhythm;
        ActorExtend best = null;
        float distance = float.MaxValue;
        void Consider(Actor other)
        {
            if (other?.data == null || other == self || other == attacker || !other.isAlive() || !other.hasHealth() ||
                !other.TryGetExtend(out var candidate) || !Current(candidate, out var voice) ||
                voice.Method != study.Method || voice.Recovery > 0 || voice.Reserve < 1 ||
                !Agrees(owner, study, candidate, voice) || !SkillTargetRelationResolver.IsFriendly(self, other) ||
                !FormationSpace.Together(self, other, out _, out var a, out var b)) return;
            int range = Radius(candidate.GetCultisys<Xian>().CurrLevel);
            float d = (a - b).sqrMagnitude;
            if (range == 0 || d > range * range || d > distance || d == distance && best?.Base.id < other.id) return;
            if (d > reach * reach && (!Carries(self, rhythm, range == 3 * reach) ||
                !Carries(other, rhythm, range == 3 * reach))) return;
            best = candidate;
            distance = d;
        }
        int examined = 0;
        if (room == null)
        {
            foreach (Actor other in Finder.getUnitsFromChunk(self.current_tile, 2, reach * 3 + 1))
            {
                if (++examined > 64) break;
                Consider(other);
            }
        }
        else
        {
            foreach (var visitor in worlds.GetVisitors(room))
            {
                if (++examined > 64) break;
                Consider(visitor.Actor);
            }
        }
        return best;
    }

    /// <summary>受惊的人确已重新行功时方能扶稳。每次受惊限一次，只缩短剩余工时。</summary>
    internal void Assist(ActorExtend owner, RhythmStudy study)
    {
        if (study.Choice < 0 || study.Helped == study.Shocks || owner.GetMainCultibook() == null) return;
        var source = Partner(owner, study, null);
        if (source == null || !Current(source, out var voice)) return;
        voice.Reserve--;
        study.Helped = study.Shocks;
        study.Recovery = Math.Max(0, study.Recovery - study.Period / 6d);
        ResultArt.Show(PracticeArt.Duet, owner.Base, source.Base);
    }

    /// <summary>先由承接者面对同一伤害。免疫、护盾不足或未支付的部分全部留给受击者，反应伤不回传。</summary>
    internal static void Transfer(ActorExtend owner, BaseSimObject attacker, ElementComposition composition,
        AttackType kind, ref float damage)
    {
        if (damage < 3 || DamageResolutionContext.IsReaction ||
            kind is AttackType.Age or AttackType.Divine or AttackType.Metamorphosis ||
            !Current(owner, out var study) || study.Choice < 0 || study.Recovery > 0 ||
            owner.GetMainCultibook()?.GetCultivateMethod()?.Rhythm?.Response is not { } rule) return;
        var partner = rule.Partner(owner, study, attacker);
        if (partner == null || !Current(partner, out var voice)) return;
        float offered = rule.Offer(partner.GetCultisys<Xian>().CurrLevel, damage, partner.Base.getHealth());
        if (offered < 1) return;
        float paid = ActionSimulation.PayShare(partner, attacker, composition, kind, offered, out _);
        if (paid <= 0) return;
        damage -= paid;
        voice.Reserve = Math.Max(0, voice.Reserve - 1);
        voice.Borne += paid;
        study.Relieved += paid;
        ResultArt.Show(PracticeArt.Duet, partner.Base, owner.Base);
    }
}
