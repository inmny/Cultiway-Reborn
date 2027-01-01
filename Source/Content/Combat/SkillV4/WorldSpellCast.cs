using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Cultiway.Core.SubWorlds.Runtime;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>形态对真正占用的地块有特别要求时，由形态检查每一个阵位。</summary>
internal interface IWorldSpellPlacement
{
    bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume);
}

/// <summary>形体能在所属场景核对占地。只会读取主图对象的旧检查不得用于洞天。</summary>
internal interface IScenePlacement : IWorldSpellPlacement { }

/// <summary>形态有原有的专门扫掠时，只接管需要自己处理的接触类别。</summary>
internal interface ISceneContacts : IWorldSpellContacts { }
internal interface ISpellEntryContacts : ISceneContacts { }

internal interface IWorldSpellContacts
{
    SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
        List<SpellContact> contacts);
}

internal interface IWorldSpellProjectileBarrier
{
    bool Crosses(Projectile projectile, SpellInstance part, Vector3 from, Vector3 to, out float fraction);
    void OnProjectileHit(Projectile projectile, SpellInstance part, Vector3 travel);
}

/// <summary>由需要跟手的画法提供蓄势起点，词条仍可给它另选起点。</summary>
internal interface ISpellPartArt
{
    void Bind(WorldSpellCast cast, SpellInstance part);
}

internal interface IWorldSpellLaunch
{
    void UpdateLaunch(WorldSpellCast cast, SpellInstance part);
}

/// <summary>有专用飞行器的形体可选择保留原弹道，只借用共同出手。</summary>
internal interface IWorldSpellOpeningProjectile { }

/// <summary>已有可独立飞行及安全收回的形体，允许重新编排往返。</summary>
internal interface IWorldSpellReturningProjectile { }

internal interface IWorldSpellMotion
{
    Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned);
}

/// <summary>需要移动实际人物的形态，按自己的路线限制接受配方。</summary>
internal interface IWorldSpellBody
{
    bool CanSchedule(SpellRecipe recipe);
    IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast);
}

/// <summary>接触只读取本场人物、地图和护面的小世界可复用动作。</summary>
internal interface ISceneBody : IWorldSpellBody { }

/// <summary>起手姿态只从场内坐标取值，可以在任意场地逐帧跟手。</summary>
internal interface ISceneLaunch : IWorldSpellLaunch { }

/// <summary>有些位移可以把下一段接在已确认的落脚点。</summary>
internal interface IWaterRoute
{
    void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim);
}

internal interface ISpellTravel { }
internal interface ISceneMotion : IWorldSpellMotion { }
/// <summary>尖端触地的法体用尖端高度求落点，包围盒只用于筛选人物。</summary>
internal interface ITipLanding { }
internal interface ISceneSweep
{
    void SweepLocal(WorldSpellCast cast, SpellInstance part, in SpellFrame frame, List<SpellContact> contacts);
}

internal interface IWorldSpellRoute : ISpellTravel
{
    /// <summary>同一个人可以先走一段，再以确认的脚点出发。</summary>
    bool ContinuesFromArrival { get; }
    /// <summary>受理前沿实际地图确认一段可以通行。</summary>
    bool CanTraverse(Actor actor, Vector2 from, in ActiveAbilityTarget target, string ability);
}

/// <summary>这一次渡水、突进或空中动作实际持有的人物控制。</summary>
internal interface IWorldSpellControl : IDisposable
{
    bool CanRelease();
    void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush);
}

/// <summary>把四代的通用施放接到游戏地图、像素画层、战斗结算及实机记录。</summary>
internal sealed partial class WorldSpellCast : PixelWorldCast, ISpellWorld, ISpellWorldParts, ISpellWorldMotion, ISpellWorldTime, ISpellWorldOpening
{
    private readonly string ability;
    private readonly HeavenScrolls.Crest crest;
    /// <summary>多份主阵共用一张本拍阵位表，不按每个成员分配，也不跟随跨界存档。</summary>
    private InkFormation formationView;
    /// <summary>旁支与原术共用动作数据。取本次使用者实际可用的那份编排。</summary>
    internal readonly InkPattern Emphasis;
    private bool hasWitness, wasStudied;
    private readonly string scopeAbility;
    private readonly Actor caster;
    private readonly ActiveAbilityTarget order;
    private readonly SpellRunner runner;
    /// <summary>按本次世界步读取移动阵心。</summary>
    internal float FormationTime => elapsed;
    private readonly int reflectionCount;
    private readonly float arrangementRange;
    /// <summary>已经独立生效的时停区域可以让施术者继续用其他招式。</summary>
    private bool detached;
    private Dictionary<int, IWorldSpellControl> controls;
    /// <summary>每个地面阵位的实际生效地格，由逻辑提交给像素画层。</summary>
    private Dictionary<int, (SpellInstance Part, GroundCoverageV4.Field Field)> groundFields;
    private WorldSpellBrush brush;
    private SpellInstance actionPart;
    private ActorAction actorAction;
    private ActorActionControl casterActionControl;
    private bool cancelling;
    private bool firstWaveReleased;
    private Func<Vector3?> projectileOutlet;
    private float projectileOpeningSide = 1f;
    private float projectileRange;
    private Action<float> projectBody;

    /// <summary>器物独立投送，与持有者手上的动作分开。</summary>
    internal void SetProjection(float scale, float range)
    {
        Outlet = OutletMotion.Orbit;
        detached = true;
        LocalEffectScale = scale;
        projectileRange = range;
    }

    /// <summary>阵位共享同一器口，只有首份投影负责画原件。</summary>
    internal void ProjectFrom(Func<bool> valid, Func<float, PixelWorldCanvas, Vector3> outlet, bool draw)
    {
        HasPrepaidSource = valid;
        projectileOutlet = () => outlet(elapsed, null);
        if (draw) projectBody = age => movingOutlet = outlet(age, brush.Shade);
    }
    private bool interruptedWaves;
    /// <summary>由共同构造执行的招式只在收到实际结果后排入接续。</summary>
    private SpellInstance externalSource;
    /// <summary>原招式结束前继续接收它的事件，即使前一个后招已经结束。</summary>
    private bool externalOpen;

    internal static void AppendFigures(List<Core.Visuals.SpatialVisualMeshInstance> output)
    {
        foreach (var entry in Main.Active)
            if (entry is WorldSpellCast cast) cast.Sources?.AppendFigures(output);
    }

    internal static bool HasActive => Main.Active.Exists(static entry => entry is WorldSpellCast);

    /// <summary>阵网只对本人尚未出手的施法作出反应，离身投送与后招不计入。</summary>
    internal static WorldSpellCast Preparing(Actor actor)
    {
        foreach (var entry in Main.Active)
            if (entry is WorldSpellCast cast && cast.caster == actor && !cast.detached && !cast.firstWaveReleased) return cast;
        return null;
    }
    protected override bool HoldsCaster => reflectionCount == 0 && !detached;
    protected override bool SurvivesSource => independent || MaintainsSurface() || brush?.HasLiveSurface == true;
    /// <summary>无主出口不占人物身份。放行前看实物，离手后沿用释放时的阵营、位置和功力。</summary>
    private bool independent;
    private Vector3 anchor;
    internal long AuthorId => caster?.data?.id ?? 0;
    internal Kingdom Side => AttackKingdom ?? caster?.kingdom;
    /// <summary>外部器物接续只借用该件原器的挂点。</summary>
    internal Friflo.Engine.ECS.Entity OriginArtifact;
    internal SpellFieldIndex Fields { get; private set; } = SpellFieldIndex.Main;
    /// <summary>本次交锋所在空间的时刻。</summary>
    internal double Now => Batch?.Timeline is { Resolving: true } timeline ? timeline.ContactTime :
        Local?.Time ?? Map.getCurWorldTime();
    internal Actor Caster => caster;
    internal Transform VisualRoot => Root;
    internal string WorldAbility => scopeAbility;
    internal ActiveAbilityTarget Order => order;
    internal WorldSpellBrush Visuals => brush;
    internal Kingdom AttackKingdom => order.AttackKingdom;

    internal GroundCoverageV4.Field Ground(int index) => groundFields != null && groundFields.TryGetValue(index, out var ground)
        ? ground.Field : null;

    /// <summary>平时可直接按阵位取值。接续与分化可能留下编号间隙，必须核对实际编号。</summary>
    internal SpellInstance PartAt(int index)
    {
        var parts=runner.Parts;
        if((uint)index<(uint)parts.Count&&parts[index].Step.Index==index)return parts[index];
        for(int i=parts.Count-1;i>=0;i--)
            if(parts[i].Step.Index==index)return parts[i];
        return null;
    }

    /// <summary>主图和当地战场从同一阵位取得真实起手姿态。</summary>
    internal void PlaceArt(int index, ISpellArtPath path)
    {
        if(PartAt(index) is { } part)path.Place(part.Step);
    }

    internal SpellInstance GroundPart(int index) => groundFields[index].Part;

    internal void PrepareGround(SpellInstance part, in SpellGroundFootprint footprint)
    {
        var field = new GroundCoverageV4.Field(this, footprint, part.Step.FollowPermission);
        field.Refresh();
        (groundFields ??= new()).Add(part.Step.Index, (part, field));
    }
    /// <summary>符箓携带的原施术功力，普通出手沿用当前人物功力。</summary>
    internal float? PowerLevel { get; }
    internal float LocalEffectScale { get; set; } = 1f;
    internal float EffectScale => Local == null ? order.RuntimeData.ResolveEffectScale() : LocalEffectScale;
    /// <summary>第一次主体实际发出时，记录一次已支付的魔法练习。</summary>
    internal Action<SpellInstance> OnReleased { get; set; }
    /// <summary>人物位移、临时接管和一次性物品不能复制。场景及发射许可仍由原施放复核。</summary>
    internal bool Echo(SpellInstance part, Action<SpellEvent> notify) =>
        part.Recipe.Shape is not IWorldSpellBody && !detached && order.WorldScope == null &&
        (Local == null ? SourceAlive && !ModClass.I.SubWorldManager.IsAway(caster) :
            Local.Owns(LocalCaster) && LocalCaster.Alive && LocalCaster.Person != null) &&
        runner.Echo(part, notify);

