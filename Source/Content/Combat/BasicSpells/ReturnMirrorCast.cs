using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Combat.Affixes;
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
    /// <summary>在身前翻起薄镜，接到本镜的构造反射回执后收镜。</summary>
    /// <param name="barrierId">本次实际屏障编号。</param>
    /// <param name="centre">施放时锁定的镜心地面位置。</param>
    /// <param name="facing">指向点选的水平朝向。</param>
    /// <param name="startedAt">屏障实际受理的世界时点。</param>
    /// <param name="scale">镜面相对原术的大小。</param>
    /// <param name="rise">屏障实际翻立所需秒数。</param>
    /// <param name="appearance">阵位的镜棱生长画法。</param>
    /// <param name="contactsAllowed">本次收镜前准许的反射次数。</param>
    internal sealed class ReturnMirrorCast(long barrierId, Vector2 centre, Vector2 facing, double startedAt,
        float scale, float rise, int contactsAllowed, SpellAppearance appearance) : PixelWorldCast
    {
        /// <summary>本术的技能栏资料与施放规则。</summary>
        internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReturnMirror", "element_root/pos",
            Cost, Range, 0f,
            (input, target) => Create(input, target), ActiveAbilityTargetMode.Point)
        {
            Mobility = ActiveAbilityCastMobility.Mobile,
            AimRule = (caster, target) => CanPlace(caster, target),
            Pattern = new("#f2dfaa")
            {
                Sequential = true,
                Scale = true,
                VisualScale = true,
                VisualGrowth = true,
                Results = [SpellResultKind.Intercepted],
                Effect = Rise,
                Create = (input, aim, part, look, _) => Create(input, aim, part.Slot.Scale, part.Slot.Primary, look),
            },
        };

        /// <summary>基础法术、内部屏障和空白构造画法的编号。</summary>
        internal const string AbilityId = "basic.return_mirror", BarrierId = "basic.return_mirror.barrier",
            PainterId = "basic.return_mirror.canvas";

        /// <summary>正式登记用的灵力、方向点选距离和固定的身前距离。</summary>
        internal const float Cost = 6f, Range = 6f, Reach = 1.55f;

        /// <summary>旧镜面形体的缩放、下移量及与可见镜片共用的尺寸。</summary>
        internal const float Scale = 1.65f, Lift = -.38f, HalfWidth = .55f * Scale,
            HalfHeight = .56f * Scale, Middle = .95f * Scale + Lift, Surface = .055f * Scale;

        /// <summary>镜面翻立、生效截止和退场所用的世界秒数。</summary>
        internal const float Rise = .13f, Lifetime = .69f, Tail = .2f;

        private static readonly Dictionary<long, ReturnMirrorCast> mirrors = new();
        internal static event Action<long, Vector3, Vector3, double, long, float> FireReflected;

        /// <summary>本次镜片的画布。</summary>
        private ReturnMirrorDrawing drawing;

        /// <summary>实际开始收镜的时点，尚未收镜时为空。</summary>
        private double? closingAt;

        /// <summary>依序保存本镜的真实触点和折返方向，以便两次闪光各自消退。</summary>
        private readonly List<(Vector3 Point, Vector3 Outgoing, float Time)> contacts = new(contactsAllowed);

        /// <summary>登记前检查方向点选以及身前镜面所占的地图边界。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="order">点选和任务许可。</param>
        internal static bool CanPlace(Actor source, in ActiveAbilityTarget order) =>
            TryPlace(source, order, out _, out _);

        /// <summary>点选只决定方向，屏障固定出现在身前。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="order">点选和任务许可。</param>
        /// <param name="centre">确认后的镜心。</param>
        /// <param name="facing">本次水平朝向。</param>
        /// <param name="scale">本次镜片相对原术的大小。</param>
        private static bool TryPlace(Actor source, in ActiveAbilityTarget order, out Vector2 centre, out Vector2 facing,
            float scale = 1f)
        {
            centre = facing = default;
            MapBox map = World.world;
            if (source == null || map == null || order.WorldScope?.IsValid() == false) return false;
            Vector2 pick = order.Position;
            Vector2 offset = pick - source.current_position;
            if (!(offset.sqrMagnitude <= Range * Range) ||
                map.GetTile(Mathf.FloorToInt(pick.x), Mathf.FloorToInt(pick.y)) is not { } tile ||
                order.WorldScope?.Allows(AbilityId, tile) == false) return false;

            facing = offset.sqrMagnitude > .0001f ? offset.normalized :
                source.flip ? Vector2.right : Vector2.left;
            centre = source.current_position + facing * Reach;
            return FitsFace(centre, facing, order.WorldScope, AbilityId, scale);
        }

        internal static bool FitsFace(Vector2 centre, Vector2 facing, ConstructionWorldScope scope, string ability,
            float scale)
        {
            MapBox map = World.world;
            var extent = new Vector2(Mathf.Abs(facing.y), Mathf.Abs(facing.x)) * HalfWidth +
                         new Vector2(Mathf.Abs(facing.x), Mathf.Abs(facing.y)) * .23f;
            extent *= scale;
            int left = Mathf.FloorToInt(centre.x - extent.x), right = Mathf.FloorToInt(centre.x + extent.x);
            int bottom = Mathf.FloorToInt(centre.y - extent.y), top = Mathf.FloorToInt(centre.y + extent.y);
            if (left < 0 || bottom < 0 || right >= MapBox.width || top >= MapBox.height) return false;
            if (scope == null) return true;
            for (int tileY = bottom; tileY <= top; tileY++)
            for (int tileX = left; tileX <= right; tileX++)
                if (!scope.Allows(ability, map.GetTileSimple(tileX, tileY))) return false;
            return true;
        }

        /// <summary>正式入口核对目标和支付后调用，实际屏障获准才生成镜片画面。</summary>
        /// <param name="input">本次施术者。</param>
        /// <param name="order">本次方向点选及任务许可。</param>
        /// <param name="scale">阵位所用镜片大小，窄镜能更快翻立。</param>
        /// <param name="linger">主阵位允许用剩余屏障容量接第二发。</param>
        /// <param name="appearance">阵位的镜棱生长画法。</param>
        internal static ReturnMirrorCast Create(PixelWorldCastInput input, in ActiveAbilityTarget order,
            float scale = 1f, bool linger = false, SpellAppearance appearance = default)
        {
            Actor source = input.Source;
            if (!TryPlace(source, order, out Vector2 centre, out Vector2 facing, scale)) return null;
            float rise = RiseTime(scale);
            PixelFxPresentation.RegisterReturnMirrorPainter();
            return ConstructedAbilityService.StartReturnMirror(source, order, centre, facing, scale, rise,
                out long id, out double time)
                ? new ReturnMirrorCast(id, centre, facing, time, scale, rise, linger ? 2 : 1, appearance) : null;
        }

        internal static float RiseTime(float scale) => Mathf.Max(.055f, Rise * Mathf.Min(1f, scale * scale));

        /// <summary>跟随已经受理的屏障翻起镜片，记录起手并让人物朝向点选。</summary>
        /// <param name="input">正式施放资料。</param>
        protected override void Begin(PixelWorldCastInput input)
        {
            drawing = Own(new ReturnMirrorDrawing(Root, centre, facing, unchecked((int)Id), scale, rise, appearance));
            mirrors.Add(barrierId, this);
            ConstructedAbilityService.ActionConfirmed += Observe;
            ConstructedAbilityService.ReflectionConfirmed += Reflect;
            if (Mathf.Abs(facing.x) > .001f) Source.lookTowardsPosition(centre);
            Report("返镜翻起", centre, 0f, facing, kind: EffectEventKind.Preparing);
        }

        /// <summary>从屏障的实际阶段取得生效和自然结束的时点。</summary>
        /// <param name="action">构造已经确认的动作。</param>
        private void Observe(ConstructedActionEvent action)
        {
            if (action.CastId != barrierId || action.Fact.Node != 0 || closingAt.HasValue) return;
            AbilityActionEvent fact = action.Fact;
            if (fact.Kind == AbilityActionEventKind.Active)
                Report("返镜立定", centre, fact.Age, facing, kind: EffectEventKind.Active);
            else if (fact.Kind == AbilityActionEventKind.Contact && fact.ContactKind == AbilityActionContactKind.Ability)
            {
                Vector3 hit = ConstructedAbilityService.ReturnMirrorContactPoint(fact.Point);
                Vector2 outward = Vector2.Dot((Vector2)hit - centre, facing) >= 0f ? facing : -facing;
                drawing.Strike(hit, fact.Age);
                Report("返镜挡击", hit, fact.Age, outward, kind: EffectEventKind.Clash, height: hit.z);
                ReportResult(SpellResultKind.Intercepted, hit, outward, amount: 1f, height: hit.z);
            }
            else if (fact.Kind == AbilityActionEventKind.Completed)
                Close(startedAt + fact.Age);
            else if (fact.Kind == AbilityActionEventKind.Interrupted)
                Cancel();
        }

        /// <summary>仅本次镜面确实交接了飞弹归属才从触点闪光。</summary>
        /// <param name="reflection">共同构造在改向及交接之后送出的回执。</param>
        private void Reflect(ConstructedReflection reflection)
        {
            if (reflection.BarrierCast != barrierId || reflection.BarrierNode != 0) return;
            ConfirmReflection(reflection.BarrierCast, ConstructedAbilityService.ReturnMirrorContactPoint(reflection.Position),
                reflection.OutgoingVelocity, reflection.WorldTime, reflection.PreviousOwner, reflection.Force);
        }

        /// <summary>旧火球已经改向及转手后，将实际接触回执送到施镜者的本次返镜。</summary>
        /// <param name="hit">实际镜面编号、触点和接手人物。</param>
        /// <param name="previousOwner">火球改向前的归属人物。</param>
        /// <param name="velocity">已经写回火球的折返速度。</param>
        /// <param name="force">按原规则消耗的屏障容量。</param>
        internal static void ConfirmFireReflection(ConstructedAbilityService.FireBarrierHit hit, long previousOwner,
            Vector3 velocity, float force)
        {
            FireReflected?.Invoke(hit.ReturnMirrorCastId, hit.Point, velocity, World.world.getCurWorldTime(),
                previousOwner, force);
            if (!mirrors.TryGetValue(hit.ReturnMirrorCastId, out ReturnMirrorCast mirror) || !mirror.SourceAlive) return;
            mirror.ConfirmReflection(hit.ReturnMirrorCastId, hit.Point, velocity,
                mirror.Map.getCurWorldTime(), previousOwner, force);
        }

        /// <summary>核对实际接触的是本次镜面，达到本镜的反射次数才主动收镜。</summary>
        /// <param name="hitBarrierId">真实接触的屏障施放编号。</param>
        /// <param name="point">实际触点及离地高度。</param>
        /// <param name="velocity">飞弹反射后的速度。</param>
        /// <param name="time">确认反射的世界时点。</param>
        /// <param name="previousOwner">反射前的飞弹归属。</param>
        /// <param name="force">反射消耗的容量。</param>
        private void ConfirmReflection(long hitBarrierId, Vector3 point, Vector3 velocity, double time,
            long previousOwner, float force)
        {
            if (hitBarrierId != barrierId || closingAt.HasValue) return;
            float age = (float)(time - startedAt);
            Vector3 outgoing = velocity.normalized;
            contacts.Add((point, outgoing, age));
            Report("返镜反射", point, age, outgoing,
                target: previousOwner, kind: EffectEventKind.Reflected, strength: force,
                height: point.z);
            if (contacts.Count < contactsAllowed) return;
            Close(time);
            ConstructedAbilityService.Cancel(barrierId);
        }

        /// <summary>锁定收镜时点，画面在同一时钟上短促退场。</summary>
        /// <param name="time">屏障确认退出的世界时点。</param>
        private void Close(double time)
        {
            closingAt = time;
            Report("返镜收拢", centre, (float)(time - startedAt), facing, kind: EffectEventKind.Recovering);
        }

        /// <summary>随实际世界时间推进镜片和触点余屑。</summary>
        /// <param name="elapsed">专属画面已经过的世界秒数。</param>
        protected override void Advance(float elapsed)
        {
            double now = Map.getCurWorldTime();
            float closing = closingAt.HasValue ? Mathf.Max(0f, (float)(now - closingAt.Value)) : -1f;
            if (closing >= Tail)
            {
                Report("返镜合尽", centre, (float)(now - startedAt), facing, kind: EffectEventKind.Completed);
                Complete();
                return;
            }
            drawing.Draw((float)(now - startedAt), closing, contacts);
        }

        /// <summary>离场时解除本次订阅并回收仍在的屏障。</summary>
        protected override void OnCancel()
        {
            mirrors.Remove(barrierId);
            ConstructedAbilityService.ActionConfirmed -= Observe;
            ConstructedAbilityService.ReflectionConfirmed -= Reflect;
            ConstructedAbilityService.Cancel(barrierId);
        }
    }
}

