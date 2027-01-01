using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;


namespace Cultiway.Content;

/// <summary>随身手记。按修法各留一份，实物、药力和正式配方仍由原系统管理。</summary>
public sealed class ArtStudy
{
    /// <summary>实练天数、实收、下次可工作日和当前一段所需的实修日。</summary>
    public double Days, Received, Next, Due;
    /// <summary>手头这一件事的场地、当事人及依据。只存稳定编号。</summary>
    public long Space, Target;
    /// <summary>记录实物批次、方子和经手时的名称。</summary>
    public string Batch, Formula, Subject;
    /// <summary>每一次开始、交付、查验和落空分别计数。查验只认实效。</summary>
    public int Begun, Completed, Reviewed, Effective, Missed;
    /// <summary>累计实效、实际支出的真气和最近一次复查结果。</summary>
    public float Benefit, Paid, Last, Aftercare;
    /// <summary>本人有偿待客与同席招待两位实客的次数。</summary>
    public int Sales, Feasts;
    /// <summary>酒意还会持续到当地哪一日，随易界时间偏移一同换算。</summary>
    public double TipsyUntil;
    /// <summary>交付或中断后放下当前目标，保留上次工作摘要。</summary>
    internal void Clear()
    {
        Target = Space = 0;
        Batch = null;
        Due = 0;
    }
    /// <summary>只为实际照看生灵的门类留一页。</summary>
    public Husbandry Care;
    /// <summary>按实际挂匾分配行坊印信。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public Crafting.TradeHouse House;
    /// <summary>名匠所守的一门手法，由本人携带，外派及入册不换印。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public CraftMemory Craft;
    /// <summary>随个人手记独立复制。</summary>
    internal ArtStudy Copy()
    {
        var copy = (ArtStudy)MemberwiseClone();
        copy.Care = Care?.Copy();
        copy.House = House?.Copy();
        copy.Craft = Craft?.Copy();
        return copy;
    }
}

/// <summary>有实物或生灵可托付的手艺。入门、接手意愿、择徒和同界限制由同一入口处理。</summary>
internal abstract class ArtPractice
{
    /// <summary>自动取料和接手都要本人有意愿。</summary>
    internal abstract ActorTrait Consent { get; }
    /// <summary>从现场和手记取得当前状态。</summary>
    internal abstract string Describe(ActorExtend owner, string key);
    /// <summary>核对原件和领取资格，确认前只读。</summary>
    internal abstract bool Entrust(ActorExtend owner, ArtCourse course, bool commit);
    /// <summary>需要知道交接地点的工序可回报确实接手的人。普通传承仍只执行一次。</summary>
    internal virtual bool EntrustAt(ActorExtend owner,ArtCourse course,bool commit,Action<UnityEngine.Vector2,UnityEngine.Vector2?> place)
        =>Entrust(owner,course,commit);
    /// <summary>四步内优先亲传弟子。接手条件在择人时就检查，不能先摘掉旧主再找人。</summary>
    protected ActorExtend Successor(ActorExtend owner, ArtCourse art, Func<ActorExtend, bool> accepts) =>
        WayInsight.Near(owner, p => p.Base.hasTrait(Consent.id) && p.HasCultisys<Xian>() && !p.Base.isFighting() &&
            CultivateMethods.Active(p)?.Course == art && accepts(p), p => SchoolPractice.Read(p)?.Teacher == owner.Base.id ? 1 : 0);
}