    internal Action OnEffectPaid { get; set; }
    /// <summary>单次主效由器物认领。直到第一次生效之前都要重新确认那份实物。</summary>
    internal Func<bool> EffectSource { get; set; }
    private bool effectSourceUsed;
    /// <summary>借用基础术的载体可以接收本次投射的真实结果和退场通知。</summary>
    internal bool IsReaction;
    internal Action<SpellEvent, Vector2> OnPrimaryResult { get; set; }
    /// <summary>区分准备中断与真实离手后的落空。</summary>
    internal bool ReleasedForStudy;
    internal Action OnEnded { get; set; }
    /// <summary>需要持续供能的来源按本场经过时间付费。</summary>
    internal Func<float, bool> Sustain;
    /// <summary>卷轴实际发出前确认原纸张仍在持有人手中。</summary>
    internal Func<bool> HasPrepaidSource { get; set; }
    /// <summary>施放结束时归还尚未消耗的纸张。</summary>
    internal Action ReleasePrepaidSource { get; set; }
    /// <summary>一张预付载体只跟随本次主术的首拍。</summary>
    internal TalismanVfxManager.Activation PrepaidVisual { get; set; }

    private float elapsed, priorElapsed;

    /// <summary>效果已经离开身体，归还后续出手所需的占用。</summary>
    internal void ReleaseCaster()
    {
        detached = true;
        FinishActorAction(actionPart?.Released == true, actionPart?.Frame.Age ?? 0f);
    }

    /// <summary>纸上整术已付款。按排程支取后招，不能在纸张消耗后再向使用者收费。</summary>
    internal float? SealedBalance { get; private set; }

    /// <summary>主法体占用的部分不再用于后招。</summary>
    internal void BindPrepaid(float total, SpellRecipe recipe)
    {
        prepaidItem = true;
        SealedBalance = Mathf.Max(0f, total - recipe.UpfrontCost - recipe.EffectCost);
    }

    /// <summary>只有通过排程或真正生效的份额才结转。</summary>
    internal void SpendSealed(float cost)
    {
        if (SealedBalance.HasValue) SealedBalance = Mathf.Max(0f, SealedBalance.Value - cost);
    }

    internal string FundingResource { get; set; } = "wakan";

    internal string ResourceFor(SpellInstance part) => part.Recipe.PaymentResource ?? FundingResource;

    /// <summary>只在实际效果入口预留资源，效果失败时由付款事务归还。</summary>
    internal bool ConfirmEffect(SpellInstance part, Func<bool> apply)
    {
        if (part.EffectPaid || part.Recipe.EffectCost <= 0f || Local != null && !part.IsFollowUp && prepaidItem && EffectSource == null) return apply();
        if (!part.IsFollowUp && EffectSource != null)
        {
            if (effectSourceUsed || !EffectSource() || !apply()) return false;
            effectSourceUsed = part.EffectPaid = true;
            var notifySource = OnEffectPaid;
            OnEffectPaid = null;
            notifySource?.Invoke();
            return true;
        }
        if (Local != null && (Local.Closed || !LocalCaster.Alive)) return false;
        if (part.IsFollowUp && SealedBalance is float remaining)
        {
            if (remaining + .0001f < part.Recipe.EffectCost || !apply()) return false;
            SpendSealed(part.Recipe.EffectCost);
            part.EffectPaid = true;
            return true;
        }
        if (Local != null && LocalCaster.Person == null)
        {
            if (LocalCaster.Resource < part.Recipe.EffectCost || !apply()) return false;
            LocalCaster.Resource -= part.Recipe.EffectCost;
            part.EffectPaid = true;
            return true;
        }
        var buyer = LocalCaster?.Person ?? caster;
        if (buyer?.data == null || !buyer.isAlive() || order.WorldScope?.IsValid() == false) return false;
        using var payment = ConstructionResources.TryBegin(buyer.GetExtend(), ResourceFor(part), part.Recipe.EffectCost);
        if (payment == null || !apply()) return false;
        part.EffectPaid = true;
        payment.Commit();
        if (!part.IsFollowUp && OnEffectPaid is { } notify)
        {
            OnEffectPaid = null;
            notify();
        }
        return true;
    }

    internal DamageOrigin OriginFor(SpellInstance part) =>
        IsReaction || part.IsFollowUp && !part.Recipe.KeepsCastDamageOrigin ? DamageOrigin.Reaction : order.RuntimeData.DamageOrigin;

    internal void ReportFollowRejection(SpellEffectContext effect, string id, string reason, bool missingTarget = false)
    {
        if (Local != null)
        {
            if (missingTarget) Local.MissingTarget++;
            else Local.UnavailableSlot++;
            return;
        }
        Report($"V4 接续取消 · {id} · {reason}", effect.Result.Point, effect.Part.Frame.Age,
            effect.Result.DirectionOr(effect.Part.Frame.Forward), effect.Result.Target, kind: EffectEventKind.Marker);
    }

    /// <summary>实际排入后招后记录成品、阵位数与来向。</summary>
    internal void ReportFollowAccepted(SpellEffectContext effect, string id, SpellRecipe recipe, Vector3 origin, Vector2 direction)
    {
        if (Local != null) return;
        Report($"V4 接续受理 · {id}", origin, effect.Part.Frame.Age, direction, effect.Result.Target,
            kind: EffectEventKind.Marker, strength: recipe.Count, height: recipe.Size.z);
    }

    private WorldSpellCast(string ability, Actor caster, in ActiveAbilityTarget order, int reflectionCount, float? powerLevel,
        string scopeAbility = null, float arrangementRange = 0f, SubWorldCombat.Fighter localCaster = null)
    {
        this.reflectionCount = reflectionCount;
        PowerLevel = powerLevel ?? order.RuntimeData.StoredPower;
        this.ability = ability;
        // 洞天按本场身影对应的本人验修为，不能借主界同位的人或脚点。
        LocalCaster = localCaster;
        var drawing = HeavenScrolls.FigureFor(ability, localCaster?.Person ?? caster);
        crest = HeavenScrolls.Cover(drawing);
        Emphasis = HeavenScrolls.Emphasis(drawing);
        this.scopeAbility = scopeAbility ?? ability;
        this.arrangementRange = arrangementRange;
        this.caster = caster;
        this.order = order;
        support = order.RuntimeData.Extra;
        if (caster != null) BindPower(caster, order.RuntimeData.FundingResource);
        runner = new SpellRunner(this);
    }

    /// <summary>核对整阵坐标后交给通用的正式施放入口。</summary>
    internal static WorldSpellCast Create(string ability, SpellRecipe recipe, Actor caster, in ActiveAbilityTarget order,
        Vector2? resolvedPoint = null, Vector3? sourcePoint = null, int reflectionCount = 0, float? powerLevel = null,
        string scopeAbility = null, string scopeFollow = null, float arrangementRange = 0f)
    {
        recipe = Preparation.Adjust(recipe, order.RuntimeData.PreparationDelta);
        if (recipe.Shape is IWorldSpellBody body && !body.CanSchedule(recipe)) return null;
        var scopedOrder = order;
        if (order.WorldScope is { } scope && scopeFollow != null)
        {
            // 共用同一场作用时，只允许前后两段都获准使用的地块。
            var combined = new ConstructionWorldScope(scope.IsValid,
                (id, tile) => scope.Allows(scopeAbility ?? ability, tile) && scope.Allows(scopeFollow, tile) &&
                    (id == ability || id == scopeAbility || scope.Allows(id, tile)),
                scope.AllowsTravelArrival);
            scopedOrder = new ActiveAbilityTarget(order.Object, order.Position, order.SelectionArea, order.ExplicitTargets,
                order.AttackKingdom, order.RuntimeData, combined);
        }
        var cast = new WorldSpellCast(ability, caster, scopedOrder, reflectionCount, powerLevel, scopeAbility,
            recipe.Companions == null && recipe.Arrangement?.Mode == SpellArrangementMode.Spread ? arrangementRange : 0f);
        Vector3 aim = order.Position;
        if (resolvedPoint.HasValue)
        {
            aim.x = resolvedPoint.Value.x;
            aim.y = resolvedPoint.Value.y;
        }
        if (recipe.Shape is IWorldSpellResolvedAim resolver)
        {
            var resolved = resolver.ResolveAim(caster, scopedOrder, out aim);
            if (resolved == null) return null;
            recipe = recipe.Copy(resolved);
        }
        Vector3 source = sourcePoint ?? new(caster.current_position.x, caster.current_position.y, caster.position_height);
        Vector2 direction = aim - source;
        if (direction.sqrMagnitude < 1e-6f) direction = caster?.is_looking_left == true ? Vector2.left : Vector2.right;
        return cast.runner.Schedule(recipe, new CastAim(source, aim, direction, order.Object?.getID() ?? 0))
            ? cast : null;
    }

    /// <summary>固定出口与人物共用施法、碰撞和释放通知。无主时必须由出口提供真实功力和支付许可。</summary>
    internal static WorldSpellCast Emit(SpellPort port, SpellRecipe recipe, Actor person, Kingdom side, float power,
        Vector3 source, ActiveAbilityTarget order, Func<bool> canRelease, Func<Vector3?> outlet = null)
    {
        var spell = port.Spell;
        if (person == null)
        {
            if (!port.Independent || World.world == null || !canRelease()) return null;
            order = new ActiveAbilityTarget(order.Object, order.Position, order.SelectionArea, order.ExplicitTargets,
                side, order.RuntimeData, order.WorldScope);
        }
        return ProjectAt(spell.Id, recipe, person, source, order, spell.Id, canRelease, outlet, 1,
            spell.Range, true, person == null ? power : null);
    }