namespace Cultiway.Content.Skills
{
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>沿用基础冰屏的容量级别，入射过强时由共同规则消耗。</summary>
        private const float ReturnMirrorCapacity = 12f;

        /// <summary>现有仪镜提供薄面接触形状，沿用共同反射与伤害归属。</summary>
        private static readonly AbilityDefinition ReturnMirrorBarrier = MakeReturnMirrorBarrier(1f, ReturnMirrorCast.Rise);

        /// <summary>用同一镜形、反射规则和能力编号建立实际截面。</summary>
        /// <param name="scale">镜片相对原术的大小。</param>
        /// <param name="rise">屏障实际翻立所需秒数。</param>
        private static AbilityDefinition MakeReturnMirrorBarrier(float scale, float rise, bool allowMultiple = false) => new()
        {
            Id = ReturnMirrorCast.BarrierId,
            Name = "返镜",
            Lifetime = ReturnMirrorCast.Lifetime,
            ConcurrentLimit = allowMultiple ? 0 : 1,
            Resource = "none",
            Cost = 0f,
            Cooldown = 0f,
            TargetRange = ReturnMirrorCast.Reach,
            Impact = new ConstructionImpact { DamageScale = 0f },
            Use = new ConstructionUse { Channels = ActiveAbilityChannel.World, Target = ActiveAbilityTargetMode.Point },
            Binding = new ConstructionBinding { Anchor = AbilityAnchor.Target, FaceTarget = true, Height = ReturnMirrorCast.Lift },
            Root = new ConstructionNode
            {
                Id = "mirror",
                Form = "ritual_mirror",
                Matter = "iron",
                Scale = ReturnMirrorCast.Scale * scale,
                Rotation = ReturnMirrorFacing(),
                ActiveFrom = rise,
                ActiveUntil = ReturnMirrorCast.Lifetime,
                ContactRole = ConstructionContactRole.Barrier,
                Interception = ConstructionInterception.Reflect,
                PixelPainter = ReturnMirrorCast.PainterId
            }
        };

