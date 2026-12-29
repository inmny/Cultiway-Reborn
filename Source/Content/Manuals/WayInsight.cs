using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>只随本人保存的见闻。不存场景、对手、阵器或地块引用。</summary>
public sealed class InquiryNotes
{
    /// <summary>自己证成的取舍来源、听来的来源、为双方留生的实证及反例。</summary>
    public int Sources, Hints, Openings, Failures;
    /// <summary>残局的两次选择、实修日与本人的对局数。</summary>
    public int Games, Shared;
    public double Study, Pending;
    /// <summary>行脚的最后落点和此处已用日数。换界不连线。</summary>
    public long Space;
    public int X, Y, Legs;
    public double Stay, Journey;
    /// <summary>复思用时、实收、实际以气护身的花费。</summary>
    public double Review, Received, Spent;
    /// <summary>最近一次亲证的代价、保全与反事实。原物品只在其原系统中存放。</summary>
    public int Last, Cost, Kept, Otherwise;
    internal InquiryNotes Copy() => (InquiryNotes)MemberwiseClone();
}

/// <summary>只标明亲历的出处，判定不读取职业、书名或境界。</summary>
[Flags]
internal enum ExperienceSite { Board = 1, Grove = 2, Array = 4 }

/// <summary>两种真实可行的选择。只认已经主动付出的代价和事后的结果。</summary>
internal readonly struct Decision(int cost, int kept, int otherwise, bool chosen, bool bothLive = false)
{
    internal readonly int Cost=cost, Kept=kept, Otherwise=otherwise;
    internal readonly bool Chosen=chosen, BothLive=bothLive;
    internal bool Preserved => Chosen && Cost > 0 && Kept > Otherwise && Kept > 0;
    internal bool Passage => Chosen && BothLive && Cost > 0 && Kept > 0;
}

/// <summary>先由各场地交割，再从亲手作过的选择中找共同的道理。</summary>
internal static class WayInsight
{
    internal static InquiryNotes Read(ActorExtend owner) =>
        owner.TryGetComponent(out CultivationPracticeState state) ? state.inquiry : null;
    internal static InquiryNotes Write(ActorExtend owner) =>
        owner.GetOrAddComponent<CultivationPracticeState>().inquiry ??= new InquiryNotes();

    internal static void Resolve(ActorExtend owner, ExperienceSite site, Decision result)
    {
        if (!result.Chosen) return;
        var notes = Write(owner);
        notes.Last = (int)site;
        notes.Cost = result.Cost;
        notes.Kept = result.Kept;
        notes.Otherwise = result.Otherwise;
        if (result.Passage)
        {
            if (++notes.Openings == 1) ActorChronicle.Add(owner.Base,"LeavePassage");
            return;
        }
        if (!result.Preserved)
        {
            if (++notes.Failures == 1) ActorChronicle.Add(owner.Base,"FailedChoice");
            return;
        }
        if ((notes.Sources & (int)site) == 0)
        {
            ActorChronicle.Add(owner.Base,"Preserve"+site);
            notes.Sources |= (int)site;
        }
    }

    /// <summary>提问时才取近邻，越界、敌对和离册者不能传授或代落子。</summary>
    internal static ActorExtend Near(ActorExtend owner, Func<ActorExtend,bool> accepts, Func<ActorExtend,int> score = null,int radius=4)
    {
        var actor = owner.Base;
        if (!FormationSpace.Together(actor,actor,out var room,out _,out _) || room?.Clock.IsPaused == true) return null;
        // 访客在主图会被收进建筑，不能拿这个停放标记判断当地是否在场。
        if (room == null && actor.isInsideSomething()) return null;
        ActorExtend first = null;
        int best = int.MinValue;
        void Consider(Actor other)
        {
            if (other == null || other == actor || !other.isAlive() ||
                room == null && other.isInsideSomething() || !other.TryGetExtend(out var member) ||
                !FormationSpace.Together(actor,other,out var same,out var a,out var b) || same != room ||
                (a-b).sqrMagnitude > radius*radius || !SkillTargetRelationResolver.IsFriendly(actor,other) || !accepts(member)) return;
            int value = score?.Invoke(member) ?? 0;
            if (first == null || value > best || value == best && other.id < first.Base.id)
            {
                first = member;
                best = value;
            }
        }
        int limit = 40;
        if (room == null)
        {
            foreach (var nearby in Finder.getUnitsFromChunk(actor.current_tile,1,radius+1))
            {
                if (--limit < 0) break;
                Consider(nearby);
            }
        }
        else foreach (var person in ModClass.I.SubWorldManager.GetVisitors(room))
        {
            if (--limit < 0) break;
            Consider(person.Actor);
        }
        return first;
    }

    /// <summary>异业当面相授仅保留本人尚未证成的线索。</summary>
    internal static void CopyHints(ActorExtend student, ActorExtend teacher)
    {
        int hint=(Read(teacher)?.Sources ?? 0) & ~(Read(student)?.Sources ?? 0);
        if (hint!=0) Write(student).Hints|=hint;
    }

    /// <summary>口述只添猜想。只有自己在另一行证成，才懂得两事相通。</summary>
    internal static bool Discuss(ActorExtend owner, bool commit)
    {
        var old = Read(owner);
        int known = (old?.Hints ?? 0) | (old?.Sources ?? 0);
        var teacher = Near(owner, candidate => ((Read(candidate)?.Sources ?? 0) & ~known) != 0);
        if (teacher == null) return false;
        if (!commit) return true;
        CopyHints(owner,teacher);
        ResultArt.Show(PracticeArt.TeachWay,owner.Base,teacher.Base);
        ActorChronicle.Add(owner.Base,"HearWay",teacher.Base.getName(),person:teacher.Base);
        return true;
    }

    internal static bool Connected(InquiryNotes n) =>
        n.Sources != 0 && (n.Hints & ~n.Sources) != 0 || (n.Sources & (n.Sources-1)) != 0;

    /// <summary>舍气保身和留一线都要有真气。反应伤不得重复应对，不能借口述所得挡伤。</summary>
    internal static void Guard(ActorExtend owner, BaseSimObject attacker, ElementComposition composition,
        AttackType kind, ref float damage)
    {
        if (damage < 4 || DamageResolutionContext.IsReaction ||
            kind is AttackType.Divine or AttackType.Age or AttackType.Metamorphosis ||
            Read(owner) is not { } note || !owner.HasCultisys<Xian>()) return;
        float hp = owner.Base.getHealth();
        float price = Connected(note) ? .75f : 1;
        int limit = (int)Math.Floor(Math.Min(damage*.25f,owner.GetCultisys<Xian>().wakan/price));
        int necessary = (int)Math.Ceiling(damage-hp+1);
        int paid = note.Openings > 0 && necessary > 0 && necessary <= limit ? necessary :
            note.Sources != 0 && damage >= hp*.1f ? limit : 0;
        if (paid <= 0 || !WakanResourceService.TrySpend(owner,paid*price)) return;
        note.Spent += paid*price;
        damage -= paid;
        ResultArt.Show(PracticeArt.KeepWay,owner.Base);
    }
}