    /// <summary>人物持有的器物从给定挂点施放基础术，人物继续执行自己的动作。</summary>
    internal static WorldSpellCast Project(string ability, SpellRecipe recipe, Actor caster, Vector3 source,
        in ActiveAbilityTarget order, string carrierAbility, Func<bool> canRelease, Func<Vector3?> outlet = null, float openingSide = 1f,
        float range = 0f, bool allowDistant = false) =>
        ProjectAt(ability, recipe, caster, source, order, carrierAbility, canRelease, outlet, openingSide, range, allowDistant, null);

    private static WorldSpellCast ProjectAt(string ability, SpellRecipe recipe, Actor caster, Vector3 source,
        ActiveAbilityTarget shot, string carrierAbility, Func<bool> canRelease, Func<Vector3?> outlet,
        float openingSide, float range, bool allowDistant, float? independentPower)
    {
        var input = new PixelWorldCastInput(caster, shot.Position, opponents: shot.AttackKingdom, options: shot);
        if (!independentPower.HasValue)
            return (WorldSpellCast)Start(ability, input, _ => Prepare(), ownsCaster: false, allowDistant: allowDistant);
        var ready = Prepare();
        return ready == null ? null : (WorldSpellCast)Enlist(ability, input, ready, World.world);

        WorldSpellCast Prepare()
        {
            var cast = Create(ability, recipe, caster, shot, sourcePoint: source, powerLevel: independentPower,
                scopeAbility: carrierAbility, scopeFollow: ability);
            if (cast == null) return null;
            cast.independent = independentPower.HasValue;
            cast.anchor = source;
            cast.detached = true;
            cast.projectileOutlet = outlet;
            cast.projectileOpeningSide = openingSide;
            cast.projectileRange = range;
            cast.HasPrepaidSource = canRelease;
            return cast;
        }
    }

    /// <summary>把已有招式的结果交给原有词条执行，并把人物控制留给原招式。</summary>
    internal static WorldSpellCast StartExternal(string ability, SpellRecipe recipe, Actor caster,
        ActiveAbilityTarget order, in SpellEvent result, Vector2 forward, bool externalOpen,
        string scopeAbility, string scopeFollow)
    {
        // 原目标可能已在首击后回收。后招仍有落点，不能再读取已销毁目标的身份。
        if (order.Object != null && order.Object.isRekt())
            order = new ActiveAbilityTarget(null, order.Position, order.SelectionArea, order.ExplicitTargets,
                order.AttackKingdom, order.RuntimeData, order.WorldScope);
        if (order.WorldScope is { } scope)
        {
            var combined = new ConstructionWorldScope(scope.IsValid,
                (id, tile) => scope.Allows(scopeAbility, tile) &&
                    (scopeFollow == null || scope.Allows(scopeFollow, tile)) &&
                    (id == ability || id == scopeAbility || scope.Allows(id, tile)),
                scope.AllowsTravelArrival);
            order = new ActiveAbilityTarget(order.Object, order.Position, order.SelectionArea, order.ExplicitTargets,
                order.AttackKingdom, order.RuntimeData, combined);
        }
        var input = new PixelWorldCastInput(caster, result.Point, forward.x >= 0f, order.AttackKingdom);
        var cast = (WorldSpellCast)Start(ability, input,
            _ => new WorldSpellCast(ability, caster, order, 0, null) { detached = true }, ownsCaster: false);
        if (cast == null) return null;
        cast.externalOpen = externalOpen;
        Vector3 source = SpatialActorPose.Foot(caster);
        cast.externalSource = cast.runner.ExternalSource(recipe,
            new CastAim(source, order.Position, forward, order.Object?.getID() ?? 0));
        cast.SubmitExternal(result);
        return cast;
    }

    /// <summary>同一次原招式的各次接触共用词条限额。</summary>
    internal void SubmitExternal(in SpellEvent result) => runner.Emit(externalSource, result);

    /// <summary>原招式已经收势，已经发出的后招按自己的时间结束。</summary>
    internal void FinishExternal(double retainThrough = 0d)
    {
        externalOpen = false;
        externalUntil = retainThrough;
    }

    private double externalUntil;
    private Dictionary<int, PreparedProjectileGuard> openingGuards;
    /// <summary>已确认编排的施法源画稿随本次施放和实际回执推进。</summary>
    internal SpellSourceRuntime Sources { get; private set; }

    protected override void Begin(PixelWorldCastInput input)
    {
        brush = Own(new WorldSpellBrush(Root) { Cast = this });
        if (firstWaveReleased)
        {
            ResumeClock(input.Options is SpellFlightArchive saved ? saved.ClockAge : elapsed);
            ResumeArt();
        }
    }

    protected override void Advance(float elapsed)
    {
        if (Sustain?.Invoke(elapsed) == false || order.WorldScope?.IsValid() == false || detached && !firstWaveReleased && HasPrepaidSource?.Invoke() == false)
        {
            Cancel();
            return;
        }
        brush.Begin(elapsed);
        if (Local != null)
        {
            Models.Begin();
            if (LocalCaster.Active && !runner.Completed) projectBody?.Invoke(elapsed);
            if (!LocalCaster.Active)
                foreach (var part in runner.Parts)
                    if (RequiresBody(part)) part.Ended = true;
        }
        if (!detached && (casterActionControl?.Interrupted == true ||
            PresentAuthor is { } author && (author.isInMagnet() || CombatControl.BlocksCast(author))))
            interruptedWaves = true;
        priorElapsed = this.elapsed;
        this.elapsed = elapsed;
        if (Sources != null)
        {
            bool alive = LocalCaster?.Alive ?? SourceAlive;
            if (interruptedWaves || !alive) Sources.Withdraw(elapsed, alive);
        }
        strike?.Advance(elapsed - strike.Start);
        using (Core.Performance.FrameWorkTrace.Measure("combat", "spell.advance")) runner.Predict(elapsed, Batch.Timeline, StepTime, Id);
    }

    internal override void SettleStep()
    {
        runner.Settle();
        if (openingGuards != null || readyGuards is { Count: > 0 }) JoinDefenders();
        ObserveAttack(elapsed);
        AdvanceActorAction(elapsed);
        if (!detached && firstWaveReleased && reflectionCount == 0 &&
            order.WorldScope == null && !externalOpen && CanLeaveToWorld()) ReleaseCaster();
    }

    /// <summary>一次确认后发布全部阵位，保留本轮的短命中反馈和余势。</summary>
    protected override void Present()
    {
        using var measure = Core.Performance.FrameWorkTrace.Measure("combat", "spell.present");
        foreach (var part in runner.Parts)
        {
            if (part.Ended) continue;
            // 仍在场的阵位持有同一件器形。改用折线取样、停时或由他物投送，
            // 都不能因为本拍没有重新创建图形就丢了下一拍要用的刃尖和握点。
            if (part.InTransit || part.Started && part.Step.Shape is ISpellPartArt)
                brush.ContinueArt<IDisposable>(part.Step.Index);
            if (part.Sortie != null) brush.DrawFormation(part, runner.Parts.Count > 24 ? 3 : 1);
        }
        crest?.Draw(brush,runner.Parts,elapsed,ref formationView);
        PresentOutlet();
        runner.Draw(brush, SpellV4Decorations.Painters);
        if (Local == null && PixelFxExport.Recording)
        {
            foreach (var part in runner.Parts)
            {
                if (!part.Released || part.Ended || part.InTransit || part == externalSource) continue;
                var volume = part.Volume;
                PixelFxExport.Drawn(caster?.data?.id ?? 0, Id, ability, part.Recipe.Shape.GetType().Name,
                    "spell:volume", volume.Centre, 2 * volume.Half);
            }
        }
        brush.Publish();
        if (!externalOpen && (Local?.Time ?? Map.getCurWorldTime()) >= externalUntil && runner.Completed &&
            !brush.HasAftermath && Local?.Pending != true)
        {
            if(firstWaveReleased && support is {Answered:false}) Reply(false,0);
            Complete();
        }
    }

    /// <summary>依附原身的法体在人物离场时结束。</summary>
    private static bool RequiresBody(SpellInstance part) => part.Step.Shape is IWorldSpellBody or IWorldSpellSelfFollow or BeatShape { Attached:true } ||
        part.Recipe.NeedsMotion || part.Recipe.WornProtection;

    /// <summary>地面已铺开或只剩离身后招时允许接下一招。</summary>
    private bool CanLeaveToWorld()
    {
        if (runner.Completed) return true;
        if (runner.Parts.Count == 0 || controls is { Count: > 0 }) return false;
        for (int i = 0; i < runner.Parts.Count; i++)
        {
            var part = runner.Parts[i];
            if (RequiresBody(part)) return false;
            if (part.IsFollowUp) continue;
            // 已经独立的阵势不需要继续占用脚点。本人尚须维持的下一拍仍能被打断。
            if (!part.Released)
            {
                if (part.Recipe.Arrangement?.Independent == true && part.Recipe.Source == null) continue;
                return false;
            }
            if (part.Step.Shape is GroundAreaV4.AreaShape or PlacedArt { Independent:true } or BeatShape { Attached:false })
            {
                if (part.InTransit || part.Frame.Age < .45f) return false;
                continue;
            }
            if (actorAction != null || !SpellV4Catalog.CanMoveDuringCast(part.Recipe)) return false;
        }
        return true;
    }

    protected override void OnCancel()
    {
        cancelling = true;
        FinishWarning(false);
        Sources?.Close();
        Fields.Remove(this);
        FinishActorAction(false, 0f);
        runner.Cancel();
        if (openingGuards != null)
            foreach (var guard in openingGuards.Values) guard.Dispose();
        openingGuards?.Clear();
        WithdrawPrepaidVisual();
        ReleasePrepaidSource?.Invoke();
        OnEnded?.Invoke();
    }