        /// <summary>把原仪镜的前向及上向转到本次共同屏障的坐标。</summary>
        private static float[] ReturnMirrorFacing()
        {
            Vector3 angles = FormResource.ReadFacing([0f, -1f, 0f], [0f, 0f, 1f], "ritual_mirror").eulerAngles;
            return [angles.x, angles.y, angles.z];
        }

        /// <summary>按镜心建立一个共同屏障，灵力由基础法术入口支付。</summary>
        /// <param name="source">本次施术者。</param>
        /// <param name="order">原点选、使用来源及任务许可。</param>
        /// <param name="centre">实际放镜位置。</param>
        /// <param name="facing">本次水平朝向。</param>
        /// <param name="scale">镜片相对原术的大小。</param>
        /// <param name="rise">屏障实际翻立所需秒数。</param>
        /// <param name="id">受理后的屏障编号。</param>
        /// <param name="startedAt">实际受理的世界时点。</param>
        internal static bool StartReturnMirror(Actor source, in ActiveAbilityTarget order, Vector2 centre, Vector2 facing,
            float scale, float rise, out long id, out double startedAt, bool allowMultiple = false)
        {
            var target = new ActiveAbilityTarget(null, centre, attackKingdom: order.AttackKingdom,
                runtimeData: order.RuntimeData, worldScope: order.WorldScope);
            var capacity = CombatDamageEffects.PrepareEffect(source, ReturnMirrorCapacity, ElementComposition.Static.empty);
            capacity.Damage = ReturnMirrorCapacity;
            startedAt = LogicTime;
            AbilityDefinition barrier = scale == 1f && !allowMultiple ? ReturnMirrorBarrier :
                MakeReturnMirrorBarrier(scale, rise, allowMultiple);
            return Start(source.GetExtend(), ValidateDefinition(barrier, cache: barrier == ReturnMirrorBarrier),
                target, order.RuntimeData.Origin,
                out id, prepaid: true, sourceDamage: capacity, sourceDirection: facing, selectionAlreadyChecked: true);
        }

        /// <summary>将已确认的接触位置换成画布使用的离地高度。</summary>
        /// <param name="point">共同构造的绝对触点。</param>
        internal static Vector3 ReturnMirrorContactPoint(Vector3 point)
        {
            point.z -= simulation?.terrain?.Sample(point.x, point.y) ?? 0f;
            return point;
        }
    }
}

namespace Cultiway.Content.Visuals.PixelFx
{
    public sealed partial class PixelFxPresentation
    {
        /// <summary>实体沿用原仪镜的接触面，屏幕上只显示返镜自己的像素画布。</summary>
        internal static void RegisterReturnMirrorPainter()
        {
            if (runtime.Registry.TryPainter(ReturnMirrorCast.PainterId, out _)) return;
            runtime.Registry.AddPainter(ReturnMirrorCast.PainterId, static (in EffectPose pose, List<PixelDraw> output) => { });
            currentPainters = runtime.Registry.CapturePainters();
        }
    }
}
