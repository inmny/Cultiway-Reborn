using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>直接接触与真实传播共用的目标响应，不把请求值当成成功结果。</summary>
public readonly struct ConstructedTargetResponse
{
    /// <summary>真正被作用的人物。</summary>
    public readonly long TargetId;

    /// <summary>是否实际提交了接触附带的追加伤害。</summary>
    public readonly bool AdditionalDamageAttempted;

    /// <summary>已经实际结算到此人物的伤害，附带对其他人物的伤害不计入。</summary>
    public readonly DamageSettlement Damage;

    /// <summary>实际受理后的速度变化。</summary>
    public readonly Vector3 VelocityChange;

    /// <summary>受力入口是否受理。</summary>
    public readonly bool ForceApplied;

    /// <summary>实际受理的停顿与束缚秒数。</summary>
    public readonly float StaggerSeconds, BindSeconds;

    /// <summary>本次实际受理的扭伤与破甲持续秒数。</summary>
    public readonly float StrainSeconds, ExposureSeconds;

    /// <summary>完成实际游戏结算后创建。</summary>
    /// <param name="target">实际人物。</param><param name="velocity">实际速度差。</param>
    /// <param name="force">受力是否受理。</param><param name="stagger">停顿秒数。</param><param name="bound">束缚秒数。</param>
    /// <param name="strain">实际扭伤秒数。</param><param name="exposure">实际破甲秒数。</param>
    /// <param name="additionalDamage">是否实际提交了追加伤害。</param>
    /// <param name="damage">已结算到该人物的真实损耗。</param>
    internal ConstructedTargetResponse(long target, Vector3 velocity, bool force, float stagger, float bound,
        float strain = 0f, float exposure = 0f, bool additionalDamage = false, DamageSettlement damage = default)
    {
        TargetId = target;
        AdditionalDamageAttempted = additionalDamage;
        Damage = damage;
        VelocityChange = velocity;
        ForceApplied = force;
        StaggerSeconds = stagger;
        BindSeconds = bound;
        StrainSeconds = strain;
        ExposureSeconds = exposure;
    }
}

/// <summary>一次真实施放受理的记录，保留来源与调用方式，供实际交战验证使用。</summary>
public readonly struct ConstructedCastStarted
{
    /// <summary>发起任务提供的关联编号，零表示没有任务。</summary>
    public readonly long CorrelationId;

    /// <summary>本次施放编号。</summary>
    public readonly long CastId;

    /// <summary>完整构造编号。</summary>
    public readonly string AbilityId;

    /// <summary>人物的稳定编号。</summary>
    public readonly long SourceId;

    /// <summary>本次为玩家、脚本或真正自主出手。</summary>
    public readonly ActiveAbilityUseOrigin Origin;

    /// <summary>真实受理的世界时点，接触回调内不借用整轮末端时间。</summary>
    public readonly double WorldTime;

    /// <summary>记录已经受理的一次施放。</summary>
    /// <param name="cast">施放编号。</param>
    /// <param name="ability">构造编号。</param>
    /// <param name="source">人物编号。</param>
    /// <param name="origin">实际调用方式。</param>
    /// <param name="worldTime">真实受理时点。</param>
    /// <param name="correlationId">发起任务的关联编号。</param>
    internal ConstructedCastStarted(long cast, string ability, long source, ActiveAbilityUseOrigin origin,
        double worldTime,
        long correlationId = 0)
    {
        CastId = cast;
        AbilityId = ability;
        SourceId = source;
        Origin = origin;
        WorldTime = worldTime;
        CorrelationId = correlationId;
    }
}