    /// <summary>人物动作随真实准备、释放和持续阶段推进。</summary>
    private void AdvanceActorAction(float elapsed)
    {
        if (actorAction == null) return;
        SpellInstance part = actionPart;
        Vector2 direction = part.Step.Forward;
        if (part.Recipe.Arrangement?.Mode is SpellArrangementMode.Spread or SpellArrangementMode.Ring)
            direction = part.Step.CastForward;
        else if (part.Recipe.PoseOncePerFormation && part.Recipe.Layout == SpellLayout.Fan)
        {
            float angle = (part.Recipe.Count - 1) * .5f * part.Recipe.Spacing;
            direction = Quaternion.AngleAxis(angle, Vector3.forward) * (Vector3)direction;
        }
        if (!part.Released)
        {
            float windup = part.Recipe.Preparation;
            float age = elapsed - part.PausedSeconds - part.PreparationAt;
            actorAction.Set(ActorActionPhase.Prepare, windup > 0f ? age / windup : 1f, direction);
            return;
        }
        bool holdsBody = part.Step.Shape is IWorldSpellBody or BeatShape { Attached:true } || actorAction.Id == ActorActionId.Channel;
        float duration = holdsBody ? part.Duration : actorAction.Clip.Action;
        float progress = duration > 0f ? (part.Frame.Age + part.TransitAge) / duration : 1f;
        if (casterActionControl != null)
        {
            casterActionControl.Interruptible = false;
            casterActionControl.SetStability(holdsBody, false);
        }
        if (part.Step.Shape is BeatShape { Attached:true } stroke) progress=stroke.Motion(part.Frame.Age);
        actorAction.Set(ActorActionPhase.Act, progress, direction);
        if (!holdsBody && progress >= 1f) FinishActorAction(true, part.Frame.Age);
    }

    /// <summary>释放以后继续收势，未出手就被打断时马上交还人物。</summary>
    private void FinishActorAction(bool released, float actionAge)
    {
        ActorAction action = actorAction;
        actorAction = null;
        actionPart = null;
        casterActionControl?.Dispose();
        casterActionControl = null;
        if (action == null) return;
        if (released && SourceAlive && !cancelling)
            action.ReleaseToRecovery(Map.getCurWorldTime(), actionAge);
        else action.Dispose();
    }

    bool ISpellWorldParts.BeginPart(SpellInstance part)
    {
        if (!CanPrepareWave(part)) return false;
        if (!CheckOffering(part, false)) return false;
        if (part.Recipe.MemberRange > 0f && Local == null)
        {
            if (!SpellV4Catalog.TryGet(part.Recipe.FollowPermission, out var definition)) return false;
            var memberAim = new ActiveAbilityTarget(null, part.Step.Aim, worldScope: order.WorldScope);
            if ((!AlreadyOffered(part.Recipe) && definition.Ready?.Invoke(caster) == false) || definition.AimRule?.Invoke(caster, memberAim) == false) return false;
        }
        if (Local == null && part.Step.Shape is GroundBurstV4.Placed burst && !burst.CanPlace(this, part.Step, part.Volume)) return false;
        if (part.Step.Shape is GroundAreaV4.AreaShape ground) ground.Prepare(this, part);
        bool actsAgain = Local == null && !part.Recipe.FormsRing && part.Step.LeadsWave && part.Recipe.Arrangement != null &&
            (!part.Recipe.Arrangement.Independent || !firstWaveReleased);
        bool overlapsOpening = actsAgain && part.Recipe.Opening.Seconds > 0f && actionPart is { Released: false };
        if (actsAgain && actionPart != null && !overlapsOpening)
            FinishActorAction(actionPart.Released, actionPart.Frame.Age);
        var body = part.Step.Shape as IWorldSpellBody;
        if (body != null && (Local == null || body is ISceneBody))
        {
            IWorldSpellControl control = body.Prepare(part, this);
            if (control == null) return false;
            (controls ??= new()).Add(part.Step.Index, control);
        }
        else if (part.Step.Shape is ISpellPartArt art && Local != null) art.Bind(this, part);
        if (Local != null) return true;
        bool needsPose = actsAgain || part.Step.FormationIndex == 0 || body != null && !part.Recipe.PoseOncePerFormation;
        if (actionPart != null || !needsPose || StartActorAction(part, body == null)) return true;
        if (part.Recipe.FormsRing || part.Recipe.Source != null) interruptedWaves = true;
        return false;
    }

    private bool StartActorAction(SpellInstance part, bool needsControl)
    {
        if (part.IsFollowUp || reflectionCount != 0 || detached || PowerLevel != null) return true;
        if (needsControl)
        {
            casterActionControl = ActorActionControl.TryStart(caster.id, stopMovement: false);
            if (casterActionControl == null) return false;
            casterActionControl.Interruptible = true;
        }
        actionPart = part;
        actorAction = ActorActions.Begin(caster, SpellActorActions.Resolve(ability, part.Recipe),
            part.Recipe.Arrangement?.Mode is SpellArrangementMode.Spread or SpellArrangementMode.Ring ? part.Step.CastForward : part.Step.Forward);
        return true;
    }

    void ISpellWorldParts.UpdatePreparation(SpellInstance part)
    {
        PrepareOutlet(part);
        if (part.Step.Shape is ICombatTravel travel) brush.PrepareTravel(part, travel.Step);
        if (part.Recipe.Swarm != null) LockGroupAim(part);
        if (part.Recipe.Source != null) UpdateSourceAim(part);
        if (Local != null)
        {
            if (part.Step.Shape is ISceneBody or ISceneLaunch && part.Step.Shape is IWorldSpellLaunch bodyLaunch)
                bodyLaunch.UpdateLaunch(this, part);
            return;
        }
        if (part.Recipe.Opening.Seconds > 0f && part.Step.LeadsWave && actionPart != part && !part.IsFollowUp &&
            !detached && PowerLevel == null && reflectionCount == 0 &&
            elapsed - part.PausedSeconds >= part.Step.Start - .12f && actionPart is not { Released: false })
        {
            if (actionPart != null) FinishActorAction(true, actionPart.Frame.Age);
            StartActorAction(part, needsControl: true);
        }
        if ((part.Recipe.FormsRing || part.Recipe.Opening.Seconds > 0f) && detached && projectileOutlet?.Invoke() is { } outlet)
        {
            movingOutlet = outlet;
            part.MoveOrigin(outlet, part.NominalForward);
        }
        else if (part.Step.Shape is IWorldSpellLaunch launch)
        {
            var step = part.Step;
            launch.UpdateLaunch(this, part);
            // 画稿仍需起手回调。器物独立投送时，原术的握持点从实际出口计算，不能被人物手部覆盖。
            if (detached && !part.IsFollowUp && part.Recipe.Source == null && projectileOutlet?.Invoke() is { } mount)
            {
                movingOutlet = mount;
                var aim = new CastAim(mount, step.Aim, step.Forward, step.TargetId);
                part.MoveOrigin(part.Recipe.Origin(aim.InWorld(this), step.Aim), step.Forward, step.Aim, step.TargetId);
            }
        }
        else if (part.Recipe.Source == null && ((part.Recipe.FormsRing || part.Recipe.Opening.Seconds > 0f) && part.Recipe.Arrangement?.Independent != true ||
                  part.Recipe.Arrangement is { Mode: SpellArrangementMode.Spread, Independent: false }) && !detached &&
                 !part.IsFollowUp && PowerLevel == null && reflectionCount == 0)
        {
            var aim = new CastAim(new Vector3(caster.current_position.x, caster.current_position.y, caster.position_height),
                part.Step.Aim, part.Recipe.Opening.Seconds > 0f ? part.Step.CastForward : part.Step.Forward, part.Step.TargetId);
            part.MoveOrigin(part.Recipe.Origin(aim.InWorld(this), part.Step.Aim), aim.Forward);
        }
    }

    /// <summary>锁定受术者的起点随人移动。范围内寻敌的每拍在预警开始时固定落点。</summary>
    private void UpdateSourceAim(SpellInstance part)
    {
        SpellSource source = part.Recipe.Source;
        CastStep step = part.Step;
        if (source.SearchRadius > 0f)
        {
            if (part.AimLocked || step.Start - (elapsed - part.PausedSeconds) > source.LockAhead) return;
            part.AimLocked = true;
            Vector2 centre = step.Aim;
            float angle = step.FormationIndex * 2.39996f + (step.Index - step.FormationIndex) * .78f;
            Vector2 focus = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (.7f * source.SearchRadius);
            Vector2 aim = Allows(focus, step.FollowPermission) ? focus : centre;
            float nearest = float.PositiveInfinity;
            long selected = 0;
            if (Local != null)
            {
                foreach (var unit in LocalTargets(centre, source.SearchRadius)) Consider(unit.Id, unit.Foot, unit.Foot.z);
            }
            else
            {
                var enemies = new CombatTargeting.CastEnemies(AuthorId, Side);
                foreach (Actor enemy in CombatTargeting.EnemiesAround(centre, source.SearchRadius, enemies))
                    Consider(enemy.id, enemy.current_position, enemy.position_height);
            }
            part.MoveOrigin(aim, step.Forward, aim);

            void Consider(long id, Vector2 foot, float height)
            {
                float distance = (foot - focus).sqrMagnitude;
                if (height > part.Volume.Half.z || !Allows(foot, step.FollowPermission) ||
                    distance > nearest || distance == nearest && id >= selected) return;
                aim = foot;
                nearest = distance;
                selected = id;
            }
        }
        else if (source.Delivery == SpellDelivery.Recipient || part.Recipe.SharesEffect ||
                 source.Delivery == SpellDelivery.Site && step.TargetId != 0 && part.Recipe.Shape is IWorldSpellPlacement)
        {
            Vector3 aim;
            if (Local != null)
            {
                var recipient = step.TargetId != 0 ? Local.Find(step.TargetId) : LocalCaster;
                if (recipient is not { Alive: true }) return;
                aim = recipient.Foot;
            }
            else
            {
                Actor target = step.TargetId != 0 ? World.world.units.get(step.TargetId) : caster;
                if (target?.data == null || !target.isAlive()) return;
                aim = SpatialActorPose.Foot(target);
            }
            if (part.Recipe.GroundAim) aim.z = 0f;
            // 站点在出手前重新跟随目标时，仍需把有效刃带对准脚点。
            if (source.Delivery == SpellDelivery.Site)
                aim -= (Vector3)step.Forward * part.Step.Shape.ContactOffset(part.Frame.Size);
            Vector3 origin = step.Origin + (aim - step.Aim);
            if (source.Delivery == SpellDelivery.Recipient) origin.z = source.Height;
            part.MoveOrigin(origin, step.Forward, aim);
        }
    }

