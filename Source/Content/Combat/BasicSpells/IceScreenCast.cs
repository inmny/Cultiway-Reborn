using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>从身前的干地抬起薄冰，按共同屏障的真实触点起裂。</summary>
    /// <param name="barrierId">本次内部构造施放编号。</param>
    /// <param name="centre">点选的幕心。</param>
    /// <param name="normal">由施术者指向幕心的水平朝向。</param>
    /// <param name="appearance">随世界时间长出的外层冰棱，仅用于画面。</param>
    /// <param name="wing">巨相冰脊沿幕心伸展的方向。</param>
    internal sealed class IceScreenCast(long barrierId, Vector2 centre, Vector2 normal, SpellAppearance appearance, Vector2 wing) : PixelWorldCast
    {
        /// <summary>本术的技能栏资料与施放规则。</summary>
        internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IceScreen", "element_root/water",
            Cost, Range, 0f,
            (input, target) => Create(input, target), ActiveAbilityTargetMode.Point)
        {
            AimRule = (caster, target) => CanPlace(caster, target),
            Pattern = new("#bde1e5")
            {
                Release = 0f,
                Effect = Rise,
                HalfLength = IceScreenCast.HalfLength,
                HalfWidth = HalfDepth,
                VisualScale = true,
                VisualGrowth = true,
                Results = [SpellResultKind.Intercepted],
                CanPlace = (actor, aim, normal) => TryPlace(actor, aim, normal, out _),
                Create = (input, aim, part, look, _) => Create(input, aim, part.Normal, look, part.Slot.Index),
            },
        };

        /// <summary>正式施放和内部构造各自的编号。</summary>
        internal const string AbilityId = "basic.ice_screen", BarrierId = "basic.ice_screen.barrier";

        /// <summary>本次消耗和点选距离，幕心至少离脚下四分之三格。</summary>
        internal const float Cost = 6f, Range = 4f;
        private const float MinimumRange = .75f;

        /// <summary>一段冰屏可以吸收的来袭力度。</summary>
        internal const float Capacity = 12f;

        /// <summary>共同冰墙缩小后的半宽、半厚和画面最高处。</summary>
        internal const float Scale = .8f, HalfLength = 2.475f * Scale, HalfDepth = .265f * Scale, Height = 1.3f;

        /// <summary>从起冰到生效、屏障退出和画面散尽所用的世界秒数。</summary>
        internal const float Rise = .12f, Lifetime = 1.08f, Tail = .27f;

        /// <summary>本招的场景画面、最近触点和真实屏障退场时刻。</summary>
        private IceScreenDrawing drawing;
        private Vector3? lastHit;
        private double startedAt, endingAt = -1d;

        /// <summary>落地的冰屏离开施术者后仍可独立结束。</summary>
        protected override bool SurvivesSource => true;

        /// <summary>核对点选距离、整段冰屏的干地与任务许可。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="target">地面点选及其任务许可。</param>
        internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => TryPlace(source, target, null, out _);

        /// <summary>使用正式入口的点选资料，只有实际构造获准后才建立画面。</summary>
        /// <param name="input">正式入口给出的施术者。</param>
        /// <param name="order">地面点选及其任务许可。</param>
        /// <param name="formationNormal">阵位指定的正面方向。单独施放时朝向点选位置。</param>
        /// <param name="appearance">可选的外层冰棱生长方式。</param>
        /// <param name="index">阵位编号，巨相的四面依次向外错开。</param>
        internal static IceScreenCast Create(PixelWorldCastInput input, in ActiveAbilityTarget order,
            Vector2? formationNormal = null, SpellAppearance appearance = default, int index = 0)
        {
            if (!TryPlace(input.Source, order, formationNormal, out Vector2 facing)) return null;
            Vector2 outward = Vector2.Dot((Vector2)order.Position - (Vector2)input.Source.current_position, facing) >= 0f
                ? facing : -facing;
            if (index == 2) outward = -outward;
            Vector2 wing = new(-outward.y, outward.x);
            PixelFxPresentation.RegisterIceScreenPainter();
            return ConstructedAbilityService.StartIceScreen(input.Source, order, facing, out long id)
                ? new IceScreenCast(id, order.Position, facing, appearance, wing)
                : null;
        }

        /// <summary>按本段实际朝向，检查整条冰带覆盖的地格。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="target">地面点选及其任务许可。</param>
        /// <param name="formationNormal">阵位布置的正面方向，单独施放时为空。</param>
        /// <param name="facing">沿用本次锁定的出手方向。</param>
        private static bool TryPlace(Actor source, in ActiveAbilityTarget target, Vector2? formationNormal,
            out Vector2 facing)
        {
            facing = default;
            if (source == null || target.WorldScope?.IsValid() == false) return false;
            Vector2 point = target.Position;
            Vector2 offset = point - source.current_position;
            if (!InRange(offset)) return false;
            facing = formationNormal?.normalized ?? offset.normalized;
            if (facing == Vector2.zero) return false;

            return CanPlaceSurface(point, facing, HalfLength, HalfDepth, target.WorldScope, AbilityId);
        }

        /// <summary>幕心必须与施术者隔开，并留在原有点选距离内。</summary>
        /// <param name="offset">从施术者指向幕心的地面距离。</param>
        internal static bool InRange(Vector2 offset)
        {
            float distance = offset.sqrMagnitude;
            return distance >= MinimumRange * MinimumRange && distance <= Range * Range;
        }

        /// <summary>检查整条冰带覆盖的干地和任务许可。</summary>
        /// <param name="point">这段冰屏的幕心。</param>
        /// <param name="facing">屏面归一化后的正面朝向。</param>
        /// <param name="halfLength">实际挡面的半宽。</param>
        /// <param name="halfDepth">实际挡面的半厚。</param>
        /// <param name="scope">任务允许的地块范围。</param>
        /// <param name="ability">本次实际施放的法术编号。</param>
        internal static bool CanPlaceSurface(Vector2 point, Vector2 facing, float halfLength, float halfDepth,
            ConstructionWorldScope scope, string ability)
        {
            MapBox map = World.world;
            if (map == null) return false;
            var along = new Vector2(-facing.y, facing.x);
            var extent = new Vector2(Mathf.Abs(along.x) * halfLength + Mathf.Abs(facing.x) * halfDepth,
                Mathf.Abs(along.y) * halfLength + Mathf.Abs(facing.y) * halfDepth);
            int left = Mathf.FloorToInt(point.x - extent.x), right = Mathf.FloorToInt(point.x + extent.x);
            int bottom = Mathf.FloorToInt(point.y - extent.y), top = Mathf.FloorToInt(point.y + extent.y);
            if (left < 0 || bottom < 0 || right >= MapBox.width || top >= MapBox.height) return false;
            float tileReach = .5f * (Mathf.Abs(facing.x) + Mathf.Abs(facing.y));
            for (int tileY = bottom; tileY <= top; tileY++)
            for (int tileX = left; tileX <= right; tileX++)
            {
                var tileOffset = new Vector2(tileX + .5f, tileY + .5f) - point;
                if (Mathf.Abs(Vector2.Dot(tileOffset, facing)) > halfDepth + tileReach ||
                    Mathf.Abs(Vector2.Dot(tileOffset, along)) > halfLength + tileReach) continue;
                WorldTile tile = map.GetTileSimple(tileX, tileY);
                if (tile?.Type is not { ground: true, block: false, liquid: false } ||
                    scope?.Allows(ability, tile) == false) return false;
            }
            return true;
        }

        /// <summary>把专属画面接到已经受理的构造，并记录起冰。</summary>
        /// <param name="input">正式施放资料，落点和朝向已锁定。</param>
        protected override void Begin(PixelWorldCastInput input)
        {
            startedAt = Map.getCurWorldTime();
            drawing = Own(new IceScreenDrawing(centre, normal, startedAt, unchecked((int)Id), appearance, wing));
            ConstructedAbilityService.ActionConfirmed += Observe;
            PixelFxPresentation.Play(drawing);
            Report("冰屏凝起", centre, 0f, normal, kind: EffectEventKind.Preparing, strength: HalfLength * 2f);
        }

        /// <summary>只从本次真实构造读成屏、触击和结束，画面沿用共同世界时钟。</summary>
        /// <param name="action">已确认的构造事实。</param>
        private void Observe(ConstructedActionEvent action)
        {
            if (action.CastId != barrierId || action.Fact.Node != 0 || endingAt >= 0d || Map != World.world) return;
            AbilityActionEvent fact = action.Fact;
            double now = Map.getCurWorldTime();
            switch (fact.Kind)
            {
                case AbilityActionEventKind.Active:
                    Report("冰屏成形", centre, fact.Age, normal, kind: EffectEventKind.Active, strength: HalfLength * 2f);
                    break;
                case AbilityActionEventKind.Contact when fact.ContactKind == AbilityActionContactKind.Ability:
                    Vector3 hit = ConstructedAbilityService.IceScreenContactHeight(fact.Point);
                    lastHit = hit;
                    drawing.Strike(hit, now);
                    Report("冰屏挡击", hit, fact.Age, normal, kind: EffectEventKind.Clash, height: hit.z);
                    Vector2 inward = Vector2.Dot((Vector2)hit - centre, normal) >= 0f ? -normal : normal;
                    ReportResult(SpellResultKind.Intercepted, hit, inward, amount: 1f, height: hit.z);
                    break;
                case AbilityActionEventKind.Completed:
                    endingAt = now;
                    bool exhausted = lastHit.HasValue &&
                                     ConstructedAbilityService.IceScreenRemainingForce(barrierId) == 0f;
                    drawing.Withdraw(now, exhausted ? lastHit : null);
                    Vector3 end = exhausted ? lastHit.Value : (Vector3)centre;
                    Report(exhausted ? "冰屏耗尽" : "冰屏融散", end, fact.Age, normal,
                        kind: EffectEventKind.Recovering, height: end.z);
                    break;
                case AbilityActionEventKind.Interrupted:
                    endingAt = now;
                    Report("冰屏中断", centre, fact.Age, normal, kind: EffectEventKind.Interrupted);
                    Cancel();
                    break;
            }
        }

        /// <summary>等冰片或滴水散尽后归还本次施放的占用。</summary>
        /// <param name="elapsed">专属施放已过去的世界秒数。</param>
        protected override void Advance(float elapsed)
        {
            if (endingAt < 0d || Map.getCurWorldTime() - endingAt < Tail) return;
            Report("冰屏散尽", centre, elapsed, normal, kind: EffectEventKind.Completed);
            Complete();
        }

        /// <summary>主动退出和换世界时一并解除订阅并回收屏障。</summary>
        protected override void OnCancel()
        {
            ConstructedAbilityService.ActionConfirmed -= Observe;
            if (endingAt >= 0d) return;
            ConstructedAbilityService.Cancel(barrierId);
            if (Map == World.world)
                Report("冰屏中断", centre, (float)(Map.getCurWorldTime() - startedAt), normal,
                    kind: EffectEventKind.Interrupted);
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>冰屏在自己文件中使用共同构造及已确认的接触结果。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>采用现有冰墙的接触面，每次登记一段，允许同阵各段同时站立。</summary>
        private static readonly AbilityDefinition IceScreenBarrier = new()
        {
            Id = IceScreenCast.BarrierId,
            Name = "冰屏",
            Lifetime = IceScreenCast.Lifetime,
            ConcurrentLimit = 0,
            Resource = "none",
            Cost = 0f,
            Cooldown = 0f,
            TargetRange = IceScreenCast.Range,
            Impact = new ConstructionImpact { DamageScale = 0f },
            Use = new ConstructionUse { Channels = ActiveAbilityChannel.World, Target = ActiveAbilityTargetMode.Point },
            Binding = new ConstructionBinding { Anchor = AbilityAnchor.Target, FaceTarget = true },
            Root = new ConstructionNode
            {
                Id = "screen",
                Form = "ice_wall_clear",
                Matter = "physical",
                Scale = IceScreenCast.Scale,
                Rotation = IceScreenFacing(),
                ActiveFrom = IceScreenCast.Rise,
                ActiveUntil = IceScreenCast.Lifetime,
                ContactRole = ConstructionContactRole.Barrier,
                SourceLoss = ConstructionSourceLoss.Continue,
                PixelPainter = IceScreenDrawing.PainterId,
                Operations =
                [
                    new ConstructionOperation
                    {
                        Kind = ConstructionOperationKind.Fly, Vector = new float[3], WorldVelocity = true,
                        Ground = ConstructionGroundResponse.Follow
                    }
                ]
            }
        };

        /// <summary>按原冰墙资源的正面和上方向摆正真实边界。</summary>
        private static float[] IceScreenFacing()
        {
            Vector3 angles = FormResource.ReadFacing([0f, 1f, 0f], [0f, 0f, 1f], "ice_wall_clear").eulerAngles;
            return [angles.x, angles.y, angles.z];
        }

        /// <summary>点选通过后，以固定容量登记实体，外层基础法术负责支付。</summary>
        /// <param name="source">施术者。</param>
        /// <param name="order">锁定的地面和任务许可。</param>
        /// <param name="normal">冰屏正面朝向。</param>
        /// <param name="id">受理后的共同构造编号。</param>
        internal static bool StartIceScreen(Actor source, in ActiveAbilityTarget order, Vector2 normal, out long id)
        {
            var target = new ActiveAbilityTarget(null, (Vector2)order.Position, attackKingdom: order.AttackKingdom,
                runtimeData: order.RuntimeData, worldScope: order.WorldScope);
            var capacity = CombatDamageEffects.PrepareEffect(source, IceScreenCast.Capacity, ElementComposition.Static.empty);
            capacity.Damage = IceScreenCast.Capacity;
            return Start(source.GetExtend(), ValidateDefinition(IceScreenBarrier), target, order.RuntimeData.Origin,
                out id, prepaid: true, sourceDamage: capacity, sourceDirection: normal, selectionAlreadyChecked: true);
        }

        /// <summary>动作确认时读取实际剩余容量，用于判断退场原因。</summary>
        /// <param name="id">本次内部屏障编号。</param>
        internal static float? IceScreenRemainingForce(long id) =>
            casts.Find(running => running.Id == id)?.Cast.RemainingForce(0);

        /// <summary>把真实触点的绝对高度换算成画法使用的离地高度。</summary>
        /// <param name="point">实际构造碰撞点。</param>
        internal static Vector3 IceScreenContactHeight(Vector3 point)
        {
            point.z -= simulation?.terrain?.Sample(point.x, point.y) ?? 0f;
            return point;
        }
    }
}
