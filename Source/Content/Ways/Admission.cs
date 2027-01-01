using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>军中觉醒仍要求服役及身体条件。修士至少要筑基且愿习武，不能在出生时随灵根送一套斗气。</summary>
    internal static bool CanDrill(ActorExtend member)
    {
        var actor = member.Base;
        return ProgressionService.CanPractice(member) && !member.HasCultisys<Knight>() &&
               Cultisyses.GetAvailableCultisysIds(member).Contains(nameof(Knight)) &&
               (!member.TryGetComponent(out Xian adept) || adept.level >= 1 && actor.hasWeapon() &&
                   (actor.is_profession_warrior || actor.is_profession_leader || actor.is_profession_king));
    }

    /// <summary>跨门需要真实传授。未选时保留一份未结课业，读档后仍认原师。</summary>
    internal static bool Seek(ActorExtend owner, BaseCultisysAsset target)
    {
        if (owner == null || target != null && (target.IsOwnedBy(owner) || Primary(owner) == null)) return false;
        if (target == null && Read(owner) == null) return true;
        var book = Write(owner);
        book.Wish = target?.id;
        return true;
    }

    /// <summary>只在原本就要换工或完成操练的时点找人。候选来自同界近处的访师入口。</summary>
    internal static void Visit(ActorExtend owner)
    {
        var a = owner.Base;
        if (!a.asset.civ || a.isBaby() || a.has_attack_target || !a.isAlive()) return;
        var book = Read(owner);
        if (book is { CanWrite: true } && PracticeShares.Today(owner) >= book.NextBook && !a.isFighting())
        {
            book.NextBook = PracticeShares.Today(owner) + 30;
            WriteBook(owner, true);
        }

        var target = ProgressionService.GetRegistered(book?.Wish ?? book?.Lesson);
        if (target == null)
        {
            if (!a.hasTrait(ActorTraits.Seeker.id)) return;
            if (owner.HasCultisys<Knight>() && !owner.HasCultisys<Xian>() && owner.HasElementRoot())
                target = Cultisyses.Xian;
            else if (owner.HasCultisys<Xian>() && !owner.HasCultisys<Knight>() && a.hasWeapon())
                target = Cultisyses.Knight;
            else if (!owner.HasCultisys<Magic>() && owner.HasElementRoot()) target = Cultisyses.Magic;
        }

        if (target == null || target.IsOwnedBy(owner) || target == Cultisyses.Yao || Primary(owner) == null ||
            (book?.NextLesson ?? 0) > PracticeShares.Today(owner)) return;
        var elder = WayInsight.Near(owner, other => CanTeach(owner, other, target, false),
            other => target.GetCurrentLevel(other), 5);
        if (elder != null) Listen(owner, elder, target);
    }

    /// <summary>灵兽用自己的工作时段打坐或冥想，斗气来自随契主的实际操练。</summary>
    internal static string NextOutside(ActorExtend owner)
    {
        int best = int.MinValue;
        string next = null;
        if (owner.TryGetComponent(out Xian xian) && xian.wakan < owner.Base.stats[BaseStatses.MaxWakan.id] - .1f)
        {
            best = Preference(owner, Cultisyses.Xian);
            if (best > -100) next = CultivateMethods.Active(owner).GetBehaviourJobId?.Invoke(owner);
        }

        if (owner.TryGetComponent(out Magic magic) && magic.spirit < owner.Base.stats[BaseStatses.MaxSpirit.id] - .1f &&
            Preference(owner, Cultisyses.Magic) > Math.Max(-100, best)) next = ActorJobs.MagicCultivator.id;
        return next;
    }

    /// <summary>原契约实付过供养才有这次听经机会。妖力不足时不能割血授予人身。</summary>
    internal static void Exchange(ActorExtend keeper, ActorExtend pet)
    {
        if (SpiritBond.Other(keeper.Base) != pet.Base || !SpiritBond.IsKeeper(keeper.Base) ||
            !ProgressionService.CanPractice(keeper) || !ProgressionService.CanPractice(pet)) return;
        if (pet.HasCultisys<Knight>() && keeper.HasCultisys<Knight>() && Preference(pet, Cultisyses.Knight) > -100 &&
            keeper.GetCultisys<Knight>().vigor >= 3 &&
            FormationSpace.Together(keeper.Base, pet.Base, out var room, out var a, out var b) &&
            (a - b).sqrMagnitude <= 25 && room?.Clock.IsPaused != true)
        {
            var book = Read(pet);
            if (book != null && PracticeShares.Today(pet) >= book.NextLesson)
            {
                book.NextLesson = PracticeShares.Today(pet) + 30;
                keeper.GetCultisys<Knight>().vigor -= 3;
                ref var student = ref pet.GetCultisys<Knight>();
                float max = pet.Base.stats[BaseStatses.MaxVigor.id];
                student.vigor = Math.Min(max, student.vigor + max * .05f);
                student.practice.Record(student.level, .5f);
                Practised(pet, Cultisyses.Knight, .5f);
                return;
            }
        }

        var desire = Read(keeper)?.Wish;
        if (!keeper.HasCultisys<Yao>() && (desire == Cultisyses.Yao.id ||
                                           desire == null && keeper.Base.hasTrait(ActorTraits.BeastHeart.id) &&
                                           keeper.Base.hasTrait(ActorTraits.Seeker.id)))
        {
            if (Listen(keeper, pet, Cultisyses.Yao)) return;
        }

        if (!keeper.Base.hasTrait(ActorTraits.OpenSource.id) && !pet.Base.hasTrait(ActorTraits.Seeker.id) &&
            Read(pet)?.Wish == null) return;
        var target = ProgressionService.GetRegistered(Read(pet)?.Wish) ?? Primary(keeper);
        if (target != null && target != Cultisyses.Yao && !target.IsOwnedBy(pet)) Listen(pet, keeper, target);
    }

    /// <summary>双方仍是本人、同界在场且有意愿。弟子要有自己的底子，师父要有能真正交付的资源。</summary>
    private static bool CanTeach(ActorExtend pupil, ActorExtend mentor, BaseCultisysAsset path, bool bound)
    {
        var a = pupil.Base;
        var b = mentor.Base;
        if (!ProgressionService.CanPractice(pupil) || !ProgressionService.CanPractice(mentor) ||
            a == b || !a.isAlive() || !b.isAlive() || a.isBaby() || b.isBaby() || a.has_attack_target ||
            b.has_attack_target ||
            a.is_unconscious || b.is_unconscious || a.isFighting() || b.isFighting() ||
            !FormationSpace.Together(a, b, out var room, out var from, out var to) || (from - to).sqrMagnitude > 25 ||
            (room == null ? a.isInsideSomething() || b.isInsideSomething() : room.Clock.IsPaused || room.Evacuating) ||
            path.IsOwnedBy(pupil) || path.GetCurrentLevel(mentor) < 1 ||
            pupil.HasComponent<YaoTribulation>() || mentor.HasComponent<YaoTribulation>() ||
            YaoNirvanaService.CapturePhase(pupil).HasValue ||
            YaoNirvanaService.CapturePhase(mentor).HasValue) return false;
        if (!bound && (!SkillTargetRelationResolver.IsFriendly(a, b) ||
                       !b.hasTrait(ActorTraits.OpenSource.id) && pupil.GetMaster() != b)) return false;
        var own = Primary(pupil);
        if (own == null || own.GetCurrentLevel(pupil) < 1 || Read(pupil)?.Scars > 0) return false;
        if (path == Cultisyses.Yao)
        {
            if (!bound || !a.asset.civ || pupil.HasComponent<YaoBody>() || !SpiritBond.IsKeeper(a) ||
                !mentor.TryGetComponent(out Yao donor) || donor.BodyStability < 60 ||
                !mentor.HasComponent<YaoBody>()) return false;
        }
        else if (path == Cultisyses.Knight)
        {
            if (!a.asset.civ && !bound || a.asset.civ && (!a.hasWeapon() ||
                                                          !Cultisyses.GetAvailableCultisysIds(pupil).Contains(path.id)))
                return false;
        }
        else if (!pupil.HasElementRoot()) return false;

        var energy = Reservoir(path);
        return energy != null && energy.IsAvailable(mentor) && energy.ReadAmount(mentor) >= 3;
    }

    /// <summary>三次同师指点，间隔一个本地月。前两次只听口诀，末次建成实际身体或获得入门。没有升阶奖励。</summary>
    internal static bool Listen(ActorExtend pupil, ActorExtend mentor, BaseCultisysAsset path)
    {
        var bound = SpiritBond.Other(pupil.Base) == mentor.Base;
        if (!CanTeach(pupil, mentor, path, bound)) return false;
        double day = PracticeShares.Today(pupil);
        var old = Read(pupil);
        if (old != null && (old.NextLesson > day ||
                            old.Studies.Count >= StudyLimit && old.Find(path.id) == null)) return false;
        int heard = old != null && old.Guide == mentor.Base.id && old.Lesson == path.id ? old.Heard : 0;
        if (heard == 2)
        {
            bool opened = path == Cultisyses.Xian ? Cultisyses.AdmitXian(pupil, true) :
                path == Cultisyses.Magic ? Cultisyses.AdmitMagic(pupil, true) :
                path == Cultisyses.Knight ? Cultisyses.TrainKnight(pupil, bound) :
                path == Cultisyses.Yao && Graft(pupil, mentor);
            if (!opened) return false;
        }

        Reservoir(path).SpendAmount(mentor, 3);
        var book = Write(pupil);
        book.NextLesson = day + 30;
        book.Guide = mentor.Base.id;
        book.Lesson = heard == 2 ? null : path.id;
        book.Heard = heard == 2 ? 0 : heard + 1;
        if (heard == 2)
        {
            if (book.Wish == path.id) book.Wish = null;
            Credit(book, path.id, 0).Teacher = mentor.Base.id;
            ActorChronicle.Add(pupil.Base, "WayOpened", path.GetName(), person: mentor.Base);
            ActorChronicle.Add(mentor.Base, "WayTaught", path.GetName(), person: pupil.Base);
        }
        else if (heard == 0) ActorChronicle.Add(pupil.Base, "WayHeard", path.GetName(), person: mentor.Base);

        ResultArt.Show(PracticeArt.TeachWay, pupil.Base, mentor.Base);
        return true;
    }

    /// <summary>按化形时的兼容规则各取必需位置的初阶器官。供血者失去稳定度，受者保留本来的文明身份。</summary>
    private static bool Graft(ActorExtend pupil, ActorExtend mentor)
    {
        if (!mentor.GetComponent<YaoBody>().TryGetActiveForm(out var source)) return false;
        var human = new YaoFormRecord
            { BodyPlanId = YaoHumanFormService.HumanBodyPlanId, MorphId = YaoHumanFormService.HumanMorphId };
        var parts = new System.Collections.Generic.List<YaoOrganRecord>();
        foreach (var organ in YaoHumanFormService.RetainCompatibleOrgans(source))
        {
            if (Libraries.Manager.CreatureBodySlotLibrary.get(organ.SlotId)?.Required != true ||
                parts.Exists(s => s.SlotId == organ.SlotId)) continue;
            var seed = organ;
            seed.Rank = 1;
            seed.Origin = YaoOrganOrigin.BloodlineExpressed;
            if (YaoFormPlanService.IsOrganAllowedInForm(seed.OrganId, seed.SlotId, human, new[] { seed }))
                parts.Add(seed);
        }

        human.Organs = parts.ToArray();
        if (!CreatureCompositions.Services.CreaturePhenotypeCompiler.TryGetOrCompile(
                YaoFormPlanService.CreatePlan(human), out _)) return false;
        if (!YaoFormPlanService.TryCreateTrueForm(pupil, human.BodyPlanId, human.MorphId, human.Organs))
        {
            if (pupil.HasComponent<YaoBody>()) pupil.E.RemoveComponent<YaoBody>();
            return false;
        }

        pupil.NewCultisys(Cultisyses.Yao);
        ref var donor = ref mentor.GetCultisys<Yao>();
        donor.BodyStability -= 12;
        pupil.GetCultisys<Yao>().BodyStability = Math.Min(60, donor.BodyStability);
        pupil.MarkCultiwayStatsDirty();
        return true;
    }

    /// <summary>切换世界只移动原点，不改变待课的时长。</summary>
    internal static void Shift(ActorExtend owner, double delta)
    {
        if (Read(owner) is not { } book) return;
        if (book.Guide > 0) book.NextLesson += delta;
        if (book.Twin != null) book.Twin.Next += delta;
        if (book.CanWrite) book.NextBook += delta;
    }
}