/// <summary>由共同作用形状确认的真实接触；原版伤害仍按正常抗性和防御结算。</summary>
public readonly struct ConstructedContact
{
    /// <summary>本次施放编号。</summary>
    public readonly long CastId;

    /// <summary>构造及实际来源。</summary>
    public readonly string AbilityId;

    /// <summary>实际来源人物。</summary>
    public readonly long SourceId;

    /// <summary>反射前最初的来源，不随控制权改变。</summary>
    public readonly long OriginalSourceId;

    /// <summary>本部位实际经过的反射次数。</summary>
    public readonly int Reflections;

    /// <summary>当前控制权下对该人物的次数，以及整次施放该组的累计次数。</summary>
    public readonly int TargetContactNumber, GroupContactNumber;

    /// <summary>实际接触人物。</summary>
    public readonly long TargetId;

    /// <summary>发生接触的展开部位，负一为实际身体。</summary>
    public readonly int Node;

    /// <summary>原接触所属的身体作用段，独立部位为负一。</summary>
    public readonly int Stage;

    /// <summary>地图空间的真实接触位置。</summary>
    public readonly Vector3 Position;

    /// <summary>由攻击作用面指向目标的实际接触方向，初始深度重叠时可为零。</summary>
    public readonly Vector3 Normal;

    /// <summary>实际确认接触的共同世界时点。</summary>
    public readonly double WorldTime;

    /// <summary>单次施放已经过去的世界秒数。</summary>
    public readonly float Age;

    /// <summary>原版近战结果；生成或纯推拉接触使用Hit，不能用此字段推断已经扣血。</summary>
    public readonly ApplyAttackState Result;

    /// <summary>本次是否提交了伤害或近战攻击，不代表已突破抗性或免疫。</summary>
    public readonly bool DamageAttempted;

    /// <summary>提交给原版近战入口的实际倍率；没有调用原版近战时为空。</summary>
    public readonly float? BodyDamageMultiplier;

    /// <summary>本次已经结算到接触人物的扣血和护盾吸收，且不扣除同次恢复。</summary>
    public readonly DamageSettlement Damage;

    /// <summary>原版近身伤害已进入原队列；该部分完成后由同编号的后续事实交回。</summary>
    public readonly bool DamagePending;

    /// <summary>接触前和接触作用后生命，后者为空表示原人物已无法读取；不包含尚在队列中的伤害。</summary>
    public readonly int TargetHealthBefore;
    public readonly int? TargetHealthAfter;

    /// <summary>真实受力入口造成的速度变化，不能当作已经走过的距离。</summary>
    public readonly Vector3 VelocityChange;

    /// <summary>受力规则是否真正受理；相同速度再次受理时，速度差仍可能为零。</summary>
    public readonly bool ForceApplied;

    /// <summary>本次真实受理的停顿和束缚秒数；受压制或格挡时为零。</summary>
    public readonly float StaggerSeconds, BindSeconds;

    /// <summary>实际生效的攻击能力及护甲损耗秒数，受压制时为零。</summary>
    public readonly float StrainSeconds, ExposureSeconds;

    /// <summary>实际伤害采用的材料和物态；身体作用没有生成材料时为空。</summary>
    public readonly string MatterBefore, StateBefore;

    /// <summary>真实作用后该生成部位的材料和物态。</summary>
    public readonly string MatterAfter, StateAfter;

    /// <summary>实际接触结算后部位是否仍存在；身体部位以是否仍控制真实身体判断。</summary>
    public readonly bool PartPresent;

    /// <summary>结算后身体当前的收势；没有收势时为空。</summary>
    public readonly BodyActionResult? BodyResult;

    /// <summary>记录已经确认的接触，不把目标选择或动画时点冒充接触。</summary>
    /// <param name="cast">施放编号。</param>
    /// <param name="ability">构造编号。</param>
    /// <param name="source">来源。</param>
    /// <param name="target">目标。</param>
    /// <param name="node">作用部位。</param>
    /// <param name="position">实际接触位置。</param>
    /// <param name="normal">实际接触方向。</param>
    /// <param name="age">世界年龄。</param>
    /// <param name="result">原版实际受理结果。</param>
    /// <param name="originalSource">最初来源，零表示与当前来源相同。</param>
    /// <param name="reflections">实际反射次数。</param>
    /// <param name="targetContactNumber">当前归属对该人物的累计次数。</param>
    /// <param name="groupContactNumber">该组全程累计次数。</param>
    /// <param name="matterBefore">伤害时的材料。</param>
    /// <param name="stateBefore">伤害时的物态。</param>
    /// <param name="matterAfter">作用后的材料。</param>
    /// <param name="stateAfter">作用后的物态。</param>
    /// <param name="damageAttempted">是否进入真实伤害或近战攻击。</param>
    /// <param name="velocityChange">经过现有受力规则后的速度变化。</param>
    /// <param name="forceApplied">实际受力规则是否受理。</param>
    /// <param name="staggerSeconds">真实受理的停顿秒数。</param><param name="bindSeconds">真实受理的束缚秒数。</param>
    /// <param name="strainSeconds">实际扭伤持续秒数。</param><param name="exposureSeconds">实际破甲持续秒数。</param>
    /// <param name="worldTime">实际接触时点。</param><param name="partPresent">结算后部位是否仍存在。</param>
    /// <param name="bodyResult">接触后的身体收势。</param>
    /// <param name="damage">已经实际扣除的生命和实际吸收量。</param><param name="damagePending">原版伤害是否排队。</param>
    /// <param name="healthBefore">接触前生命。</param><param name="healthAfter">接触作用后的生命。</param>
    /// <param name="bodyDamageMultiplier">实际身体近战提交的倍率。</param>
    internal ConstructedContact(long cast, string ability, long source, long target, int node,
        Vector3 position, Vector3 normal, double worldTime, float age, ApplyAttackState result,
        bool partPresent, BodyActionResult? bodyResult, DamageSettlement damage, bool damagePending,
        int healthBefore, int? healthAfter, long originalSource = 0,
        int reflections = 0,
        int targetContactNumber = 1, int groupContactNumber = 1, string matterBefore = null, string stateBefore = null,
        string matterAfter = null, string stateAfter = null,
        bool damageAttempted = true, Vector3 velocityChange = default, bool forceApplied = false,
        float staggerSeconds = 0f, float bindSeconds = 0f, float strainSeconds = 0f, float exposureSeconds = 0f,
        float? bodyDamageMultiplier = null, int stage = -1)
    {
        CastId = cast;
        AbilityId = ability;
        SourceId = source;
        TargetId = target;
        Node = node;
        Stage = stage;
        Position = position;
        Normal = normal;
        WorldTime = worldTime;
        Age = age;
        PartPresent = partPresent;
        BodyResult = bodyResult;
        Result = result;
        OriginalSourceId = originalSource == 0 ? source : originalSource;
        Reflections = reflections;
        TargetContactNumber = targetContactNumber;
        GroupContactNumber = groupContactNumber;
        MatterBefore = matterBefore;
        StateBefore = stateBefore;
        MatterAfter = matterAfter;
        StateAfter = stateAfter;
        DamageAttempted = damageAttempted;
        BodyDamageMultiplier = bodyDamageMultiplier;
        Damage = damage;
        DamagePending = damagePending;
        TargetHealthBefore = healthBefore;
        TargetHealthAfter = healthAfter;
        VelocityChange = velocityChange;
        ForceApplied = forceApplied;
        StaggerSeconds = staggerSeconds;
        BindSeconds = bindSeconds;
        StrainSeconds = strainSeconds;
        ExposureSeconds = exposureSeconds;
    }
}

