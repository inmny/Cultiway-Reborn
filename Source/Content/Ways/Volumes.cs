using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>一卷旁篇要装入当前功法、学过并且承受得起才能实际运转。改修或失去原篇立刻失效。</summary>
    internal static bool Enabled(ActorExtend actor, CultibookAsset volume)
    {
        if (!GeneralSettings.EnableCultibookSystems || volume?.Pattern == null ||
            !actor.HasCultisys<Xian>() || !actor.TryGetComponent(out ActorCultibookState state) ||
            state.MainCultibook?.Pattern == null) return false;
        if (state.MainCultibook == volume) return true;
        if (state.Notes?.Aids is not { Length: > 0 } ids || Array.IndexOf(ids, volume.id) < 0 ||
            actor.GetMaster(volume) <= 0 || volume.MinLevel > actor.GetCultisys<Xian>().level) return false;
        var flow = new ManualFlow(actor, state.MainCultibook, state);
        return flow.Load <= flow.Capacity && (flow.Clash == 0 || Read(actor)?.Pace == WayPace.Force);
    }

    /// <summary>本人正在用的书。按有效交割时间轮换，换工、询价或存读档不会令下一卷跳过。</summary>
    internal static CultibookAsset Turn(ActorExtend owner, CultibookAsset main, string[] aids)
    {
        var study = Read(owner);
        if (study == null || study.Pace == WayPace.Rest || study.Stress >= 62 ||
            study.Page == null ||
            study.Page == main.id && study.InPage < (study.Pace == WayPace.Natural ? 2 : 1)) return main;
        int i = Array.IndexOf(aids, study.Page);
        if (i >= 0 && study.InPage >= 1) i++;
        else if (i < 0 && study.Page == main.id) i = 0;
        if (i < 0) return main;
        for (; i < aids.Length; i++)
        {
            var next = Libraries.Manager.CultibookLibrary.get(aids[i]);
            var method = next?.GetCultivateMethod();
            if (method != null && method != main.GetCultivateMethod() &&
                method.Handles(CultivationTriggerKind.ActiveTick) &&
                method.Course?.Available(owner) is not <= 0 && Enabled(owner, next)) return next;
        }

        return main;
    }

    /// <summary>功法本身有自己的节律和成果。只按实际运转记账，同法的不同版次不能互证。</summary>
    private static void ReadPage(ActorExtend owner, WayLedger study, float months, CultivateMethodAsset method,
        CultibookAsset volume)
    {
        if (method == null || !owner.TryGetComponent(out ActorCultibookState state) || state.MainCultibook == null ||
            state.Notes?.Aids is not { Length: > 0 }) return;
        volume ??= state.MainCultibook;
        if (volume.GetCultivateMethod() != method || !Enabled(owner, volume) ||
            Credit(study, volume.id, months) == null) return;
        if (study.Page != volume.id)
        {
            study.Page = volume.id;
            study.InPage = 0;
        }

        study.InPage = Math.Min(TimeLimit, study.InPage + months);
        if (study.InPage < .5f || study.LastPage == study.Page) return;
        var prior = study.LastPage == null ? null : Libraries.Manager.CultibookLibrary.get(study.LastPage);
        study.LastPage = volume.id;
        if (prior != null && (prior.GetCultivateMethod() != method || prior.Clause?.Use != volume.Clause?.Use) &&
            Enabled(owner, prior) && study.Stress < 62)
            Verify(owner, study, prior.id, volume.id);
    }

    /// <summary>整具炼化或寄念有真实交付才算印证。没有消耗日程的交付不能给任何一卷补练习月数。</summary>
    internal static void Witness(ActorExtend owner, CultibookAsset volume)
    {
        if (owner == null || !owner.TryGetComponent(out ActorCultibookState state) ||
            state.Notes?.Aids is not { Length: > 0 } || !Enabled(owner, volume)) return;
        var study = Write(owner);
        var line = Credit(study, volume.id, 0);
        if (line == null) return;
        line.Deeds = Math.Min(100000, line.Deeds + 1);
        var prior = study.LastPage == null ? null : Libraries.Manager.CultibookLibrary.get(study.LastPage);
        if (prior != null && Enabled(owner, prior) && prior != volume && study.Stress < 62)
            Verify(owner, study, prior.id, volume.id);
        study.LastPage = volume.id;
    }

    /// <summary>旁篇的实作只在自己取得本次资源后展开。离开当前调用即恢复主篇，不切书、不清热量。</summary>
    internal readonly struct Lesson : IDisposable
    {
        [ThreadStatic] private static ActorExtend person;
        [ThreadStatic] private static CultivateMethodAsset actual;
        private readonly ActorExtend previous;
        private readonly CultivateMethodAsset earlier;

        internal Lesson(ActorExtend owner, CultivateMethodAsset method)
        {
            previous = person;
            earlier = actual;
            person = owner;
            actual = method;
        }

        internal static CultivateMethodAsset Of(ActorExtend owner) => person == owner ? actual : null;

        public void Dispose()
        {
            person = previous;
            actual = earlier;
        }
    }

    /// <summary>有旁修实绩且当前仍带着相应功法时可调用既有余韵。只会看谱不能获得演奏能力。</summary>
    internal static CultivateMethodAsset Practising(ActorExtend owner, string method)
    {
        var main = CultivateMethods.Active(owner);
        if (main?.id == method) return main;
        if (!owner.TryGetComponent(out ActorCultibookState state) || state.Notes?.Aids == null ||
            Read(owner) is not { } book) return null;
        foreach (string id in state.Notes.Aids)
        {
            var page = Libraries.Manager.CultibookLibrary.get(id);
            if (page?.CultivateMethodId == method && book.Find(id)?.Months > 0 && Enabled(owner, page))
                return page.GetCultivateMethod();
        }

        return null;
    }
}