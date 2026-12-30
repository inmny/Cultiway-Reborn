using System;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>病人仅持有一份待回访的药案。实收来自该丸的实际疗效，不用两次气血差反推。</summary>
public sealed class Treatment
{
    /// <summary>本次投药者、原炼制人和投药者的诊次。</summary>
    public long Physician, Maker;
    public int Number;
    /// <summary>药方及药材来源。</summary>
    public string Formula, Batch;
    /// <summary>该丸恢复量与初次投药前的气血。</summary>
    public float Applied, Before;
    /// <summary>以病人所在地为准，穿门时与余药一起换算。</summary>
    public double ReviewAt, Expires;
    /// <summary>已结案的病历不能重领，已绑定的疗程不能再接第二丸。</summary>
    public bool Closed, Bound;
    /// <summary>人口交接时复制病历。</summary>
    internal Treatment Copy() => (Treatment)MemberwiseClone();
}

/// <summary>先行诊察，再按现有库存选药。医者与病人必须在同一现场才能开药和回访。</summary>
internal static class Clinic
{
    /// <summary>查案不创建新的个人记录。</summary>
    internal static Treatment Chart(ActorExtend person) =>
        person.TryGetComponent(out CultivationPracticeState state) ? state.Visit : null;

    /// <summary>限定为单纯定时疗伤的药，不替旁人决定服用带术或有暗效的丸药。</summary>
    internal static bool Remedy(Entity item) => item.IsAvailable() && item.TryGetComponent(out Elixir pill) &&
        pill.Parts is { Length: > 0 } parts && Array.TrueForAll(parts,
            p => p.Action == DoseAction.Health && p.Moment == EffectMoment.Timed && p.After == 0);

    /// <summary>按实际伤势择急，分值相同沿用稳定人物编号。</summary>
    internal static int Urgency(float life, float maximum, int rank)
    {
        if (!(life > 0 && maximum > 0 && life < maximum)) return 0;
        float ratio = life / maximum;
        if (ratio > .85f && rank < 1) return 0;
        return 1 + (int)((1 - ratio) * 1000);
    }

    /// <summary>未能确认人身或已有在办药案时不再分派。</summary>
    private static int Need(ActorExtend person, int rank)
    {
        if (person.Base.isBaby() || person.Base.isFighting()) return 0;
        var current = Chart(person);
        if (current != null && DoseTrack.Now(person.Base) < current.Expires) return 0;
        var life = SpringHealCast.ReadLife(person.Base);
        return Urgency(life.Current, life.Maximum, rank);
    }

    /// <summary>先查病人自己的药，再用医者随身药，最后向在场且愿意施药的同道求药。</summary>
    private static (ActorExtend holder, Entity pill) Prescription(ActorExtend doctor, ActorExtend patient, int rank)
    {
        Entity Pick(ActorExtend source)
        {
            foreach (var item in source.GetItems())
                if (Remedy(item) && !Autonomy.SupplyOrders.Reserved(item) && Autonomy.Medicine.SafeFor(patient, item)) return item;
            return default;
        }
        var own = Pick(patient);
        if (!own.IsNull) return (patient, own);
        var personal = Pick(doctor);
        if (!personal.IsNull) return (doctor, personal);
        var helper = WayInsight.Near(doctor, p => p != patient && p.Base.hasTrait(ActorTraits.Almoner.id) &&
            !p.Base.isFighting() && SkillTargetRelationResolver.IsFriendly(p.Base, patient.Base) &&
            !Pick(p).IsNull, radius: rank >= 3 ? 6 : 4);
        return helper == null ? default : (helper, Pick(helper));
    }

