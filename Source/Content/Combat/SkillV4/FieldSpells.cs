using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>具有独立落点或出手面的形态可以声明自己的投送条件。</summary>
internal interface IFieldProjection : IIndependentShape
{
    SpellDelivery Delivery { get; }
}

/// <summary>场地提供的普通四代配方。持久阵图可分次调用同一个作用，单次施放沿用原执行器。</summary>
internal static class FieldSpells
{
    internal const string Intake = "v4.spirit_intake", Screen = "v4.spirit_screen", Spectrum = "v4.fivefold_ray";

    /// <summary>按完整配方登记，学习、封存、演武与接续都从原目录查询。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell, string Material, SpellRecipe Recipe)> Offerings()
    {
        yield return (new BasicSpellDefinition(Intake, "Cultiway.SkillV4.SpiritIntake", "element_root/wood",
            4, 16, 6, ActiveAbilityTargetMode.Point)
        {
            Role = BasicSpellRole.Support,
            Channel = ActiveAbilityChannel.World,
            Mobility = ActiveAbilityCastMobility.Mobile,
            Relation = SkillUseTargetRelation.WorldTile,
            AiWeight = static (_, _) => 0
        }, Ink.Wood, new SpellRecipe(new IntakeShape())
        {
            Gesture = SpellGesture.Field,
            Windup = .38f,
            Duration = 4.5f,
            PulseInterval = 1.5f,
            Effects = [new(SpellEventKind.Released | SpellEventKind.Pulse, IntakeShape.Receive,
                emits: SpellEventKind.ResourceRestored)]
        });
        yield return (new BasicSpellDefinition(Screen, "Cultiway.SkillV4.SpiritScreen", "element_root/water",
            8, 15, 4, ActiveAbilityTargetMode.Point)
        {
            Role = BasicSpellRole.Guard,
            Channel = ActiveAbilityChannel.World | ActiveAbilityChannel.Combat,
            Mobility = ActiveAbilityCastMobility.Mobile,
            Relation = SkillUseTargetRelation.Friendly
        }, Ink.Water, new SpellRecipe(new ScreenShape())
        {
            Gesture = SpellGesture.Ward,
            Windup = .32f,
            Duration = 5,
            Contact = new ContactRule(SpellEventKind.None, SpellEventKind.None, barrier: SpiritScreen.Strength(8)),
            Effects = [new(SpellEventKind.Intercepted, ScreenShape.OnHit)]
        });
        yield return (new BasicSpellDefinition(Spectrum, "Cultiway.SkillV4.FivefoldRay", "element_root/iron",
            28, 19, 5, ActiveAbilityTargetMode.ObjectOrPoint)
        {
            Role = BasicSpellRole.Attack,
            Channel = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World,
            Relation = SkillUseTargetRelation.Hostile,
            AdvancedCombat = true
        }, Ink.Chaos, new SpellRecipe(new ConfluenceShape())
        {
            Gesture = SpellGesture.Bolt,
            Windup = .42f,
            Duration = 5.12f,
            PulseInterval = .58f,
            Origin = SpellOrigins.AtSource,
            Effects =
            [
                new(SpellEventKind.Released | SpellEventKind.Pulse, ConfluenceShape.Advance,
                    emits: SpellEventKind.Actor | SpellEventKind.ResourceDrained | SpellEventKind.Pulled),
                new(SpellEventKind.Actor, ConfluenceShape.Strike, SpellRepeat.OncePerTarget,
                    emits: SpellEventKind.Damage | SpellEventKind.Blocked)
            ]
        });
    }
}

/// <summary>同一批施放的运行资料只归当前法体所有。画稿可读取，不能创建或推进作用。</summary>
internal sealed partial class WorldSpellCast
{
    private Dictionary<int, FieldPulse> pulses;

    /// <summary>初次真实出手时取得状态。结束时与法体一同清理。</summary>
    internal FieldPulse PulseFor(SpellInstance part)
    {
        pulses ??= new();
        if (!pulses.TryGetValue(part.Step.Index, out var pulse))
            pulses.Add(part.Step.Index, pulse = new FieldPulse());
        return pulse;
    }

    /// <summary>同一施放的各阵位相互独立。</summary>
    internal FieldPulse ReadPulse(int index) => pulses != null && pulses.TryGetValue(index, out var pulse) ? pulse : null;
}

/// <summary>只记录已经结算的支路、当前供力和最后一次接触。</summary>
internal sealed class FieldPulse
{
    /// <summary>本段方向、受击去重与实际连通的格子，随施放回收。</summary>
    internal Vector2? Facing;
    internal HashSet<long> Struck;
    internal int Turn;
    internal Floodplain Flow;
    internal Vector2[] Points;
    internal int Mask, Count;
    /// <summary>本次结算已扣挡力、尚在等待断边通知的位置。</summary>
    internal int Reserved;
    /// <summary>成阵时所凭的原件、装配代次和可用挂点。最后命中位置只供本次受击结算。</summary>
    internal string Original;
    internal int Revision, Mounts, Tools, Recent=-1;
    internal float Age, Delivered, Loss;
    internal Vector3 Contact;
    internal SpellConfluence Focus;
    /// <summary>一次召唤借取的形貌和可移动阵眼的持有人。均只属于当前场中的这次施放。</summary>
    internal ActorAsset Likeness;
    internal long Carrier;
    /// <summary>本拍丝线扣住的人或援手实际交付的受术者。只保留本场编号，当前脚点按需在游戏线程读取。</summary>
    internal long Tether;
    internal Friflo.Engine.ECS.Entity Device;
    internal Vector2 Start, End;
    internal bool Fired;
}

