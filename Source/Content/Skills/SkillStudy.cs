using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;

namespace Cultiway.Content.Skills;

/// <summary>创法机会来自实际修炼、自然突破或指定种子的开发请求。</summary>
public enum SkillStudyOrigin
{
    /// <summary>实际修炼活动。</summary>
    Cultivation,

    /// <summary>自然突破已经成功提交。</summary>
    Breakthrough,

    /// <summary>指定输入的开发调用。</summary>
    Script,

    /// <summary>以实际兵器成功施展已经掌握的原战技。</summary>
    KnightPractice
}

/// <summary>随人物保存的创法等待及未完成请求，不保存人物对象或编译缓存。</summary>
public struct SkillStudyState : IComponent
{
    /// <summary>下一次普通修炼可以获得创法机会的连续日期。</summary>
    public double NextOpportunityDay;

    /// <summary>已经获得的机会序号，用于固定下一次选择及创作输入。</summary>
    public int Sequence;

    /// <summary>是否已经接受尚未处理的请求。</summary>
    public bool Pending;

    /// <summary>已接受请求的完整创作种子，读档不重新抽取。</summary>
    public int Seed;

    /// <summary>已接受请求的实际来源。</summary>
    public SkillStudyOrigin Origin;

    /// <summary>最近成功创出的正式能力编号。</summary>
    public string LastAbility;

    /// <summary>最近一次有界处理未能创作的具体原因。</summary>
    public string LastFailure;

    /// <summary>在受理时记录可用的原理，等待期间不读取别的世界或角色。</summary>
    internal SpellV4CreationRequest Spell;
    internal bool Basis;
    internal string Lesson;
}

/// <summary>从既有活动收集有限创法请求，在共同逻辑边界逐项处理。</summary>
public static partial class SkillStudy
{
    /// <summary>世界同时接受的待处理请求上限，不为每个请求创建独立任务。</summary>
    private const int MaximumPendingCreations = 256;

    // 世界对象只在主线程收取与提交请求。编号在自己的世界内去重，换图不扫描其他世界。
    private sealed class Inbox
    {
        internal readonly Queue<long> Order = new();
        internal readonly HashSet<long> Members = new();
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MapBox, Inbox> worlds = new();
    private static Inbox Current => worlds.GetValue(World.world, static _ => new Inbox());

    /// <summary>当前世界已经受理、尚未提交的请求数。</summary>
    public static int PendingCreations => World.world != null && worlds.TryGetValue(World.world, out var inbox)
        ? inbox.Order.Count : 0;

    /// <summary>刚领悟的当天直接写整月。加上三十日再相减可能多出浮点尾数，真正超期仍由存档校验拒绝。</summary>
    private static double RemainingWait(double next, double today) =>
        next == today + TimeScales.DaysPerMonth
            ? TimeScales.SecPerMonth
            : Math.Max(0, next - today) / TimeScales.DaysPerMonth * TimeScales.SecPerMonth;

    /// <summary>登记自然突破观察和独立人物保存；首次载入的旧世界使用默认空状态。</summary>
    internal static void InitializeCreation()
    {
        ProgressionLifecycle.RegisterCommitted(OnCreationProgression);
        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, CreationSave>("skill_study", "领悟请求",
            1, actor => actor.E.TryGetComponent(out SkillStudyState state) ? new CreationSave
            {
                // 存档仍传剩余秒数。按整月比例恢复，避免小数日长的舍入误差超过一月。
                Remaining = RemainingWait(state.NextOpportunityDay, WorldCalendar.Today),
                Sequence = state.Sequence, Origin = state.Origin, Seed = state.Seed,
                Lesson = state.Pending ? state.Lesson : null, Spell = state.Pending ? state.Spell : null, Basis = state.Pending && state.Basis,
                LastAbility = state.LastAbility, LastFailure = state.LastFailure
            } : null,
            (actor, data) =>
            {
                var state = new SkillStudyState
                {
                    NextOpportunityDay = WorldCalendar.Today + data.Remaining / TimeScales.SecPerMonth * TimeScales.DaysPerMonth,
                    Sequence = data.Sequence,
                    Origin = data.Origin, Seed = data.Seed, LastAbility = data.LastAbility, LastFailure = data.LastFailure,
                    Lesson = data.Lesson, Spell = data.Spell, Pending = data.Spell != null, Basis = data.Basis
                };
                if (state.Pending && !EnqueueCreation(actor.Base.id))
                {
                    state.Pending = false;
                    state.Spell = null;
                    state.LastFailure = "领悟队列已满";
                    ModClass.I.WorldSaves.LastReport.Skip("人物 " + actor.Base.id, "领悟请求", state.LastFailure);
                }
                actor.E.AddComponent(state);
            }, data =>
            {
                if (double.IsNaN(data.Remaining) || data.Remaining < 0 || data.Remaining > TimeScales.SecPerMonth ||
                    data.Sequence < 0 || !Enum.IsDefined(typeof(SkillStudyOrigin), data.Origin) ||
                    data.Basis && data.Spell?.Rules != 1 || data.Lesson != null && (data.Spell == null || !ActionLessons.Contains(data.Lesson)))
                    throw new InvalidDataException("无效的领悟请求");
                data.Spell?.Validate();
            }));
        InitializeInspiration();
    }