    /// <summary>每次动作只做一步。复诊只能由原医者认领，跨界或药力尚在时保留未完记录。</summary>
    internal static bool Attend(ActorExtend doctor, ArtStudy note, int rank, bool commit)
    {
        if (!GeneralSettings.EnableElixirSystems) return false;
        int radius = rank >= 3 ? 6 : 4;
        if (note.Target == 0)
        {
            var ill = WayInsight.Near(doctor, p => Need(p, rank) > 0, p => Need(p, rank), radius);
            if (ill == null) return false;
            // 初诊可先于备药。吃过一次缺药的亏，须等附近确有合用之药再受理，免得反复向同一伤者问诊。
            if (note.Missed > 0 && Prescription(doctor, ill, rank).pill.IsNull) return false;
            if (!commit) return true;
            note.Target = ill.Base.id;
            note.Subject = ill.Base.getName();
            note.Begun++;
            note.Due = note.Days + (rank >= 1 ? 1 : 3);
            note.Formula = null;
            ActorChronicle.Add(doctor.Base, "ReadPulse", note.Subject, person: ill.Base);
            ResultArt.Show(PracticeArt.PulseReading, ill.Base, doctor.Base);
            return true;
        }
        var actor = World.world.units.get(note.Target);
        if (actor == null || !actor.isAlive() || !actor.TryGetExtend(out var patient) ||
            !FormationSpace.Together(doctor.Base, actor, out var room, out var a, out var b) ||
            room == null && actor.isInsideSomething() || (a - b).sqrMagnitude > radius * radius ||
            !SkillTargetRelationResolver.IsFriendly(doctor.Base, actor))
        {
            if (commit && note.Days - note.Due >= 30) Miss(note);
            return false;
        }
        double now = DoseTrack.Now(actor);
        if (note.Formula != null)
        {
            var chart = Chart(patient);
            if (chart == null || chart.Physician != doctor.Base.id || chart.Number != note.Begun || chart.Closed || now > chart.Expires)
            {
                if (commit) Miss(note);
                return false;
            }
            if (now < chart.ReviewAt || patient.TryGetComponent(out ElixirCourse active) &&
                active.Tracks.Any(t => t.Physician == chart.Physician && t.Visit == chart.Number)) return false;
            if (!commit) return true;
            Review(doctor, patient, note, chart, rank);
            return true;
        }
        if (Need(patient, rank) == 0)
        {
            if (commit) Miss(note);
            return false;
        }
        var (holder, pill) = Prescription(doctor, patient, rank);
        if (pill.IsNull)
        {
            if (commit && note.Days - note.Due >= 12)
            {
                Miss(note);
                note.Next = note.Days + 30;
            }
            return false;
        }
        float cost = rank >= 2 ? 2 : 4;
        if (doctor.GetCultisys<Xian>().wakan < cost) return false;
        if (!commit) return true;
        using var payment = WakanResourceService.BeginAbility(doctor, cost);
        if (payment == null) return false;
        var dose = pill.GetComponent<Elixir>();
        var visit = new Treatment
        {
            Physician = doctor.Base.id,
            Maker = dose.Maker,
            Number = note.Begun,
            Formula = dose.elixir_id,
            Batch = dose.Batch,
            Before = SpringHealCast.ReadLife(actor).Current,
            ReviewAt = now + 3 * WorldCalendar.DaySeconds,
            Expires = now + 120 + 60 * WorldCalendar.DaySeconds
        };
        var former = Chart(patient);
        patient.GetOrAddComponent<CultivationPracticeState>().Visit = visit;
        if (holder != patient) patient.AddSpecialItem(pill);
        if (!patient.TryConsumeElixir(pill))
        {
            if (!pill.IsNull && holder != patient) holder.AddSpecialItem(pill);
            patient.GetComponent<CultivationPracticeState>().Visit = former;
            return false;
        }
        payment.Commit();
        actor.data.set(Autonomy.Medicine.LastDose, (float)now);
        note.Paid += cost;
        note.Formula = visit.Formula;
        note.Batch = visit.Batch;
        note.Completed++;
        note.Due = note.Days;
        ActorChronicle.Add(doctor.Base, "GiveDose", note.Subject, person: actor);
        ResultArt.Show(PracticeArt.DoseGiven, actor, holder.Base);
        return true;
    }

    /// <summary>未见到病人或药材不足时，只记一次未完。</summary>
    private static void Miss(ArtStudy note)
    {
        note.Missed++;
        note.Clear();
    }

    /// <summary>实效与当前转归分记。重伤、后来自愈和已经给过的药都不能再次领账。</summary>
    private static void Review(ActorExtend doctor, ActorExtend patient, ArtStudy note, Treatment chart, int rank)
    {
        chart.Closed = true;
        note.Reviewed++;
        note.Last = chart.Applied;
        note.Benefit += chart.Applied;
        if (chart.Applied > 0)
        {
            note.Effective++;
            if (World.world.units.get(chart.Maker) is { } alchemist &&
                alchemist.TryGetExtend(out var maker) && FormationSpace.Together(doctor.Base, alchemist, out _, out var from, out var to) &&
                (to - from).sqrMagnitude <= 36 && ArtCourse.Read(maker, CultivateMethods.Furnace.id) is { } author)
            {
                author.Reviewed++;
                author.Effective++;
                author.Benefit += chart.Applied;
                author.Last = chart.Applied;
                ActorChronicle.Add(alchemist, "HearRecovery", note.Subject, person: patient.Base);
            }
        }
        var life = SpringHealCast.ReadLife(patient.Base);
        // 化神以自身真元续脉。与本丸既往入账分开，不能让无效药冒领药功。
        if (rank >= 4 && chart.Applied > 0 && life.Current < life.Maximum)
        {
            using var support = WakanResourceService.BeginAbility(doctor, 8);
            if (support != null)
            {
                float aided = Combat.SkillV4.SpellOperations.Heal(patient.Base, Math.Min(32, life.Maximum * .05f));
                if (aided > 0)
                {
                    support.Commit();
                    note.Paid += 8;
                    note.Aftercare += aided;
                    ActorChronicle.Add(doctor.Base, "MendPulse", note.Subject, person: patient.Base);
                }
            }
        }
        bool improved = life.Current > chart.Before && chart.Applied > 0;
        ActorChronicle.Add(doctor.Base, improved ? "VisitBetter" : "VisitAgain", note.Subject, person: patient.Base);
        ResultArt.Show(improved ? PracticeArt.Recovered : PracticeArt.StillIll, patient.Base, doctor.Base);
        note.Clear();
    }
}