/// <summary>地块、驻点和阵眼共用的灵力搬运。先检查目标余量，再扣真实来源，按实收报告损失。</summary>
internal static class SpiritFlow
{
    /// <summary>吸附材料、灵植和灵脉只按实际移走的浊灵记账。</summary>
    internal static float Cleanse(int cell, float limit) =>
        cell >= 0 && limit > 0 ? WorldWakanService.WithdrawDirty(cell, limit) : 0;

    /// <summary>入地按实际余量返回净、浊两份实收，未入地的份额仍归来源。</summary>
    internal static (float Clean, float Dirty) Deposit(int cell, float amount, float dirtyRatio = 0)
    {
        if (cell < 0 || amount <= 0) return default;
        float dirty = amount * Mathf.Clamp01(dirtyRatio);
        float pure = WorldWakanService.AddClean(cell, amount - dirty);
        float haze = dirty > 0 ? WorldWakanService.Receive(cell, dirty, true) : 0;
        return (pure, haze);
    }

    internal static float Take(int cell, float limit, bool surplus = true)
    {
        if (!surplus) return WorldWakanService.WithdrawClean(cell, limit);
        float available = WorldWakanService.GetClean(cell) - WorldWakanService.DefaultCleanBackground;
        return available > 0 && limit > 0 ? WorldWakanService.WithdrawClean(cell, Mathf.Min(available, limit)) : 0;
    }

    internal static float Transfer(int source, int sink, float limit, float efficiency, out float loss)
    {
        loss = 0;
        if (source == sink || source < 0 || sink < 0 || !(efficiency > 0 && efficiency <= 1)) return 0;
        float room = WorldWakanService.MaximumValue - WorldWakanService.GetClean(sink);
        float taken = Take(source, Mathf.Min(limit, room / efficiency));
        if (taken <= 0) return 0;
        float delivered = Deposit(sink, taken * efficiency).Clean;
        loss = taken - delivered;
        return delivered;
    }

    /// <summary>单段输送效率，长线按实际长度折算。</summary>
    internal static float Efficiency(float length) => length <= 16 ? .9f : Mathf.Pow(.9f, length / 16f);
}

/// <summary>以落点为中心，从周围实际有余量的地格汇入。场内只接触本场的灵气。</summary>
internal sealed class IntakeShape : SpellShape, IFieldProjection, IWorldSpellContactFollow
{
    public SpellDelivery Delivery => SpellDelivery.Site;

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(6, 6, .4f) * frame.DetailScale, frame.Forward, true);

    internal static void Receive(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        var pulse = cast.PulseFor(part);
        if (pulse.Count++ >= 3) return;
        Vector2 centre = effect.Result.Point;
        if (!cast.Allows(centre, part.Step.FollowPermission)) return;
        pulse.Points ??= new Vector2[7];
        pulse.Points[0] = centre;
        pulse.Mask = 0;
        pulse.Age = part.Frame.Age;
        float radius = part.Volume.Half.x;
        var ring = new SpellRingFormation(6, radius, 0, 0);
        float sum = 0;
        for (int i = 1; i <= 6; i++)
        {
            Vector2 p = ring.Slot(centre, i - 1);
            pulse.Points[i] = p;
            if (!cast.Allows(p, part.Step.FollowPermission) || !GroundCoverageV4.Clear(cast, p, centre)) continue;
            float efficiency = SpiritFlow.Efficiency(radius);
            float amount = cast.Local != null
                ? cast.Local.TransferClean(p, centre, 2, efficiency, out float loss)
                : SpiritFlow.Transfer(Cell(p), Cell(centre), 2, efficiency, out loss);
            if (amount <= 0) continue;
            pulse.Mask |= 1 << i;
            pulse.Loss += loss;
            sum += amount;
        }
        pulse.Delivered += sum;
        if (sum > 0) effect.Emit(new SpellEvent(SpellEventKind.ResourceRestored, centre, amount: sum, direction: part.Step.Forward));
    }

    internal static int Cell(Vector2 p) => WorldWakanService.GetTileId(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.Cast?.ReadPulse(frame.Seed) is { Mask: > 0 } pulse)
            SpellSourceRuntime.DrawIntake(world, frame, pulse);
    }
}

/// <summary>护面按实有灵力折算承力。形状、位置与付款方由本次施放提供。</summary>
internal static class SpiritScreen
{
    internal static float Strength(float energy) => energy * 5;
    internal static float Expense(float absorbed) => absorbed / 5;
}

/// <summary>可独立放置的单片护面。弹体按四代最近接触确认，余力耗尽随法体退出。</summary>
internal sealed class ScreenShape() : InkScreen(InkPatterns.Lattice, Pigment.Spirit, .22f), IFieldProjection, IWorldSpellContactFollow
{
    public SpellDelivery Delivery => SpellDelivery.Site;

    public override SpellVolume Measure(in SpellFrame frame)
    {
        float height = frame.Size.z * 4;
        return new SpellVolume(frame.Position + Vector3.forward * (height / 2),
            new Vector3(frame.Size.x * 4, .26f, height / 2), frame.Forward, false);
    }

    internal static void OnHit(SpellEffectContext effect)
    {
        var pulse = ((WorldSpellCast)effect.World).PulseFor(effect.Part);
        pulse.Contact = effect.Result.Point;
        pulse.Age = effect.Part.Frame.Age;
        pulse.Delivered += effect.Result.Amount;
        pulse.Count++;
    }
}