    /// <summary>成功修炼只检查本人物；一个世界月内的多次行为不会重复抽取机会。</summary>
    /// <param name="actor">真正完成修炼的生灵。</param>
    internal static void NotifyCultivation(ActorExtend actor) => OfferCreation(actor, false);

    /// <summary>本次战技已确认出手，将练到的具体武器和变式交给共用创法机会。</summary>
    internal static void NotifyKnightPractice(ActorExtend actor, KnightTechniqueAsset technique, string group,
        CompiledSpellV4 variant) =>
        OfferCreation(actor, false, technique, group, variant);

    /// <summary>自然突破完成后提供额外机会；直接授予等级不重复生成能力。</summary>
    /// <param name="evt">已经提交的真实进阶。</param>
    private static void OnCreationProgression(ProgressionCommittedEvent evt)
    {
        if ((evt.Cultisys == Cultisyses.Xian || evt.Cultisys == Cultisyses.Yao) && evt.Mode == ProgressionMode.Natural && evt.ToLevel > evt.FromLevel)
            OfferCreation(evt.Actor, true);
    }

    /// <summary>一次机会只投递一个有界请求，正文由正式法术或战技编译器生成。</summary>
    /// <param name="actor">当前实际修士。</param>
    /// <param name="breakthrough">是否为已经提交的自然突破。</param>
    private static void OfferCreation(ActorExtend actor, bool breakthrough,
        KnightTechniqueAsset technique = null, string group = null, CompiledSpellV4 variant = null)
    {
        if (!GeneralSettings.EnableSkillSystems || actor?.Base?.data == null || !actor.Base.isAlive()) return;
        actor.E.TryGetComponent(out SkillStudyState state);
        double day = WorldCalendar.DayAt(ActionSimulation.LogicTime);
        if (!breakthrough && day < state.NextOpportunityDay || state.Sequence == int.MaxValue) return;

        bool xianReady = actor.HasCultisys<Xian>();
        bool yaoReady = actor.HasCultisys<Yao>();
        bool knightReady = technique != null && actor.HasCultisys<Knight>() && actor.GetCultisys<Knight>().CurrLevel >= 3;
        bool canStudyBook = technique == null && !breakthrough && actor.GetMainCultibook() != null;
        bool casterReady = technique == null && (xianReady || yaoReady);
        if (state.Pending || !(casterReady || knightReady || canStudyBook)) return;
        state.Sequence++;
        state.NextOpportunityDay = day + TimeScales.DaysPerMonth;
        var random = new Random(unchecked((int)actor.Base.id * 73856093 ^ state.Sequence * 19349663));
        // 入门、破境及积累足够修炼月数时提供一次就学，越往后间隔越长。
        // 仍在同一有界队列内每次提交一项，不为低境开放自由创法。
        int month = state.Sequence;
        bool lesson = casterReady && (breakthrough || month is 1 or 3 or 6 or 10 or 15 or 21 or 28 or 36 ||
            month > 36 && month % (month <= 120 ? 12 : 36) == 0);
        bool inventive = casterReady && LearnedSpellV4Abilities.StudyLevel(actor) >= 2;
        double chance = (breakthrough ? .25d : .015d) * (xianReady && casterReady ? 1.25d : 1d);
        if (knightReady && Experience.Familiar(actor.GetCultisys<Knight>(), technique)) chance *= 2;
        if (lesson || random.NextDouble() < chance && (inventive || knightReady))
        {
            state.Origin = knightReady ? SkillStudyOrigin.KnightPractice : breakthrough
                ? SkillStudyOrigin.Breakthrough : SkillStudyOrigin.Cultivation;
            int seed = random.Next();
            var request = knightReady
                ? SpellV4Creations.CaptureKnight(actor, technique, group, variant)
                : SpellV4Creations.Capture(actor, LearnedSpellV4Abilities.StudyLevel(actor));
            state.Basis = !knightReady && (lesson || !SpellV4Creations.CanCompose(request) || random.Next(4) == 0);
            if (EnqueueSpell(actor, ref state, seed, request) && !knightReady && !lesson)
                state.Lesson = ActionLessons.ChooseLesson(actor, seed, xianReady ? "wakan" : "yao_power");
        }

        actor.E.AddComponent(state);
        if (canStudyBook) actor.TryComprehendSkill();
    }