    void ISpellWorldOpening.DrawDelivery(SpellInstance part)
    {
        SpellSourceRuntime.DrawDelivery(brush, part);
    }

    SpellContact? ISpellWorldOpening.TraceDelivery(SpellInstance part, Vector3 from, Vector3 to) =>
        ProbeDelivery(part, from, to);

    private SpellContact? ProbeDelivery(SpellInstance part, Vector3 from, Vector3 to)
    {
        float wall = FindFlightWall(from, to, .09f, part.Step.FollowPermission);
        if (ProbeBarrier(part, from, to, .12f, default, delivery: true) is { } hit && hit.Fraction < wall)
            return new SpellContact(hit.Fraction, hit.Result, hit.Confirm, () => ProbeDelivery(part, from, to));
        if (wall > 1f) return null;
        return new SpellContact(wall, new SpellEvent(SpellEventKind.Obstacle, Vector3.Lerp(from, to, wall),
            direction: part.Step.Forward));
    }

    bool ISpellWorldOpening.PlanOpening(SpellRecipe recipe, IReadOnlyList<CastStep> steps, in CastAim aim, SpellEffectContext? trigger) =>
        (Sources ??= new SpellSourceRuntime(this)).Plan(steps, recipe, aim, trigger);

    bool ISpellWorldOpening.ContinueOpening(SpellInstance part, float local, out bool wait) =>
        Sources.Continue(part, local, elapsed, out wait);

    void ISpellWorldOpening.PrepareBody(SpellInstance part)
    {
        if (part.Recipe.Source != null)
        {
            if (CanPrepareWave(part)) Sources?.Prepare(part, elapsed);
            else Sources?.Finish(part.Step.Index, elapsed, false);
        }
        if (!part.Recipe.GuardsOpening || !part.Recipe.FormsRing || !CanPrepareWave(part) || HasPrepaidSource != null ||
            elapsed - part.PausedSeconds - part.PreparationAt < SpellRingFormation.FormSeconds ||
            !Allows(part.Frame.Position, part.Step.FollowPermission)) return;
        if (Local != null)
        {
            PrepareLocalGuard(part);
            return;
        }
        var guards = openingGuards ??= new();
        if (!guards.TryGetValue(part.Step.Index, out var guard))
        {
            guard = new PreparedProjectileGuard(caster, AttackKingdom ?? caster.kingdom, 48f,
                (point, travel, force) => runner.Emit(part, new SpellEvent(SpellEventKind.Intercepted, point,
                    amount: force, direction: -((Vector2)travel).normalized)));
            guards.Add(part.Step.Index, guard);
        }
        var volume = part.Volume;
        guard.Place(volume.Centre, Mathf.Max(.38f, volume.Half.x));
    }

    private void ReleaseOpeningGuard(SpellInstance part)
    {
        if (Local != null) EndLocalGuard(part);
        if (openingGuards == null || !openingGuards.TryGetValue(part.Step.Index, out var guard)) return;
        part.RemainingForce *= guard.Remaining;
        guard.Dispose();
        openingGuards.Remove(part.Step.Index);
    }

    float ISpellWorldOpening.OpeningSide => projectileOpeningSide;

    Vector3 ISpellWorldOpening.OpeningAnchor(SpellInstance part)
    {
        if (part.IsFollowUp || detached || part.Recipe.Swarm?.FromBody == true ||
            PowerLevel != null || reflectionCount != 0 ||
            part.Recipe.Arrangement is { Independent: true } && firstWaveReleased) return part.NominalOrigin;
        Vector2 floor = Local == null ? caster.current_position : LocalCaster.Foot;
        return new Vector3(floor.x, floor.y, part.NominalOrigin.z);
    }

    bool ISpellWorldParts.CanRelease(SpellInstance part)
    {
        if (!CanPrepareWave(part)) return false;
        if (part.Recipe.Source != null && (Sources?.CanRelease(part) != true ||
            !Allows(part.SourceOutlet, part.Step.FollowPermission))) return false;
        if (!part.IsFollowUp && HasPrepaidSource?.Invoke() == false) return false;
        if (projectileRange > 0f && !part.IsFollowUp) part.LimitAim(projectileRange);
        if ((part.Recipe.FormsRing || part.Recipe.Opening.Seconds > 0f) &&
            FindFlightWall(part.OpeningAnchor, part.Step.Origin, part.Volume.Half.z, part.Step.FollowPermission) <= 1f)
            return false;
        if (Local == null && !part.IsFollowUp && reflectionCount == 0 && !detached &&
            !(part.Recipe.Arrangement?.Independent == true && firstWaveReleased) &&
            (interruptedWaves || casterActionControl?.Interrupted == true || caster.isInMagnet() || CombatControl.BlocksCast(caster)))
            return false;
        if (Ground(part.Step.Index) is { } field)
        {
            field.Refresh();
            if (field.Active.Count == 0) return false;
        }
        bool permitted = controls != null && controls.TryGetValue(part.Step.Index, out IWorldSpellControl control)
            ? control.CanRelease()
            : ((ISpellWorld)this).CanPlace(part.Step, part.Volume);
        return permitted && CheckOffering(part, true);
    }

    /// <summary>本人后拍可以被打断，已经布下的独立阵势按世界时钟展开。</summary>
    private bool CanPrepareWave(SpellInstance part)
    {
        if (Local != null) return !Local.Closed && (LocalCaster.Alive && (!interruptedWaves || part.IsFollowUp) ||
            firstWaveReleased && !RequiresBody(part) && (part.IsFollowUp || part.Recipe.Arrangement?.Independent == true));
        if (independent) return firstWaveReleased || HasPrepaidSource?.Invoke() == true;
        if (part.IsFollowUp) return SourceAlive;
        if (part.Recipe.Source != null) return SourceAlive && !interruptedWaves;
        if (part.Recipe.Arrangement is not { } arrangement) return SourceAlive;
        if (arrangement.Independent && firstWaveReleased) return true;
        return SourceAlive && !interruptedWaves;
    }

    Vector3 ISpellWorldMotion.PositionAt(SpellInstance part, float age, Vector3 planned)
    {
        if (part.Recipe.Joint && ReadPulse(part.Step.Index) is {Carrier:>0} post)
            return ImmortalArts.Carried(this,part,post,planned);
        return (Local == null || part.Step.Shape is ISceneMotion) && part.Step.Shape is IWorldSpellMotion motion
            ? motion.PositionAt(this, part, age, planned) : planned;
    }

    bool ISpellWorldTime.HoldBody(SpellInstance part) =>
        (!part.Released && !part.IsFollowUp && reflectionCount == 0 || part.Step.Shape is IWorldSpellBody) &&
        !(part.Recipe.Arrangement?.Independent == true && firstWaveReleased) &&
        TimeStopV4.Stops(Fields.Stops, (object)LocalCaster ?? (object)caster?.data ?? this, Foot, Now);

    float ISpellWorldTime.TravelFraction(SpellInstance part, Vector3 from, Vector3 to) =>
        part.Step.Shape is IWorldSpellBody || part.Frame.Age >= part.Duration ||
        part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still && from == to
            ? 1f : TimeStopV4.TravelFraction(Fields.Stops, from, to, Now);

    void ISpellWorldParts.EndPart(SpellInstance part)
    {
        if (!cancelling && part.Released)
        {
            if (part.Recipe.Withdrawal != null) part.Recipe.Withdrawal(part.Frame, brush);
            else if (part.Recipe.Shape is InkScreen screen) screen.Withdraw(brush, part.Frame);
        }
        EndMotion(part.Step.Index);
        if (warning?.Stage == part.Step.Index) FinishWarning(true);
        ReleaseOpeningGuard(part);
        pulses?.Remove(part.Step.Index);
        groundFields?.Remove(part.Step.Index);
        if (part == outletLead)
        {
            if (!part.Released) WithdrawPrepaidVisual();
            outletLead = null;
        }
        TimeStopV4.End(Fields.Stops, part);
        if (actionPart == part) FinishActorAction(part.Released, part.Frame.Age);
        if (controls == null || !controls.TryGetValue(part.Step.Index, out IWorldSpellControl control)) return;
        controls.Remove(part.Step.Index);
        control.Dispose();
    }

    internal bool Allows(Vector2 point) => Local?.Contains(point) ?? Allows(Tile(point));

    internal bool Allows(Vector2 point, string permission) => Local?.Contains(point) ?? Allows(Tile(point), permission);

    internal bool Allows(WorldTile tile, string permission = null) => tile != null &&
        order.WorldScope?.Allows(scopeAbility, tile) != false &&
        (permission == null || permission == scopeAbility || order.WorldScope?.Allows(permission, tile) != false);