/// <summary>真实反射已经改变的运动、归属和屏障余量。</summary>
public readonly struct ConstructedReflection
{
    /// <summary>原施放编号，反射不创建另一施放。</summary>
    public readonly long CastId;

    /// <summary>原构造编号。</summary>
    public readonly string AbilityId;

    /// <summary>发生反射的实际部位。</summary>
    public readonly int Node;

    /// <summary>最初来源、原控制者与新控制者。</summary>
    public readonly long OriginalSource, PreviousOwner, Owner;

    /// <summary>累计实际反射数。</summary>
    public readonly int Count;

    /// <summary>原施放的真实进度。</summary>
    public readonly float Age;

    /// <summary>实际确认反射的共同世界时点。</summary>
    public readonly double WorldTime;

    /// <summary>接触位置、表面方向及前后世界速度。</summary>
    public readonly Vector3 Position, Normal, IncomingVelocity, OutgoingVelocity;

    /// <summary>保留的攻击作用量，同时为屏障本次支付量。</summary>
    public readonly float Force;

    /// <summary>实际参与交锋的屏障施放。</summary>
    public readonly long BarrierCast;

    /// <summary>实际屏障部位。</summary>
    public readonly int BarrierNode;

    /// <summary>屏障的原来源和反射时的实际控制者。</summary>
    public readonly long BarrierOriginalSource, BarrierOwner;

    /// <summary>实际扣除的屏障余力及其部位是否仍存在。</summary>
    public readonly float BarrierSpent;
    public readonly bool BarrierPresent;

    /// <summary>屏障支付后的剩余量。</summary>
    public readonly float BarrierRemaining;

    /// <summary>记录已确认的反射，不把预计接触当作结果。</summary>
    /// <param name="cast">原施放。</param>
    /// <param name="ability">原构造。</param>
    /// <param name="node">原部位。</param>
    /// <param name="original">原始来源。</param>
    /// <param name="previous">上一控制者。</param>
    /// <param name="owner">新控制者。</param>
    /// <param name="count">累计反射数。</param>
    /// <param name="age">原施放进度。</param>
    /// <param name="position">接触位置。</param>
    /// <param name="normal">屏障表面方向。</param>
    /// <param name="incoming">原速度。</param>
    /// <param name="outgoing">新速度。</param>
    /// <param name="force">保留能量及支付量。</param>
    /// <param name="barrier">屏障施放。</param>
    /// <param name="barrierNode">屏障部位。</param>
    /// <param name="remaining">屏障余量。</param>
    /// <param name="time">实际共同世界时点。</param>
    /// <param name="barrierOriginal">屏障原来源。</param><param name="barrierOwner">屏障实际控制者。</param>
    /// <param name="barrierSpent">屏障的实际消耗。</param><param name="barrierPresent">反射后屏障部位是否仍在。</param>
    internal ConstructedReflection(long cast, string ability, int node, long original, long previous, long owner,
        int count, double time, float age, Vector3 position, Vector3 normal, Vector3 incoming, Vector3 outgoing, float force,
        long barrier, int barrierNode, float remaining, long barrierOriginal, long barrierOwner,
        float barrierSpent, bool barrierPresent)
    {
        CastId = cast;
        AbilityId = ability;
        Node = node;
        OriginalSource = original;
        PreviousOwner = previous;
        Owner = owner;
        Count = count;
        WorldTime = time;
        Age = age;
        Position = position;
        Normal = normal;
        IncomingVelocity = incoming;
        OutgoingVelocity = outgoing;
        Force = force;
        BarrierCast = barrier;
        BarrierNode = barrierNode;
        BarrierRemaining = remaining;
        BarrierOriginalSource = barrierOriginal;
        BarrierOwner = barrierOwner;
        BarrierSpent = barrierSpent;
        BarrierPresent = barrierPresent;
    }
}

