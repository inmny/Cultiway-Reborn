using System;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>使用已有回执的规则入口。只读运转计划不持有场地与人物。</summary>
internal enum PracticeEvent : byte { Rest, Strike, Hurt, Cast, Make, Teach, Respond, Reflect, Journey }
/// <summary>可叠加的作用。相同作用合并后只交割一次。</summary>
internal enum Discipline : byte { Breathe, Gather, Condense, Divide, Guard, Temper, Balance, Mend, Reach, Insight }

/// <summary>一层的实践来源、运转效果和所需理解。来源产生经验，运转消耗同一份储备。</summary>
internal readonly struct ManualLine(PracticeEvent source, Discipline action, int threshold)
{
    internal readonly PracticeEvent Source = source;
    internal readonly Discipline Action = action;
    internal readonly int Threshold = threshold;
    internal readonly int Cost = action is Discipline.Condense or Discipline.Divide or Discipline.Guard ? 4 : 2;
}

/// <summary>静态功法只保存生成所需的短码。构造由主线程登记后共享，不在帧内重算。</summary>
internal sealed class ManualPattern
{
    internal readonly ManualLine[] Lines;
    internal readonly int Element, Burden;
    internal readonly string Method;
    internal readonly int Channels;

    private ManualPattern(ManualLine[] lines, int element, string method)
    {
        Lines = lines;
        Element = element;
        Method = method;
        Burden = 4 + lines.Sum(l => l.Cost);
        foreach (var l in lines) Channels |= 1 << (int)l.Action;
    }

    /// <summary>输入为值与稳定编号，按受限抽样生成。首层取得修行来源，后层只消费已经获得的储备。</summary>
    internal static ManualPattern Compile(string id, string method, int element, int length, PracticeEvent bias,
        Discipline intent, ManualPattern parent = null, ManualPattern companion = null)
    {
        if (length < 2 || length > 10 || element < 0 || element >= ElementIndex.Count ||
            string.IsNullOrEmpty(method) || (int)intent > (int)Discipline.Insight ||
            (int)bias > (int)PracticeEvent.Journey) throw new ArgumentException("功法结构越界");
        uint seed = 2166136261;
        foreach (char c in id) seed = unchecked((seed ^ c) * 16777619);
        var random = new Random((int)(seed & int.MaxValue));
        var lines = new ManualLine[length];
        int used = 0;
        for (int i = 0; i < length; i++)
        {
            var action = i == 0 ? Discipline.Breathe : i == 1 ? intent : Discipline.Breathe;
            var trigger = i == 0 ? PracticeEvent.Rest : i == 1 ? bias : (PracticeEvent)random.Next(6);
            // 合参时从双方选择可以接续的部分，保留其实际实践条件。
            var source = i % 2 == 0 ? parent : companion;
            if (i >= 2 && source != null)
                foreach (var line in source.Lines)
                    if ((used & (1 << (int)line.Action)) == 0)
                    {
                        action = line.Action;
                        trigger = line.Source;
                        break;
                    }
            if (i > 0 && action == Discipline.Breathe)
            {
                int remaining = random.Next(10 - i);
                for (int a = 1; a < 10; a++)
                    if ((used & (1 << a)) == 0 && remaining-- == 0) { action = (Discipline)a; break; }
            }
            used |= 1 << (int)action;
            lines[i] = new ManualLine(trigger, action, i * 90 / (length - 1));
        }
        return new ManualPattern(lines, element, method);
    }

    /// <summary>冻结最终结构。版本上独立的资料保证即使母本后来失传也能读回。</summary>
    internal static ManualPattern Read(CultibookAsset book)
    {
        var req = book.ElementReq;
        float[] weights = { req.MinIron,req.MinWood,req.MinWater,req.MinFire,req.MinEarth,req.MinNeg,req.MinPos,req.MinEntropy };
        int element = Array.IndexOf(weights, weights.Max());
        if (book.Lines is { Length: < 2 or > 10 }) throw new ArgumentException("无效的功法层数");
        if (book.Lines is { } code)
        {
            var known = new ManualLine[code.Length];
            int mask = 0;
            for (int i = 0; i < code.Length; i++)
            {
                var act = (Discipline)(code[i] & 15);
                var src = (PracticeEvent)(code[i] >> 4);
                if ((int)src > (int)PracticeEvent.Journey || (int)act > 9 || (i == 0) != (act == Discipline.Breathe) ||
                    (mask & (1 << (int)act)) != 0) throw new ArgumentException("功法分层资料无效");
                mask |= 1 << (int)act;
                known[i] = new ManualLine(src, act, i * 90 / (code.Length - 1));
            }
            return new ManualPattern(known, element, book.CultivateMethodId);
        }
        var method = book.GetCultivateMethod();
        var bias = method?.Handles(CultivationTriggerKind.DamageDealt) == true ? PracticeEvent.Strike :
            method?.Handles(CultivationTriggerKind.Kill) == true ? PracticeEvent.Hurt :
            book.SkillPool?.Count > 0 ? PracticeEvent.Cast : PracticeEvent.Rest;
        int length = book.Primer ? 3 : Math.Clamp(4 + book.Level.Stage + (book.SkillPool?.Count ?? 0), 4, 9);
        var result = Compile(book.id, book.CultivateMethodId, element, length, bias, Discipline.Breathe);
        book.Lines = result.Encode();
        return result;
    }

