using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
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
    /// <summary>在点选地面升起短时水幕，从共同屏障读取实际挡下的弹丸触点。</summary>
    /// <param name="barrierCastId">共同屏障本次施放的编号。</param>
    /// <param name="centre">锁定的幕心。</param>
    /// <param name="normal">垂直于水幕的水平出手方向。</param>
    /// <param name="stance">当前阵位的起幕方式。</param>
    /// <param name="appearance">巨相的尺寸和生长时长。</param>
    internal sealed class WaterVeilCast(long barrierCastId, Vector2 centre, Vector2 normal, WaterVeilStance stance,
        SpellAppearance appearance) : PixelWorldCast
    {
        /// <summary>本术的技能栏资料与施放规则。</summary>
        internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterVeil", "element_root/water",
            Cost, Range, 0f, (input, target) => Create(input, target), ActiveAbilityTargetMode.Point)
        {
            Mobility = ActiveAbilityCastMobility.Mobile,
            AimRule = (caster, target) => CanPlace(caster, target),
            Role = BasicSpellRole.Guard,
            Pattern = new("#71cee9")
            {
                Sequential = true,
                Power = true,
                VisualScale = true,
                VisualGrowth = true,
                AimAtEnemies = true,
                Results = [SpellResultKind.Intercepted],
                Release = 0f,
                HalfLength = WaterVeilCast.HalfLength,
                HalfWidth = HalfDepth,
                CanPlace = (caster, target, facing) => TryPlace(caster, target, facing, out _),
                Create = (input, target, part, look, _) =>
                    Create(input, target, part.Normal, WaterVeilStance.ForPower(part.Slot.Power), look),
            },
        };

        /// <summary>正式点选、实录和内部屏障各用的编号。</summary>
        internal const string AbilityId = "basic.water_veil", BarrierId = "basic.water_veil.barrier";

        /// <summary>灵力、点选距离和水幕的半宽、半厚、满高。</summary>
        internal const float Cost = 6f, Range = 4f, HalfLength = 1.78f, HalfDepth = .35f, Height = 1.65f;

        /// <summary>收幕到散尽的世界秒数。</summary>
        internal const float Drain = .25f;

        /// <summary>画布及本次确认的退幕时点和可选触点。</summary>
        private WaterVeilDrawing drawing;
        private float drainingAt = -1f;
        private float struckAt = -1f;
        private Vector3? contact;
        private bool reinforced;

        /// <summary>落在地上的水幕随世界时间自行结束。</summary>
        protected override bool SurvivesSource => true;

        /// <summary>检查点选地面、短距和整段水幕所需的地图边界。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="target">本次地面点选及任务许可。</param>
        internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
            TryPlace(source, target, null, out _);

        private static bool TryPlace(Actor source, in ActiveAbilityTarget target, Vector2? formationNormal,
            out Vector2 facing)
        {
            facing = default;
            MapBox map = World.world;
            Vector2 point = target.Position;
            if (source == null || target.WorldScope?.IsValid() == false ||
                !((point - source.current_position).sqrMagnitude <= Range * Range) ||
                map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))?.Type is not
                    { ground: true, block: false, liquid: false }) return false;

            facing = formationNormal ?? Aim(source, point);
            var extent = new Vector2(Mathf.Abs(facing.y) * HalfLength + Mathf.Abs(facing.x) * HalfDepth,
                Mathf.Abs(facing.x) * HalfLength + Mathf.Abs(facing.y) * HalfDepth);
            int left = Mathf.FloorToInt(point.x - extent.x), right = Mathf.FloorToInt(point.x + extent.x);
            int bottom = Mathf.FloorToInt(point.y - extent.y), top = Mathf.FloorToInt(point.y + extent.y);
            if (left < 0 || bottom < 0 || right >= MapBox.width || top >= MapBox.height) return false;
            if (target.WorldScope == null) return true;
            for (int tileY = bottom; tileY <= top; tileY++)
            for (int tileX = left; tileX <= right; tileX++)
                if (!target.WorldScope.Allows(AbilityId, map.GetTileSimple(tileX, tileY))) return false;
            return true;
        }

        /// <summary>只接受原版弹丸入口里可格挡且没有爆炸或地块回调的普通弹丸，御器另走原规则。</summary>
        /// <param name="projectile">本步正在飞行的原版弹丸。</param>
        internal static bool AcceptsProjectile(Projectile projectile) =>
            projectile.asset is { can_be_blocked: true, trigger_on_collision: false } asset &&
            string.IsNullOrEmpty(asset.terraform_option) &&
            !WeaponControl.WeaponControlProjectileProxyLibrary.IsProxy(asset.id);

        /// <summary>供基础法术登记。共同屏障受理成功后才建立施放和收费。</summary>
        /// <param name="input">正式入口传入的施术者。</param>
        /// <param name="order">正式点选和任务许可。</param>
        /// <param name="formationNormal">阵位朝向，单发沿用实际点选方向。</param>
        /// <param name="stance">由阵位所付力度选出的起幕方式，单发沿用普通水帘。</param>
        /// <param name="appearance">巨相的尺寸和生长时长。</param>
        internal static WaterVeilCast Create(PixelWorldCastInput input, in ActiveAbilityTarget order,
            Vector2? formationNormal = null, WaterVeilStance stance = null, SpellAppearance appearance = default)
        {
            Actor source = input.Source;
            if (!TryPlace(source, order, formationNormal, out Vector2 facing)) return null;
            Vector2 point = order.Position;
            stance ??= WaterVeilStance.Standard;
            PixelFxPresentation.RegisterWaterVeilPainter();
            return Skills.ConstructedAbilityService.StartWaterVeil(source, order, facing, stance, out long castId)
                ? new WaterVeilCast(castId, point, facing, stance, appearance) : null;
        }

        /// <summary>从施术者指向实际点选，点到脚下时用施术者面向。</summary>
        /// <param name="source">真实施术者。</param>
        /// <param name="point">实际幕心。</param>
        private static Vector2 Aim(Actor source, Vector2 point)
        {
            Vector2 offset = point - source.current_position;
            return offset.sqrMagnitude > .0001f ? offset.normalized : source.flip ? Vector2.left : Vector2.right;
        }

        /// <summary>把专属画面和实录绑到已经受理的屏障。</summary>
        /// <param name="input">正式出手要求，幕心与朝向已随本次屏障锁定。</param>
        protected override void Begin(PixelWorldCastInput input)
        {
            Skills.ConstructedAbilityService.ActionConfirmed += Observe;
            drawing = Own(new WaterVeilDrawing(Root, centre, normal, unchecked((int)Id), stance.Rise, appearance));
            reinforced = stance == WaterVeilStance.Braced;
            drawing.Draw(0f, -1f, null, -1f, reinforced);
            Report("水帘凝起", centre, 0f, normal, kind: EffectEventKind.Preparing);
        }

        /// <summary>从本次共同屏障的已确认事实取得成幕、触点和退幕时点。</summary>
        /// <param name="action">主线程交回的本次事实。</param>
        private void Observe(Skills.ConstructedActionEvent action)
        {
            if (action.CastId != barrierCastId || action.Fact.Node != 0) return;
            AbilityActionEvent fact = action.Fact;
            if (fact.Kind == AbilityActionEventKind.Active)
                Report("水帘成幕", centre, fact.Age, normal, kind: EffectEventKind.Active, strength: HalfLength * 2f);
            else if (fact.Kind == AbilityActionEventKind.Contact && fact.ContactKind == AbilityActionContactKind.Ability &&
                     drainingAt < 0f)
            {
                contact = Skills.ConstructedAbilityService.WaterVeilContactHeight(fact.Point);
                struckAt = fact.Age;
                Report("水帘挡弹", contact.Value, fact.Age, normal, kind: EffectEventKind.Clash, strength: 1f,
                    height: contact.Value.z);
                ReportResult(SpellResultKind.Intercepted, contact.Value, normal, amount: 1f, height: contact.Value.z);
                if (Skills.ConstructedAbilityService.WaterVeilRemainingForce(barrierCastId) == 0f)
                    Withdraw(fact.Age);
                else if (reinforced)
                {
                    reinforced = false;
                    Report("水帘卸浪", contact.Value, fact.Age, normal, kind: EffectEventKind.Marker,
                        height: contact.Value.z);
                }
            }
            else if (fact.Kind is AbilityActionEventKind.Completed or AbilityActionEventKind.Interrupted)
                Withdraw(fact.Age);
        }

        /// <summary>在共同屏障实际结束时撤下整面水。</summary>
        /// <param name="age">屏障结束时经过的世界秒数。</param>
        private void Withdraw(float age)
        {
            if (drainingAt >= 0f) return;
            drainingAt = age;
            Report("水帘退幕", centre, age, normal, kind: EffectEventKind.Recovering);
        }

        /// <summary>画水幕的当下形状，退幕以后只留短促的落水余势。</summary>
        /// <param name="elapsed">本次施放已经过的世界秒数。</param>
        protected override void Advance(float elapsed)
        {
            if (drainingAt >= 0f && elapsed - drainingAt >= Drain)
            {
                Report("水帘散尽", centre, elapsed, normal, kind: EffectEventKind.Completed);
                Complete();
                return;
            }
            drawing.Draw(elapsed, drainingAt, contact, struckAt, reinforced);
        }

        /// <summary>主动退出或换世界时一并回收剩余屏障和订阅。</summary>
        protected override void OnCancel()
        {
            Skills.ConstructedAbilityService.ActionConfirmed -= Observe;
            if (drainingAt < 0f) Skills.ConstructedAbilityService.Cancel(barrierCastId);
        }
    }

    /// <summary>水帘特有的力道用途。普通挡一箭，轻提抢时机，合浪留余力。</summary>
    /// <param name="rise">真实成幕秒数。</param>
    /// <param name="lifetime">最晚退幕秒数。</param>
    /// <param name="capacity">能消化的来弹力度。</param>
    internal sealed class WaterVeilStance(float rise, float lifetime, float capacity)
    {
        /// <summary>三种幕共享同一处屏障，只改变何时成幕、撤幕和能卸下多少来袭。</summary>
        internal static readonly WaterVeilStance Standard = new(.12f, 1.12f, 1f);
        internal static readonly WaterVeilStance Snap = new(.055f, .40f, 1f);
        internal static readonly WaterVeilStance Braced = new(.30f, 1.65f, 12f);

        /// <summary>水帘的动作时点和屏障容量。</summary>
        internal readonly float Rise = rise, Lifetime = lifetime, Capacity = capacity;

        /// <summary>按正式阵位已付费的力度选择起幕方式。</summary>
        /// <param name="power">配方为该阵位指定的力度。</param>
        internal static WaterVeilStance ForPower(float power) =>
            power >= 2f ? Braced : power >= 1.5f ? Snap : Standard;
    }
}