    private static WorldTile Tile(Vector2 point) =>
        World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    bool ISpellWorld.CanPlace(in CastStep step, in SpellVolume volume)
    {
        if (Local != null) return Allows(step.Origin) && Allows(step.Aim) && Allows(volume.Centre) &&
            (step.Shape is not IScenePlacement local || local.CanPlace(this, step, volume)) &&
            (step.Shape is not GroundAreaV4.AreaShape || !Local.Wall(Vector2Int.FloorToInt(step.Aim)));
        if (!step.IsFollowUp && arrangementRange > 0f &&
            ((Vector2)step.Aim - caster.current_position).sqrMagnitude > arrangementRange * arrangementRange) return false;
        if (step.Shape is GroundAreaV4.AreaShape ground) return ground.CanPlace(this, step);
        if (step.Shape is GroundBurstV4.Placed burst) return burst.CanPlace(this, step, volume);
        if (!Allows(step.Aim, step.FollowPermission) || !Allows(step.Origin, step.FollowPermission) ||
            !Allows(volume.Centre, step.FollowPermission)) return false;
        if (step.Shape is IWorldSpellPlacement placement && !placement.CanPlace(this, step, volume)) return false;
        if (volume.Bottom > .05f || order.WorldScope == null) return true;
        float reach = volume.Reach;
        Vector2 position = volume.Centre;
        for (int row = Mathf.FloorToInt(position.y - reach); row <= Mathf.FloorToInt(position.y + reach); row++)
        for (int column = Mathf.FloorToInt(position.x - reach); column <= Mathf.FloorToInt(position.x + reach); column++)
            if (!Allows(new Vector2(column, row), step.FollowPermission)) return false;
        return true;
    }

