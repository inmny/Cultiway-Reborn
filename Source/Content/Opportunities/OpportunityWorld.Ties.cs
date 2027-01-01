using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>亲授时锁定一份分念。记录已付数而不保存另一份可花的余额。</summary>
    internal sealed class Tie
    {
        /// <summary>出资者与受教者的永久身份。</summary>
        public long Sponsor, Pupil;
        /// <summary>立约书版。</summary>
        public string Book;
        /// <summary>实际分润方向。</summary>
        public PledgeRight Right;
        /// <summary>订立时锁定的最高比例。</summary>
        public float Fraction;
        /// <summary>实际移交的感悟、气运，按原单位分别累计。</summary>
        public float Insight, Luck;
        /// <summary>上次发生代付时被帮助者的正式机会号。</summary>
        public long Last = -1;
    }

    /// <summary>每个受教者只存一份活约。卷册、遗府和个人档案不再复制关系。</summary>
    public Dictionary<long, Tie> Ties = new();
    /// <summary>每位授业者最多维持一个活种，按受教者反查的同一对象。</summary>
    [JsonIgnore] internal readonly Dictionary<long, Tie> Sponsors = new();

    /// <summary>读档验证两端身份与付款范围，拒绝循环或重复占用。</summary>
    private void IndexLinks()
    {
        Sponsors.Clear();
        foreach (var pair in Ties)
        {
            var link = pair.Value;
            if (link == null || link.Pupil != pair.Key || link.Pupil <= 0 || link.Sponsor <= 0 ||
                Ties.ContainsKey(link.Sponsor) || Sponsors.ContainsKey(link.Sponsor) ||
                string.IsNullOrEmpty(link.Book) || link.Right is not (PledgeRight.Tithe or PledgeRight.Assure) ||
                link.Fraction is not (> 0 and < 1) || link.Insight is not (>= 0 and <= 4) ||
                link.Luck is not (>= 0 and <= 12) || link.Last < -1)
                throw new InvalidDataException("亲授关系冲突或收支无效 " + pair.Key);
            Sponsors.Add(link.Sponsor, link);
        }
    }

    /// <summary>同一版本亲授有成才允许出资。书只说明办法，不能自行夺取读者所得。</summary>
    internal bool Initiate(ActorExtend teacher, ActorExtend student, string key)
    {
        var book = teacher.GetMainCultibook();
        if (!GeneralSettings.EnableCultibookSystems || book?.id != key ||
            book.Clause is not { Pledge: PledgeRight.Tithe or PledgeRight.Assure } clause) return false;
        long master = teacher.Base.id, pupil = student.Base.id;
        if (master == pupil || Ties.ContainsKey(pupil) || Sponsors.ContainsKey(master) ||
            Ties.ContainsKey(master) || Sponsors.ContainsKey(pupil) || !Near(teacher.Base, student.Base) ||
            !Operates(teacher, book) || !Operates(student, book) ||
            !ManualTraining.TryFlow(student, out var notes, out _) || notes.Current.Exposed ||
            (teacher.TryGetComponent(out ArtifactLoadoutState load) ? load.used_threads : 0) >=
            DivineSenseBudgetService.Resolve(teacher).AvailableArtifactThreads ||
            !WakanResourceService.TrySpend(teacher, 5)) return true;
        var link = new Tie { Sponsor = master, Pupil = pupil, Right = clause.Pledge, Book = key, Fraction = clause.Fraction };
        Ties.Add(pupil, link);
        Sponsors.Add(master, link);
        notes.Energy = Math.Min(8 + 4 * student.GetMainCultibook().Pattern.Lines.Length, notes.Energy + 2);
        if (teacher.HasEquippedArtifacts()) ArtifactLoadoutPlanner.Refresh(teacher, false, 0);
        RecordTie(link, student.Base, link.Right == PledgeRight.Assure ? "Underwrite" : "Seeded");
        ResultArt.Show(link.Right == PledgeRight.Assure ? PracticeArt.Vow : PracticeArt.Seed, student.Base, teacher.Base);
        return true;
    }

    /// <summary>活约只在本地接触，不能借停放坐标隔界扣取。</summary>
    private static bool Near(Actor left, Actor right) => left != null && right != null && left.isAlive() && right.isAlive() &&
        left.hasHealth() && right.hasHealth() && FormationSpace.Together(left, right, out _, out var a, out var b) &&
        (a - b).sqrMagnitude <= 36;

    /// <summary>活约双方仍须实际运转原篇。只知旧本不能继续受益。</summary>
    private static bool Operates(ActorExtend owner, CultibookAsset book) =>
        owner.HasCultisys<Xian>() && owner.TryGetComponent(out ActorCultibookState state) &&
        state.MainCultibook == book && new ManualFlow(owner, book, state, book).IncludesClause;

    /// <summary>核对永久身份、同场位置、分念和版本。托管期间禁止访问虚拟人物。</summary>
    private static bool Connected(Tie link, out ActorExtend teacher, out ActorExtend pupil)
    {
        teacher = pupil = null;
        var a = World.world.units.get(link.Sponsor);
        var b = World.world.units.get(link.Pupil);
        if (!GeneralSettings.EnableCultibookSystems || !Near(a, b) ||
            !a.TryGetExtend(out teacher) || !b.TryGetExtend(out pupil)) return false;
        var book = teacher.GetMainCultibook();
        return book?.id == link.Book && Operates(teacher, book) && Operates(pupil, book) &&
            DivineSenseBudgetService.Resolve(teacher).TotalThreadCapacity > 0;
    }

    /// <summary>只分尚可实际增加的感悟，不从已封顶的练功或回响取第二份。</summary>
    internal float Apportion(ActorExtend student, ActorCultibookState state, ManualStudy study, float earned)
    {
        if (earned <= 0 || Ties.Count == 0 || !Ties.TryGetValue(student.Base.id, out var link) ||
            link.Right != PledgeRight.Tithe || state.MainCultibookId != link.Book ||
            !Connected(link, out var teacher, out _) || !ManualTraining.TryFlow(teacher, out var notes, out _)) return 0;
        var target = notes.Current;
        float take = Math.Min(Math.Min(earned * link.Fraction, 4 - link.Insight), 100 - target.Insight);
        if (take <= 0) return 0;
        target.Insight += take;
        link.Insight += take;
        ResultArt.Show(PracticeArt.Tithe, teacher.Base, student.Base);
        return take;
    }

    /// <summary>主动担厄只由担保人发起，原契、距离与所在世界沿用亲授复核。</summary>
    internal ActorExtend WardOf(ActorExtend sponsor) =>
        Sponsors.TryGetValue(sponsor.Base.id,out var link) && link.Right==PledgeRight.Assure &&
        Connected(link,out _,out var pupil) ? pupil : null;

    /// <summary>结清实际改判后的个人净价。多人抽签中代付者不重抽、不增序号。</summary>
    internal float CoPay(ActorExtend recipient, FortuneUse use, long sequence, float cost)
    {
        if (cost <= 0 || Ties.Count == 0 ||
            use is not (FortuneUse.Breakthrough or FortuneUse.Inherit or FortuneUse.Survival or FortuneUse.Contest)) return 0;
        long id = recipient.Base.id;
        bool beneficiary = Ties.TryGetValue(id, out var link);
        if (!beneficiary && !Sponsors.TryGetValue(id, out link) || beneficiary != (link.Right == PledgeRight.Assure) ||
            sequence <= link.Last || !Connected(link, out var teacher, out var pupil)) return 0;
        var payer = beneficiary ? teacher : pupil;
        var actual = Qiyun.Read(payer, out _);
        float paid = Math.Min(Math.Min(cost * link.Fraction, actual.Value), 12 - link.Luck);
        if (paid <= 0) return 0;
        actual.Value -= paid;
        actual.Spent += paid;
        payer.GetOrAddComponent<Qiyun>() = actual;
        link.Last = sequence;
        link.Luck += paid;
        ResultArt.Show(PracticeArt.Pay, recipient.Base, payer.Base);
        RecordTie(link, pupil.Base, beneficiary ? "PaidTurn" : "LiftedTurn");
        if (link.Luck >= 12 && beneficiary) EndLink(id);
        return paid;
    }

    /// <summary>差额达到门槛才查明原条款，付实际感悟和灵力逆练。改订时由原编排器生成干净分支。</summary>
    internal void Investigate(ActorExtend student, ManualStudy study)
    {
        if (Ties.Count == 0 || !Ties.TryGetValue(student.Base.id, out var link) ||
            link.Right != PledgeRight.Tithe || student.GetMainCultibook()?.id != link.Book ||
            link.Insight < 1 && link.Luck < 1) return;
        if (!study.Exposed)
        {
            study.Exposed = true;
            RecordTie(link, student.Base, "Unmask");
            if (Connected(link, out var teacher, out _) && !ModClass.I.SubWorldManager.IsAway(student.Base))
                study.Evidence = new PracticeEvidence
                {
                    Source = link.Sponsor, Tile = teacher.Base.current_tile.tile_id, Name = teacher.Base.getName(),
                    Month = FortuneWorld.Current.Month, Book = link.Book, Witness = student.Base.id
                };
        }
        if (study.Insight < 3 || student.GetMainCultibookMastery() < 10 ||
            !WakanResourceService.TrySpend(student, 5)) return;
        study.Insight -= 3;
        study.Reversed = true;
        RecordTie(link, student.Base, "Unravel");
        ResultArt.Show(PracticeArt.Sever, student.Base);
        EndLink(link.Pupil);
    }

    /// <summary>死亡、履约或反制按任一端点清理。没有跨界补发，也不归还已经花掉的代价。</summary>
    internal void EndLink(long person)
    {
        if (!Ties.TryGetValue(person, out var link) && !Sponsors.TryGetValue(person, out link)) return;
        Ties.Remove(link.Pupil);
        Sponsors.Remove(link.Sponsor);
        if (World.world.units.get(link.Sponsor) is { } actor && actor.isAlive() &&
            actor.TryGetExtend(out var teacher) && teacher.HasEquippedArtifacts())
            ArtifactLoadoutPlanner.Refresh(teacher, false, 0);
    }

    /// <summary>保留原版、当事人及同一次机会编号，转修后仍能追溯。</summary>
    private static void RecordTie(Tie link, Actor student, string kind)
    {
        if (!WorldChronicle.CanWrite(student)) return;
        var parties = WorldChronicle.Context(student);
        var teacher = World.world.units.get(link.Sponsor);
        parties.Add(new Witness(WorldChronicle.Person(link.Sponsor), teacher?.data?.name, "teacher"));
        var book = Libraries.Manager.CultibookLibrary.get(link.Book);
        parties.Add(new Witness("book:" + link.Book, book?.Name, "work"));
        WorldChronicle.Book.Append(new Fact(WorldChronicle.Stamp(student), kind, parties.ToArray(),
            link.Book, process: $"teaching/{link.Sponsor}/{link.Pupil}", reason: link.Last.ToString()));
    }
}