    /// <summary>取实际参照的另一本，避免把仅同藏的书列作母本。</summary>
    internal static CultibookAsset Reference(ActorExtend owner, CultibookAsset original)
    {
        if (original == null || owner == null || !owner.TryGetComponent(out ActorCultibookState state) ||
            state.Notes?.Aids == null) return null;
        foreach (string id in state.Notes.Aids)
            if (Libraries.Manager.CultibookLibrary.get(id) is { Pattern: not null } book &&
                book != original && owner.GetMaster(book) > 0) return book;
        return null;
    }

    /// <summary>改良保留实修的母本和兼修来源，同时让个人经历影响新层。</summary>
    internal static CultibookAsset Compose(ActorExtend owner, CultibookAsset draft, CultibookAsset original)
    {
        if (original != null && draft.CultivateMethodId == original.CultivateMethodId)
        {
            draft.Clause = original.Clause;
            // 已经逆练的暗约在修订时连同原有资助一并去掉。旧本和旁人的关系不动。
            if (original.Clause is { Pledge: PledgeRight.Tithe } && owner != null &&
                owner.TryGetComponent(out ActorCultibookState known) &&
                known.Notes?.Find(original.id)?.Reversed == true)
                draft.Clause = original.Clause.Value with { Pledge = PledgeRight.None };
        }
        draft.Lines = null;
        var initial = Read(draft);
        var companion = Reference(owner, original);
        var study = owner != null && owner.TryGetComponent(out ActorCultibookState state)
            ? state.Notes?.Current : null;
        var bias = study?.Direction() ?? initial.Lines[1].Source;
        var intent = bias switch
        {
            PracticeEvent.Hurt => Discipline.Guard,
            PracticeEvent.Strike => Discipline.Temper,
            PracticeEvent.Cast => Discipline.Divide,
            PracticeEvent.Make => Discipline.Condense,
            PracticeEvent.Teach => Discipline.Insight,
            _ => initial.Lines[1].Action
        };
        int size = Math.Min(10, Math.Max(initial.Lines.Length, (original?.Pattern?.Lines.Length ?? 0) + 1));
        draft.Pattern = Compile(draft.id, initial.Method, initial.Element, size, bias, intent,
            original?.Pattern, companion?.Pattern);
        // 带节拍的主篇从第一层就按自己的亲练来源运行，不影响旧书生成序列。
        if (draft.GetCultivateMethod()?.Course is { } course)
        {
            var lines = draft.Pattern.Lines;
            for (int i = 0; i < lines.Length; i++)
                if (draft.Primer || i == 0 || lines[i].Source == PracticeEvent.Rest)
                    lines[i] = new ManualLine(course.SourceEvent, lines[i].Action, lines[i].Threshold);
        }
        draft.Lines = draft.Pattern.Encode();
        return draft;
    }

    internal byte[] Encode() => Lines.Select(x => (byte)((int)x.Source << 4 | (int)x.Action)).ToArray();

    /// <summary>五行按生克关系判断，阴阳相冲。相同方法有共享基础。</summary>
    internal int Relation(ManualPattern other)
    {
        if (other.Element == Element) return 1;
        if (Element < 5 && other.Element < 5)
        {
            int delta = (Element - other.Element + 5) % 5;
            return delta is 2 or 3 ? 1 : -1;
        }
        if (Element + other.Element == 11 && Element >= 5 && other.Element >= 5) return -1;
        return Method == other.Method ? 1 : 0;
    }
}
