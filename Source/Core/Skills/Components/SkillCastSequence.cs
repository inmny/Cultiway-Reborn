using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Components;

public struct SkillCastSequence : IComponent
{
    public ActorExtend Caster;
    /// <summary>整次施放至少有一步实际支付。</summary>
    internal bool Spent;
    /// <summary>受理时的世界、原人物和空间载体身份。</summary>
    public int Generation;
    /// <summary>人物对象回收后不得把旧序列交给新身份。</summary>
    public long OwnerId, CarrierId;
    /// <summary>序列提交时冻结的技能所有者、空间载体和心神倍率。</summary>
    public SkillCasterContext CasterContext;
    /// <summary>实际提供位置、碰撞和自身效果的载体；为空时使用 Caster。</summary>
    public ActorExtend Carrier;
    /// <summary>为 true 时，Caster 仅作为序列生命周期关联对象，生成的技能没有来源对象。</summary>
    public bool Sourceless;
    public Entity SkillContainer;
    public SkillCastStep[] Steps;
    public Kingdom AttackKingdom;
    public SkillCastFundingSource FundingSource;
    public int NextIndex;
    public int EmittedCount;
    public float Elapsed;
    public float Strength;
    public float PowerLevel;
    public SkillCastRuntimeData RuntimeData;
    public int MaxEmitPerTick;
    public SkillCastSequenceOptions Options;
}