/// <summary>技艺只声明入门、行气和现场动作。共同负责工时、同界、支付时点及个人经历。</summary>
internal sealed class ArtCourse(string key, PracticeLine line, Func<ActorTrait> trait, float cadence,
    PracticeArt.Hand gesture, Func<ActorExtend, ArtStudy, int, bool, bool> work, ArtPractice tradition = null)
    : PracticeCourse(key, line, PracticeEvent.Reflect, trait)
{
    /// <summary>已选行当的常驻与动作配置。</summary>
    internal PracticeArt.Hand Gesture => gesture;
    internal ArtPractice Tradition => tradition;

    /// <summary>无生意时可以内观练习，无成品、无回访和无口碑。</summary>
    internal override bool Independent => true;

    /// <summary>先有一件实绩，或完成三十六日独修。</summary>
    internal override bool Proven(in CultivationPracticeState state) =>
        state.Arts != null && state.Arts.TryGetValue(Key, out var note) &&
        note.Days >= 9 && (note.Completed > 0 || note.Days >= 36);

    /// <summary>九日一周。候火由缓入急，听脉先切后养。各自整周总量相同。</summary>
    internal override float Window(ActorExtend owner, string method, float days) =>
        Cycle(Read(owner, Key)?.Days ?? 0, days, cadence);

    /// <summary>按法门读取，不为旁人分配手记。</summary>
    internal static ArtStudy Read(ActorExtend owner, string key)
    {
        if (owner != null && owner.TryGetComponent(out CultivationPracticeState state) &&
            state.Arts != null && state.Arts.TryGetValue(key, out var note)) return note;
        return null;
    }

    /// <summary>附体和自主工课都走同一入口。一个回执至多做一件事，不给离册居民补工。</summary>
    internal static bool Act(ActorExtend owner, bool commit)
    {
        if (!GeneralSettings.EnableCultibookSystems || owner?.Base == null || !owner.HasCultisys<Xian>() ||
            CultivateMethods.Active(owner)?.Course is not ArtCourse course || Read(owner, course.Key) is not { } notes)
            return false;
        return course.TryWork(owner, notes, commit);
    }

    /// <summary>传器或托付生灵共用附体入口，原操作必须在同处且可行动时提交。</summary>
    internal static bool Pass(ActorExtend owner, bool commit) =>PassAt(owner,commit,null);
    internal static bool PassAt(ActorExtend owner,bool commit,Action<UnityEngine.Vector2,UnityEngine.Vector2?> place) =>
        GeneralSettings.EnableCultibookSystems && owner?.Base != null && owner.HasCultisys<Xian>() && !owner.Base.isFighting() &&
        CultivateMethods.Active(owner)?.Course is ArtCourse { Tradition: not null } course &&
        OpportunityWorld.Station(owner.Base, out _, out _) && course.Tradition.EntrustAt(owner,course,commit,place);

    /// <summary>未结事宜留在原界。异地修炼满一个月才放弃旧约，不许在另一界假报完工。</summary>
    private bool TryWork(ActorExtend owner, ArtStudy note, bool commit)
    {
        if (note.Days + 1e-5 < note.Next || note.Days + 1e-5 < note.Due || owner.Base.isFighting() ||
            !OpportunityWorld.Station(owner.Base, out var land, out _)) return false;
        if (note.Target > 0 && note.Space != land.Id)
        {
            if (commit && note.Days - note.Due >= 30)
            {
                note.Missed++;
                note.Clear();
                ResultArt.Show(gesture.Lost, owner.Base);
            }
            return false;
        }
        int rank = owner.GetCultisys<Xian>().CurrLevel;
        if (!commit) return work(owner, note, rank, false);
        note.Next = note.Days + (rank >= 1 ? 1 : 2);
        // 真正记为落空的工序才会裂印。只读预览、等料、候火、无钱等可继续的等待不算失手。
        int misses = note.Missed, completed=note.Completed, effective=note.Effective;
        bool acted = work(owner, note, rank, true);
        if (!acted && note.Missed > misses) ResultArt.Show(gesture.Lost, owner.Base);
        if (note.Missed>misses || note.Completed>completed || note.Effective>effective)
            Ways.Work(owner,Key,note.Missed==misses);
        if (note.Target > 0) note.Space = land.Id;
        else if (!acted) note.Next = Math.Max(note.Next, note.Days + 6);
        return acted;
    }

    /// <summary>只收取本次真正练完的时长。姿态与工作均从这次回执派生。</summary>
    internal override void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source)
    {
        if (!(days > 0) || !(gain > 0) || !OpportunityWorld.Station(owner.Base, out _, out _)) return;
        var pages = owner.GetOrAddComponent<CultivationPracticeState>().Arts ??= new();
        if (!pages.TryGetValue(Key, out var note)) pages[Key] = note = new ArtStudy();
        double old = note.Days;
        note.Days += days;
        note.Received += gain;
        Systems.Render.RealmDisplayRenderSystem.Exert(owner.Base);
        if (old == 0 || (long)(old / 9) != (long)(note.Days / 9))
            ResultArt.Show(gesture.Study, owner.Base);
        if (owner.Base.hasTrait((tradition?.Consent ?? ActorTraits.Almoner).id) && CultivateMethods.Active(owner) == method)
            TryWork(owner, note, true);
    }
}