    internal static bool TryQueueSpellCreation(ActorExtend actor, int seed)
    {
        if (!LearnedSpellV4Abilities.Available(actor) || LearnedSpellV4Abilities.StudyLevel(actor) < 2) return false;
        actor.E.TryGetComponent(out SkillStudyState state);
        if (state.Pending) return false;
        state.Origin = SkillStudyOrigin.Script;
        state.Basis = false;
        var request = SpellV4Creations.Capture(actor, LearnedSpellV4Abilities.StudyLevel(actor));
        if (!SpellV4Creations.CanCompose(request) || !EnqueueSpell(actor, ref state, seed, request)) return false;
        actor.E.AddComponent(state);
        return true;
    }

    /// <summary>保留当时的术式选择条件，等共同周期处理。</summary>
    private static bool EnqueueSpell(ActorExtend actor, ref SkillStudyState state, int seed,
        SpellV4CreationRequest request)
    {
        if (!EnqueueCreation(actor.Base.id))
        {
            state.LastFailure = "创法等待队列已满，等待下次机会";
            return false;
        }
        state.Pending = true;
        state.Seed = seed;
        state.Lesson = null;
        state.Spell = request;
        state.LastFailure = null;
        return true;
    }

    /// <summary>合并同人物请求并执行世界队列容量限制。</summary>
    /// <param name="actorId">当前世界的长期人物编号。</param>
    private static bool EnqueueCreation(long actorId)
    {
        var inbox = Current;
        if (inbox.Members.Contains(actorId)) return true;
        if (inbox.Order.Count >= MaximumPendingCreations) return false;
        inbox.Members.Add(actorId);
        inbox.Order.Enqueue(actorId);
        return true;
    }

    /// <summary>每个共同逻辑周期只处理一项；失败有明确原因，不在当前周期无限重试。</summary>
    internal static void ProcessCreation()
    {
        if (!GeneralSettings.EnableSkillSystems || !worlds.TryGetValue(World.world, out var inbox) ||
            inbox.Order.Count == 0) return;
        long id = inbox.Order.Dequeue();
        inbox.Members.Remove(id);
        Actor actor = World.world.units.get(id);
        if (actor == null || !actor.TryGetExtend(out ActorExtend owner)) return;
        if (!owner.E.TryGetComponent(out SkillStudyState state) || !state.Pending) return;
        state.Pending = false;
        state.LastFailure = null;
        try
        {
            if (state.Lesson != null && ActionLessons.Learn(owner, state.Lesson))
                state.LastAbility = state.Lesson;
            else
                state.LastAbility = state.Basis
                    ? LearnedSpellV4Abilities.ComprehendBasis(owner, state.Seed)
                    : SpellV4Creations.Create(owner, state.Spell, state.Seed);
            if (state.LastAbility == null) state.LastFailure = "没有可领悟的新招";
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or InvalidOperationException)
        {
            state.LastAbility = null;
            state.LastFailure = error.Message;
        }
        state.Basis = false;
        state.Lesson = null;
        state.Spell = null;
        owner.E.AddComponent(state);
    }

    /// <summary>切世界只清理旧队列，正式载入从各人物已保存状态恢复。</summary>
    internal static void ClearCreation()
    {
        if (World.world != null) worlds.Remove(World.world);
    }

    /// <summary>正式存档只记录剩余等待及确定的创作输入。</summary>
    private sealed class CreationSave
    {
        /// <summary>下一次普通机会的剩余世界时间。</summary>
        [RemainingSeconds] public double Remaining;

        /// <summary>机会序号。</summary>
        public int Sequence;

        /// <summary>是否等待处理。</summary>
        public bool Pending;

        /// <summary>确定的创作种子。</summary>
        public int Seed;

        /// <summary>实际请求来源。</summary>
        public SkillStudyOrigin Origin;

        /// <summary>最近成功能力。</summary>
        public string LastAbility;

        /// <summary>最近失败原因。</summary>
        public string LastFailure;

        /// <summary>固定的创作倾向输入。</summary>
        public bool Basis;
        public string Lesson;
        public SpellV4CreationRequest Spell;
    }
}