    void ISpellWorld.CollectContacts(SpellInstance part, in SpellFrame next, List<SpellContact> results)
    {
        if (controls != null && controls.TryGetValue(part.Step.Index, out IWorldSpellControl control))
        {
            control.CollectContacts(next, results, brush);
            if (Local != null) ClipLocalTouches(part, results);
            return;
        }
        SpellEventKind query = (Local == null || part.Step.Shape is ISceneContacts) && part.Step.Shape is IWorldSpellContacts contacts
            ? contacts.CollectContacts(this, part, next, results)
            : part.Queries;
        if (part.Recipe.Source is { DeliversProjectile: true })
        {
            const SpellEventKind barriers = SpellEventKind.Obstacle | SpellEventKind.Blocked;
            query |= barriers & ~part.Recipe.Contact.Query;
        }
        SpellVolume first = part.Volume;
        SpellVolume last = part.VolumeAt(next);
        Vector3 from = part.Frame.Position, to = next.Position;
        bool tip = part.Step.Shape is ITipLanding;
        float before = tip ? from.z : first.Bottom, after = tip ? to.z : last.Bottom;
        if ((query & SpellEventKind.Ground) != 0 && after < before && after <= 0f)
        {
            float at = Mathf.Clamp01(before / (before - after));
            Vector3 point = Vector3.Lerp(from, to, at);
            point.z = 0f;
            if (Allows(point))
            {
                bool water = (query & SpellEventKind.WaterReached) != 0 && (Local?.Wet(Vector2Int.FloorToInt(point)) ?? SpellMaterialEffects.IsWater(point));
                results.Add(new SpellContact(at, water
                    ? new SpellEvent(SpellEventKind.WaterReached, point, direction: next.Forward, subject: SpellSubject.Tile)
                    : new SpellEvent(SpellEventKind.Ground, point, direction: next.Forward,
                        ground: WorldSpellEffects.LandingFootprint(part, point, next.Forward))));
            }
        }
        if (query == SpellEventKind.None && part.Step.Shape is ISceneContacts)
        {
            if (Local != null) ClipLocalTouches(part, results);
            return;
        }
        if (Local != null && CollectSceneMotion(part, query, first, last, from, next, results)) return;
        if ((query & SpellEventKind.Obstacle) != 0)
        {
            float at = FindFlightWall(from, to, Mathf.Max(first.Half.z, last.Half.z), part.Step.FollowPermission);
            if (at <= 1f)
            {
                Vector3 point = Vector3.Lerp(from, to, at);
                bool repairsTarget = part.Recipe.Source != null &&
                    Vector2Int.FloorToInt(point) == Vector2Int.FloorToInt(part.Step.Aim) &&
                    Allows(point, part.Step.FollowPermission) &&
                    (RecipeComposer.AvailableEvents(part.Recipe) & SpellEventKind.Repaired) != 0;
                if (!repairsTarget)
                    results.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, direction: next.Forward)));
            }
        }
        float radius = Mathf.Max(SpellScale.Horizontal(first.Half), SpellScale.Horizontal(last.Half));
        bool canBlock = Local != null
            ? ((query | part.Queries) & (SpellEventKind.Obstacle | SpellEventKind.Blocked)) != 0
            : (query & SpellEventKind.Blocked) != 0;
        if (canBlock && ProbeBarrier(part, from, to, radius, next.Velocity) is { } barrier)
            results.Add(barrier);
        if ((query & SpellEventKind.Actor) == 0) return;
        SweepActors(part, first, last, from, to, next, results);
    }

    /// <summary>只对确实交叠的防面保留复核入口。复核不会重复推进形体或写入命中记录。</summary>
    private SpellContact? ProbeBarrier(SpellInstance part, Vector3 from, Vector3 to, float radius, Vector3 velocity, bool delivery = false)
    {
        SpellContact candidate;
        if (Local != null)
        {
            if (!LocalBarrier(part, from, to, radius, out candidate)) return null;
        }
        else
        {
            Action<ActionSimulation.FlightReflection> reflect = !delivery && reflectionCount < 2 &&
                part.Step.Shape == SpellV4Content.Fireball.Shape
                ? hit => ReflectFireball(part, hit, velocity) : null;
            if (!ActionSimulation.FindFlightBarrier(from, to, radius,
                    Side, AuthorId, part.ContactForce, float.PositiveInfinity,
                    out float at, out Vector3 intercepted, out Action confirm, reflect)) return null;
            candidate = new SpellContact(at, new SpellEvent(SpellEventKind.Blocked, intercepted,
                amount: delivery ? part.ContactForce : 0f, direction: delivery ? part.Step.Forward : part.Frame.Forward), confirm);
        }
        if (delivery) return candidate;
        return new SpellContact(candidate.Fraction, candidate.Result, candidate.Confirm,
            () => ProbeBarrier(part, from, to, radius, velocity));
    }

    /// <summary>两个空间使用同一个时间片、运动包围范围和连续求交。各自只提供候选与前后脚点。</summary>
    private void SweepActors(SpellInstance part, SpellVolume first, SpellVolume last, Vector3 from,
        Vector3 to, SpellFrame next, List<SpellContact> results)
    {
        var limits = SpellVolume.SweepBounds(first, last, to - from, .42f);
        var interval = MotionInterval(part, next.Age);
        flightBodies ??= new List<FlightBody>();
        flightBodies.Clear();
        if (Local == null)
        {
            Vector2 centre = (from + to) * .5f;
            float reach = Vector2.Distance(from, to) * .5f + Mathf.Max(first.Reach, last.Reach) + 2f;
            var enemies = new CombatTargeting.CastEnemies(AuthorId, Side);
            foreach (Actor target in CombatTargeting.CandidateChunks(centre, reach))
            {
                Vector2 position = target.current_position;
                if (!enemies.Matches(target) || !Allows(position)) continue;
                Vector3 foot = new(position.x, position.y, target.position_height);
                Include(target.id, SpatialActorPose.Height(target), Fields.PreviousFoot(target, foot), foot);
            }
        }
        else
        {
            targetRules ??= new();
            if (!targetRules.TryGetValue(part.Recipe, out var rule))
                targetRules.Add(part.Recipe, rule = new TargetRule(part.Recipe));
            if ((rule.Events & SpellEventKind.Braked) != 0 &&
                (part.Step.TargetId == LocalCaster.Id || part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource))
            {
                results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, LocalCaster.Foot, LocalCaster.Id)));
                return;
            }
            foreach (var target in Local.Fighters)
            {
                if (!target.Alive || target.Allied(LocalCaster) != rule.Friendly) continue;
                if (rule.Friendly && target == LocalCaster && part.Step.TargetId != LocalCaster.Id) continue;
                if (rule.Recipient != null)
                {
                    if (target.Id != part.Step.TargetId || next.Progress < 1f) continue;
                    if (Vector2.Distance(target.Foot, to) <= .42f && Mathf.Abs(target.Foot.z - to.z) <= 1f)
                    {
                        results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, to, target.Id, direction: next.Forward)));
                        continue;
                    }
                }
                Include(target.Id, target.Height, Local.Runtime == null ? target.Foot : target.PreviousFoot, target.Foot);
            }
        }
        SweepBodies(first, last, from, to, results);

        void Include(long id, float height, Vector3 previous, Vector3 foot)
        {
            var start = Vector3.Lerp(previous, foot, interval.Start);
            var end = Vector3.Lerp(previous, foot, interval.End);
            if (Mathf.Max(start.x, end.x) < limits.xMin || Mathf.Min(start.x, end.x) > limits.xMax ||
                Mathf.Max(start.y, end.y) < limits.yMin || Mathf.Min(start.y, end.y) > limits.yMax) return;
            flightBodies.Add(new FlightBody(id, start, height, end - start));
        }
    }

    /// <summary>效果只读取当前空间里的真实脚点与高度，人物编号由所在空间解释。</summary>
    internal IEnumerable<(long Id, Vector3 Foot, float Height, Actor Person)> Opponents(Vector2 centre, float radius, long named = 0)
    {
        if (Local != null)
        {
            foreach (var body in LocalTargets(centre, radius))
                yield return (body.Id, body.Foot, body.Height, body.Person);
            yield break;
        }
        var enemies = new CombatTargeting.CastEnemies(AuthorId, Side, independent ? 0 : named);
        foreach (var actor in CombatTargeting.EnemiesAround(centre, radius, enemies))
            yield return (actor.id, SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), actor);
    }

    /// <summary>弧线在同一帧内可能分为多次求交，每次只取该段对应的目标运动。</summary>
    private (float Start, float End) MotionInterval(SpellInstance part, float nextAge)
    {
        float duration = elapsed - priorElapsed;
        if (duration <= 0) return (1f, 1f);
        float offset = part.Step.Start + part.PausedSeconds + part.TransitAge - priorElapsed;
        return (Mathf.Clamp01((offset + part.Frame.Age) / duration), Mathf.Clamp01((offset + nextAge) / duration));
    }

    /// <summary>工作线程只读已经采好的脚点与形体，按采集顺序汇合接触。</summary>
    private void SweepBodies(SpellVolume first, SpellVolume last, Vector3 from, Vector3 to, List<SpellContact> results)
    {
        if (flightBodies.Count == 0) return;
        if (flightHits == null || flightHits.Length < flightBodies.Count)
            flightHits = new SpellContact?[Mathf.NextPowerOfTwo(flightBodies.Count)];
        if (flightBodies.Count < 96)
        {
            for (int index = 0; index < flightBodies.Count; index++) Evaluate(index);
        }
        else AbilityBatch.RunIndependent(flightBodies.Count, flightBodies.Count, Evaluate);
        for (int i = 0; i < flightBodies.Count; i++)
            if (flightHits[i] is { } hit) results.Add(hit);

        void Evaluate(int index)
        {
            var target = flightBodies[index];
            flightHits[index] = SweepBody(first, last, from, to, target.Id, target.Foot, target.Height, target.Movement);
        }
    }

    /// <summary>在法体相对坐标中扫过脚底至头顶的竖直胶囊。跨过端点时分段，避免拿末帧高度倒推整条弹道。</summary>
    private static SpellContact? SweepBody(SpellVolume first, SpellVolume last, Vector3 from, Vector3 to,
        long id, Vector3 foot, float height, Vector3 movement)
    {
        float radius = Mathf.Min(.42f, height * .5f);
        Vector3 delta = movement - (to - from);
        // 沿用脚背与头部采样高度。压力半径只扩展法体，不能用它缩短身体中心线。
        float inset = height * .08f;
        float start = 0f;
        Vector3 Closest(Vector3 at, float z)
        {
            at.z += Mathf.Clamp(z - at.z, inset, height - inset);
            return at;
        }
        bool Meet(float end, out float time)
        {
            var a = Closest(foot + delta * start, first.Centre.z);
            var b = Closest(foot + delta * end, first.Centre.z);
            bool hit = first.SweepPoint(a, b, radius, out float t);
            time = Mathf.LerpUnclamped(start, end, t);
            start = end;
            return hit;
        }
        SpellContact At(float t) => new(t, new SpellEvent(SpellEventKind.Actor, Vector3.Lerp(from, to, t), id));
        if (Mathf.Abs(delta.z) > 1e-6f)
        {
            float a = (first.Centre.z - foot.z - inset) / delta.z;
            float b = (first.Centre.z - foot.z - height + inset) / delta.z;
            if (a > b) (a, b) = (b, a);
            if (a > 0 && a < 1 && Meet(a, out float entry)) return At(entry);
            if (b > start && b < 1 && Meet(b, out float exit)) return At(exit);
        }
        if (Meet(1f, out float hit)) return At(hit);
        Vector3 final = Closest(foot + movement, last.Centre.z);
        return last.SweepPoint(final, final, radius, out _) ? At(1f) : null;
    }

    private readonly struct FlightBody(long id, Vector3 foot, float height, Vector3 movement = default)
    {
        internal readonly long Id = id;
        internal readonly Vector3 Foot = foot, Movement = movement;
        internal readonly float Height = height;
    }
    private List<FlightBody> flightBodies;
    private SpellContact?[] flightHits;

    /// <summary>沿给定的一小段真实路线核对墙面、高度与地块许可。</summary>
    private float FindFlightWall(Vector3 from, Vector3 to, float halfHeight, string permission) =>
        FindFlightWall(new SpellFlightSegment(from, to), halfHeight, this, permission);

    /// <summary>法体和实体投射物共用相对地面的墙高。法术宿主可再核对施放许可。</summary>
    internal static float FindFlightWall(in SpellFlightSegment segment, float halfHeight,
        WorldSpellCast cast = null, string permission = null)
    {
        if (cast?.Local is { } local) return local.FirstWall(segment, halfHeight);
        return segment.FirstWall(halfHeight, new MainSurface(cast, permission));
    }

    /// <summary>取当前原版地块及本次施放的任务许可。</summary>
    private readonly struct MainSurface(WorldSpellCast cast, string permission) : IFlightSurface
    {
        public bool AllowsFlight(Vector2Int cell, out bool solid)
        {
            WorldTile tile = World.world.GetTile(cell.x, cell.y);
            solid = tile != null && (tile.Type.block || tile.Type.wall || tile.Type.mountains || tile.main_type == TileLibrary.mountains || tile.top_type?.wall == true);
            return tile != null && cast?.Allows(tile, permission) != false;
        }
    }

    /// <summary>首次反射和反射后的读档共用原接触规则与剩余直线段。</summary>
    private static SpellRecipe ReflectedFlight(SpellShape shape, ContactRule contact, float seconds, Vector3 size) =>
        new(shape)
        {
            Origin = SpellOrigins.AtSource,
            Trajectory = SpellTrajectories.ToAim(seconds),
            Duration = seconds,
            Size = size,
            Allocated = true,
            Contact = contact,
            BlastRadius = SpellV4Content.Fireball.BlastRadius,
            Effects = SpellV4Content.Fireball.Effects
        };

    /// <summary>反弹实际接到另一位施术者时，继续飞行并按新归属结算。</summary>
    private void ReflectFireball(SpellInstance part, ActionSimulation.FlightReflection hit, Vector3 incoming)
    {
        Vector3 outgoing = Vector3.Reflect(incoming, hit.Normal);
        Vector3 origin = hit.Centre + hit.Normal * .06f;
        float seconds = Mathf.Clamp(part.Duration - part.Frame.Age, .33f, .8f);
        Vector3 aim = origin + outgoing * seconds;
        var recipe = ReflectedFlight(part.Step.Shape, part.Recipe.Contact, seconds, part.Frame.Size);
        var runtimeData = order.RuntimeData;
        var target = new ActiveAbilityTarget(null, aim, attackKingdom: hit.Owner.kingdom,
            runtimeData: runtimeData, worldScope: order.WorldScope);
        var input = new PixelWorldCastInput(hit.Owner, aim, opponents: hit.Owner.kingdom, options: target);
        if (Start(ability, input, _ => Create(ability, recipe, hit.Owner, target, sourcePoint: origin,
                reflectionCount: reflectionCount + 1, scopeAbility: scopeAbility), ownsCaster: false) == null) return;
        Report($"V4 Reflected · {part.Step.Index}", hit.Point, part.Frame.Age, outgoing, AuthorId,
            kind: EffectEventKind.Reflected, strength: part.ContactForce, height: hit.Point.z);
        FireReflected?.Invoke(hit.BarrierCast, hit.Point, outgoing, Map.getCurWorldTime(), AuthorId, part.ContactForce);
    }

    /// <summary>实际反弹后通知返镜向下一招交接真实结果。</summary>
    internal static event Action<long, Vector3, Vector3, double, long, float> FireReflected;

    private void WithdrawPrepaidVisual()
    {
        if (PrepaidVisual is { } paper && paper.Withdraw(Now) && Local == null)
            ReportPaper("纸张收回", paper, outletLead?.Step.Forward ?? Vector2.zero);
    }

    private void ReportPaper(string phase, TalismanVfxManager.Activation paper, Vector2 forward) =>
        Report(phase, paper.Position, elapsed, forward, strength: paper.Scale, height: paper.Position.z);

    void ISpellWorld.Report(SpellInstance part, in SpellEvent result)
    {
        if (brush == null && part == externalSource)
        {
            OnPrimaryResult?.Invoke(result, result.DirectionOr(part.Frame.Forward));
            if (Local != null) ObserveLocal(part, result);
            return;
        }
        ObserveScale(part, result);
        if (part.Step.Shape is BeatShape { DrawsIn:true } && result.Amount>0 &&
            result.Kind is SpellEventKind.Pulled or SpellEventKind.ResourceDrained or
                SpellEventKind.ResourceRestored or SpellEventKind.Healed)
        {
            var tether=PulseFor(part);
            // 上一拍迟到的推移回执不可让本拍刚抛出去的空索合爪。
            if(result.Kind!=SpellEventKind.Pulled || tether.Tether==result.Target)
                tether.Delivered=result.Amount;
        }
        if (part.Step.Shape is InkScreen && result.Kind==SpellEventKind.Intercepted)
        {
            var pressure=PulseFor(part);
            pressure.Contact=result.Point;
            pressure.Age=part.Frame.Age;
            pressure.Fired=true;
        }
        if (part.Recipe.Illustration!=null && part.Step.Shape is IBeneficiaryArt &&
            result.Kind is SpellEventKind.StatusApplied or SpellEventKind.StatusCleared or SpellEventKind.ResourceRestored or SpellEventKind.Healed or SpellEventKind.Arrived)
        {
            var pulse=PulseFor(part);
            // 连续结算中，被解去病症的友人可能在施术者承受代价之前。第一份实效保留这名受术者。
            if(!pulse.Fired)
            {
                pulse.Fired=true;
                pulse.Delivered=result.Amount;
                pulse.End=result.RecipientFoot ?? (Vector2)result.Point;
                if(result.Subject==SpellSubject.Actor)pulse.Tether=result.Target;
            }
        }
        ConfirmWarning(part, result);
        Sources?.Observe(part, result, elapsed);
        if (result.Kind == SpellEventKind.Released)
        {
            ReleaseOpeningGuard(part);
            if (Local == null && caster != null && order.WorldScope == null && part.Step.LeadsWave &&
                (part.Recipe.Contact.Query & SpellEventKind.Actor) != 0)
                Autonomy.PopulationRegister.Encounter(caster, part.Step.Aim);
        }
        if (part.Recipe.Source != null && result.Kind is SpellEventKind.Released or SpellEventKind.Interrupted)
            Sources?.Finish(part.Step.Index, elapsed, result.Kind == SpellEventKind.Released);
        brush.PenetrationContact = part.AwaitingPenetration && result.Kind == SpellEventKind.Actor;
        if (part.InTransit)
        {
            if (result.Kind is SpellEventKind.Obstacle or SpellEventKind.Blocked) brush.NoteInteraction(result);
        }
        else if (strike?.IsSecondary(part, result) != true)
        {
            brush.FeedbackAge = (part.Recipe.Contact.Stop & result.Kind) == 0 ? 0 :
                Mathf.Max(0, elapsed - part.PausedSeconds - part.Step.Start - part.Frame.Age);
            part.DrawFeedback(result, brush);
        }
        if (part.Step.Shape is ICombatTravel) brush.ObserveTravel(part, result);
        brush.ObserveImpact(part, result);
        if (result.Kind == SpellEventKind.Damage && result.Amount > 0f && !part.IsFollowUp && part.Recipe.CloseStrike)
            SpreadStrike(part, result);
        brush.PenetrationContact = false;
        if ((result.Kind == SpellEventKind.Intercepted && part.Recipe.GuardsOpening) ||
            result.Kind == SpellEventKind.Damage && part.Recipe.Penetrations > 0 ||
            result.Kind is SpellEventKind.WaterReached or SpellEventKind.Extinguished && result.Subject == SpellSubject.Tile)
            brush.NoteInteraction(result);
        // 分光仍属于原术的命中。只并入实效记录，不把碎片离手再算成一次施法或另一次付费。
        bool direct = !part.IsFollowUp || part.Recipe.KeepsCastDamageOrigin &&
            (result.Kind & SpellV4Catalog.ConfirmedResults) != 0;
        // 一次施放最多记录一次可见原理。空放和演武不写人物，带出手物的主人及在场契约同伴可参悟。
        if (!hasWitness && direct && Local == null && caster?.data != null &&
            (result.Kind & SpellV4Catalog.ConfirmedResults) != 0 && SpellV4Catalog.TryGet(ability, out _))
        {
            hasWitness = true;
            var basis = SpellV4Catalog.FamilyOf(ability);
            if (prepaidItem || detached) SpellInsights.Observe(caster, basis);
            var companion = YaoBeasts.SpiritBond.Other(caster);
            if (companion != null && !ModClass.I.SubWorldManager.IsAway(companion) &&
                (companion.current_position - caster.current_position).sqrMagnitude <= 256)
                SpellInsights.Observe(companion, basis);
        }
        // 亲身承受的法术只留下公版原理。演武、后招和远处的旁观者不会凭空多一课。
        if (!wasStudied && Local==null && direct && result.Kind==SpellEventKind.Damage &&
            result.Amount>0 && result.Target>0 && new SpellOperations.Recipient(this,result.Target).Person is { } student &&
            student!=caster && student.TryGetExtend(out var learner) && learner.HasCultisys<Components.Magic>() &&
            SpellV4Catalog.TryGet(ability,out var source) && LearnedSpellV4Abilities.CanUseMana(source))
        {
            wasStudied=true;
            SpellInsights.Observe(student,SpellV4Catalog.FamilyOf(ability));
        }
        if (direct && support is {Answered:false} && Experience.Valid(result))
            Reply(true,result.Amount);
        if (direct) OnPrimaryResult?.Invoke(result, result.DirectionOr(part.Frame.Forward));
        if (result.Kind == SpellEventKind.Released && part.NotifyRelease is { } notifyFollow)
        {
            part.NotifyRelease = null;
            notifyFollow(result);
        }
        if (result.Kind == SpellEventKind.Released && !part.IsFollowUp)
        {
            if (!firstWaveReleased) ReleaseOutlet(part);
            firstWaveReleased = true;
        }
        if (result.Kind == SpellEventKind.Released && !part.IsFollowUp && (OnReleased != null || PrepaidVisual != null))
        {
            var notify = OnReleased;
            OnReleased = null;
            HasPrepaidSource = null;
            if (Local == null) PrepaidVisual = null;
            notify?.Invoke(part);
        }
        if (Local != null)
        {
            ObserveLocal(part, result);
            return;
        }
        EffectEventKind kind = result.Kind switch
        {
            SpellEventKind.Released or SpellEventKind.Split => EffectEventKind.Active,
            SpellEventKind.Intercepted or SpellEventKind.Blocked => EffectEventKind.Clash,
            SpellEventKind.Reflected => EffectEventKind.Reflected,
            SpellEventKind.Expired => EffectEventKind.Recovering,
            SpellEventKind.Interrupted => EffectEventKind.Interrupted,
            SpellEventKind.Extinguished or SpellEventKind.TileChanged or SpellEventKind.StatusApplied or
                SpellEventKind.Ignited or SpellEventKind.ResourceRestored or SpellEventKind.Grown or SpellEventKind.Repaired or
                SpellEventKind.StatusCleared or SpellEventKind.ResourceDrained or SpellEventKind.Braked or SpellEventKind.TileBatch =>
                EffectEventKind.WorldResult,
            SpellEventKind.Ground or SpellEventKind.Actor or SpellEventKind.ObjectContact or SpellEventKind.TileContact or
                SpellEventKind.Damage or SpellEventKind.Healed or
                SpellEventKind.Arrived or SpellEventKind.WaterReached or SpellEventKind.Pulled or
                SpellEventKind.AreaEntered or SpellEventKind.AreaExited => EffectEventKind.Contact,
            _ => EffectEventKind.Marker,
        };
        Report($"V4 {result.Kind} · {part.Step.Index}", result.Point, part.Frame.Age,
            result.DirectionOr(part.Frame.Forward),
            result.Target, result.Kind == SpellEventKind.Damage ? Mathf.RoundToInt(result.Amount) : 0,
            shield: result.Kind == SpellEventKind.Blocked ? result.Amount : 0f,
            kind: kind, strength: result.Amount, height: result.Point.z);
    }

    /// <summary>在场人物只被自己仍需维持的动作占用。</summary>
    internal bool Holds(Core.SubWorlds.Runtime.SubWorldCombat.Fighter body) =>
        LocalCaster == body && HoldsCaster && externalSource == null && !Ended;

    internal bool FindScreen(Vector3 from, Vector3 to, float radius, out BarrierHit hit) =>
        FindBarrier(PresentAuthor, PresentAuthor?.id ?? 0, AttackKingdom ?? PresentAuthor?.kingdom,
            from, to, radius, out hit, origin: this);

    internal static bool FindBarrier(Projectile projectile, long sourceId, Vector3 from, Vector3 to,
        out BarrierHit hit) => FindBarrier(sourceId == 0 ? null : World.world.units.get(sourceId), sourceId,
        projectile.kingdom, from, to, Mathf.Max(0f, projectile.asset.size), out hit, projectile);

    internal static bool FindBarrier(Actor attacker, long sourceId, Kingdom kingdom, Vector3 from, Vector3 to,
        float radius, out BarrierHit hit, Projectile projectile = null, WorldSpellCast origin = null)
    {
        hit = default;
        var actions = origin?.Local?.Casts ?? Main;
        if (actions.Active.Count == 0) return false;
        float closest = 1f;
        foreach (var entry in actions.Active)
        {
            if (entry is not WorldSpellCast cast || cast == origin || cast.order.WorldScope?.IsValid() == false) continue;
            bool enemy = origin?.Local != null ? !cast.LocalCaster.Allied(origin.LocalCaster) : (cast.AuthorId == 0 || cast.AuthorId != sourceId) && (attacker != null
                ? new CombatTargeting.CastEnemies(cast.AuthorId, cast.Side).Matches(attacker)
                : cast.Side?.isEnemy(kingdom) == true);
            if ((!enemy && projectile == null) || !cast.runner.FindBarrier(from, to, radius,
                out SpellInstance part, out float fraction, Sweep) || fraction >= closest) continue;
            Vector3 point = Vector3.Lerp(from, to, fraction);
            if (!cast.Allows(point)) continue;
            closest = fraction;
            hit = new BarrierHit(cast.runner, part, point, fraction, to - from);

            bool Sweep(SpellInstance candidate, Vector3 start, Vector3 end, float size, out float at)
            {
                if (enemy && candidate.Step.Shape is PlacedArt { Linked:true } field)
                    return field.Sweep(cast.ReadPulse(candidate.Step.Index),candidate,start,end,size,out at);
                if (candidate.Step.Shape is IWorldSpellProjectileBarrier custom)
                    return custom.Crosses(projectile, candidate, start, end, out at);
                at = 0f;
                return enemy && candidate.Volume.SweepPoint(start, end, size, out at);
            }
        }
        return hit.Part != null;
    }

    internal readonly struct BarrierHit(SpellRunner runner, SpellInstance part, Vector3 point, float fraction, Vector3 travel)
    {
        internal SpellInstance Part { get; } = part;
        internal Vector3 Point { get; } = point;
        internal float Fraction { get; } = fraction;

        /// <summary>挡点所在表面朝向屏障里面的方向，供被挡开的器身贴边折返。</summary>
        internal Vector3 Inward
        {
            get
            {
                SpellVolume volume = Part.Volume;
                if (volume.Round) return travel.normalized;
                Vector3 delta = Point - volume.Centre;
                Vector2 across = Vector2.Perpendicular(volume.Forward);
                float along = Vector2.Dot(delta, across), depth = Vector2.Dot(delta, volume.Forward);
                float endGap = Mathf.Abs(along) - volume.Half.x;
                float faceGap = Mathf.Abs(depth) - volume.Half.y;
                if (Mathf.Abs(delta.z) - volume.Half.z > Mathf.Max(endGap, faceGap))
                    return -Mathf.Sign(delta.z) * Vector3.forward;
                return endGap > faceGap ? -Mathf.Sign(along) * across : -Mathf.Sign(depth) * volume.Forward;
            }
        }

        internal void Confirm(float force) => runner.Intercept(Part, Point, force, travel);
        internal void ConfirmProjectile(Projectile projectile, float force)
        {
            if (Part.Step.Shape is IWorldSpellProjectileBarrier custom) custom.OnProjectileHit(projectile, Part, travel);
            Confirm(force);
        }
    }
}