namespace Cultiway.Content.Skills
{
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>不同起落方式的屏障资料。编号相同，保留同人同时只有一面水幕的限制。</summary>
        private static AbilityDefinition waterVeilStandard, waterVeilSnap, waterVeilBraced;

        /// <summary>复用水幕形体及其真实碰撞边界。</summary>
        /// <param name="stance">该幕的成形和退场时点。</param>
        private static AbilityDefinition BuildWaterVeil(WaterVeilStance stance) => new()
        {
            Id = WaterVeilCast.BarrierId,
            Name = "水帘",
            Lifetime = stance.Lifetime,
            ConcurrentLimit = 1,
            Resource = "none",
            Cost = 0f,
            Cooldown = 0f,
            TargetRange = WaterVeilCast.Range,
            Impact = new ConstructionImpact { DamageScale = 0f },
            Use = new ConstructionUse { Channels = ActiveAbilityChannel.World, Target = ActiveAbilityTargetMode.Point },
            Binding = new ConstructionBinding { Anchor = AbilityAnchor.Target, FaceTarget = true },
            Root = new ConstructionNode
            {
                Id = "veil",
                Form = "water_curtain",
                Matter = "physical",
                Scale = .75f,
                Rotation = WaterVeilFacing(),
                ActiveFrom = stance.Rise,
                ActiveUntil = stance.Lifetime,
                ContactRole = ConstructionContactRole.Barrier,
                IgnoreFormClashes = true,
                SourceLoss = ConstructionSourceLoss.Continue,
                PixelPainter = WaterVeilDrawing.PainterId,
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

        /// <summary>沿用水幕形体声明的正面和上方向。</summary>
        private static float[] WaterVeilFacing()
        {
            Vector3 facing = FormResource.ReadFacing([0f, 1f, 0f], [0f, 0f, 1f], "water_curtain").eulerAngles;
            return [facing.x, facing.y, facing.z];
        }

        /// <summary>以已通过点选检查的目标起幕，并交给共用屏障扣除来弹力度。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="order">本次地面及任务许可。</param>
        /// <param name="normal">垂直于幕面的出手方向。</param>
        /// <param name="stance">该幕实际使用的时点与容量。</param>
        /// <param name="castId">被接受的共同屏障编号。</param>
        internal static bool StartWaterVeil(Actor source, in ActiveAbilityTarget order, Vector2 normal,
            WaterVeilStance stance, out long castId)
        {
            var target = new ActiveAbilityTarget(null, (Vector2)order.Position, attackKingdom: order.AttackKingdom,
                runtimeData: order.RuntimeData, worldScope: order.WorldScope);
            var capacity = CombatDamageEffects.PrepareEffect(source, stance.Capacity, ElementComposition.Static.empty);
            capacity.Damage = stance.Capacity;
            AbilityDefinition barrier = stance == WaterVeilStance.Braced
                ? waterVeilBraced ??= BuildWaterVeil(stance)
                : stance == WaterVeilStance.Snap
                    ? waterVeilSnap ??= BuildWaterVeil(stance)
                    : waterVeilStandard ??= BuildWaterVeil(stance);
            return Start(source.GetExtend(), ValidateDefinition(barrier), target, order.RuntimeData.Origin,
                out castId, prepaid: true, sourceDamage: capacity, sourceDirection: normal, selectionAlreadyChecked: true);
        }

        /// <summary>拦截已确认后，读取幕内还存有的力度。</summary>
        /// <param name="castId">本次屏障编号。</param>
        internal static float? WaterVeilRemainingForce(long castId) =>
            casts.Find(running => running.Id == castId)?.Cast.RemainingForce(0);

        /// <summary>把共同屏障的绝对触点换为原版画布使用的离地高度。</summary>
        /// <param name="worldPoint">已确认的绝对表面触点。</param>
        internal static Vector3 WaterVeilContactHeight(Vector3 worldPoint)
        {
            worldPoint.z -= simulation?.terrain?.Sample(worldPoint.x, worldPoint.y) ?? 0f;
            return worldPoint;
        }
    }
}