/// <summary>真实形体相撞后已经发生的消耗；显示及测试只读取结果。</summary>
public readonly struct ConstructedClash
{
    /// <summary>交锋双方的实际施放编号。</summary>
    public readonly long LeftCast, RightCast;

    /// <summary>交锋双方的实际来源。</summary>
    public readonly long LeftSource, RightSource;

    /// <summary>双方最早发起施放的实际来源。</summary>
    public readonly long LeftOriginalSource, RightOriginalSource;

    /// <summary>实际相撞的展开部位。</summary>
    public readonly int LeftNode, RightNode;

    /// <summary>实际相撞部位的用途，身体格挡也记录为屏障。</summary>
    public readonly ConstructionContactRole LeftRole, RightRole;

    /// <summary>真实作用面位置及从左指向右的方向。</summary>
    public readonly Vector3 Position, Normal;

    /// <summary>非零时右侧是真实格挡面，指向实际受理的来招方向。</summary>
    public readonly Vector3 GuardFacing;

    /// <summary>右侧实际格挡形状索引；普通交锋为负一。</summary>
    public readonly int GuardShape;

    /// <summary>实际确认交锋的共同世界时点。</summary>
    public readonly double WorldTime;

    /// <summary>同一交锋时点下双方各自已经经过的时间。</summary>
    public readonly float LeftAge, RightAge;

    /// <summary>双方用于抵消的一次共同作用量。</summary>
    public readonly float Absorbed;

    /// <summary>生成部位的实际扣除量；身体一侧为本次交锋的抵消量。</summary>
    public readonly float LeftSpent, RightSpent;
    /// <summary>结算后双方的部位是否仍在。</summary>
    public readonly bool LeftPresent, RightPresent;

    /// <summary>交锋后双方的实际剩余量。</summary>
    public readonly float LeftRemaining, RightRemaining;

    /// <summary>保存已经确认的实际交锋结果。</summary>
    /// <param name="leftCast">左施放。</param>
    /// <param name="rightCast">右施放。</param>
    /// <param name="leftSource">左来源。</param>
    /// <param name="rightSource">右来源。</param>
    /// <param name="leftNode">左部位。</param>
    /// <param name="rightNode">右部位。</param>
    /// <param name="position">真实接触点。</param>
    /// <param name="normal">真实作用方向。</param>
    /// <param name="leftAge">左施放进度。</param>
    /// <param name="rightAge">右施放进度。</param>
    /// <param name="absorbed">双方各自消耗量。</param>
    /// <param name="leftRemaining">左剩余。</param>
    /// <param name="rightRemaining">右剩余。</param>
    /// <param name="time">实际交锋时点。</param>
    /// <param name="leftOriginal">左原来源。</param><param name="rightOriginal">右原来源。</param>
    /// <param name="leftSpent">左实际消耗。</param><param name="rightSpent">右实际消耗。</param>
    /// <param name="leftPresent">左部位仍在。</param><param name="rightPresent">右部位仍在。</param>
    /// <param name="leftRole">左部位用途。</param><param name="rightRole">右部位用途。</param>
    /// <param name="guardFacing">右侧真实格挡面朝向。</param><param name="guardShape">真实格挡形状索引。</param>
    internal ConstructedClash(long leftCast, long rightCast, long leftSource, long rightSource, int leftNode,
        int rightNode,
        Vector3 position, Vector3 normal, double time, float leftAge, float rightAge, float absorbed,
        float leftRemaining, float rightRemaining, long leftOriginal, long rightOriginal,
        float leftSpent, float rightSpent, bool leftPresent, bool rightPresent,
        ConstructionContactRole leftRole, ConstructionContactRole rightRole,
        Vector3 guardFacing = default, int guardShape = -1)
    {
        LeftCast = leftCast;
        RightCast = rightCast;
        LeftSource = leftSource;
        RightSource = rightSource;
        LeftNode = leftNode;
        RightNode = rightNode;
        LeftRole = leftRole;
        RightRole = rightRole;
        Position = position;
        Normal = normal;
        GuardFacing = guardFacing;
        GuardShape = guardShape;
        WorldTime = time;
        LeftOriginalSource = leftOriginal;
        RightOriginalSource = rightOriginal;
        LeftSpent = leftSpent;
        RightSpent = rightSpent;
        LeftPresent = leftPresent;
        RightPresent = rightPresent;
        LeftAge = leftAge;
        RightAge = rightAge;
        Absorbed = absorbed;
        LeftRemaining = leftRemaining;
        RightRemaining = rightRemaining;
    }
}
