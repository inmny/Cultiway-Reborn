using System;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>从实战中领悟的局部改造，可以组合成同一个人的火球。</summary>
[Flags]
internal enum FireballResearch { None = 0, DenseCore = 1, QuickGather = 2, NarrowBlast = 4, HardOrbit = 8 }

/// <summary>火球原画稿使用的火核运动样式。</summary>
internal enum FireballPath { Straight, Arc, Pierce, Rain, Orbit, Charged, Sun }

/// <summary>实际施放积累的掌握程度与恢复时间。</summary>
internal struct FireballStudy : IComponent
{
    internal int Uses;
    internal int Temper;
    internal FireballResearch Research;
    internal double Ready;
}

/// <summary>保存实际火球使用次数，供符箓制作读取。</summary>
internal sealed class FireballSkills : ICanInit
{
    private const FireballResearch AllResearch = FireballResearch.DenseCore | FireballResearch.QuickGather |
        FireballResearch.NarrowBlast | FireballResearch.HardOrbit;

    public void Init()
    {
        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, StudySave>("fireball_study", "火球术掌握", 1,
            actor => actor.TryGetComponent(out FireballStudy state)
                ? new StudySave { Uses = state.Uses, Temper = state.Temper, Research = state.Research,
                    Remaining = (float)Math.Max(0d, state.Ready - Clock) } : null,
            (actor, record) => actor.AddComponent(new FireballStudy
                { Uses = record.Uses, Temper = record.Temper, Research = record.Research, Ready = Clock + record.Remaining }),
            record =>
            {
                if (record.Uses is < 0 or > 4096 || record.Temper is < 0 or > 3 ||
                    (record.Research & ~AllResearch) != 0 ||
                    (record.Research & (FireballResearch.DenseCore | FireballResearch.QuickGather)) ==
                    (FireballResearch.DenseCore | FireballResearch.QuickGather) ||
                    !(record.Remaining >= 0f && record.Remaining <= 10f))
                    throw new System.IO.InvalidDataException("火球术掌握或恢复时间无效");
            }));
    }

    private static double Clock => World.world?.getCurWorldTime() ?? 0d;

    /// <summary>只在火球已经出手后增加掌握次数。</summary>
    internal static void RecordRelease(ActorExtend owner)
    {
        owner.TryGetComponent(out FireballStudy state);
        state.Uses = Math.Min(4096, state.Uses + 1);
        owner.AddComponent(state);
    }

    internal static bool Holds(ActorExtend caster, int uses, int realm) => GeneralSettings.EnableSkillSystems &&
        caster?.Base?.data != null && caster.Base.isAlive() && caster.HasCultisys<Xian>() &&
        caster.GetCultisys<Xian>().level >= realm && (uses == 0 ||
        caster.TryGetComponent(out FireballStudy state) && state.Uses >= uses);

    /// <summary>正式保存只保留完成过的学习和恢复时间。</summary>
    private sealed class StudySave
    {
        public int Uses;
        public int Temper;
        public FireballResearch Research;
        [RemainingSeconds] public float Remaining;
    }
}
