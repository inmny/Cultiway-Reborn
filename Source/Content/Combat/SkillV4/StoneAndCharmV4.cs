using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Abstract;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>石化定住点选的敌人，魅惑使敌人暂时避开施术者一方。</summary>
internal static class StoneAndCharmV4
{
    /// <summary>技能编号也用作原版状态的独立编号。</summary>
    internal const string StoneId = "v4.petrify", CharmId = "v4.charm";

    /// <summary>作用距离以地格为单位，状态时长以世界秒计。</summary>
    private const float StoneRange = 6f, CharmRange = 8f, StoneTime = 3f, CharmTime = 5f;

    /// <summary>只保留魅惑所需的临时敌我规则，时长由原版状态管理。</summary>
    private static ConditionalWeakTable<Actor, CharmBond> charms = new();

    /// <summary>施放时固定受术者身份，避免旧瞄准跟到对象池中后来的人。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, ActorData> recipients = new();

    /// <summary>技能栏中的石化入口。</summary>
    internal static BasicSpellDefinition StoneDefinition => Definition(StoneId, "Petrify", "earth", 8f,
        StoneRange, StoneRecipe);

    /// <summary>技能栏中的魅惑入口。</summary>
    internal static BasicSpellDefinition CharmDefinition => Definition(CharmId, "Charm", "neg", 9f,
        CharmRange, CharmRecipe);

    /// <summary>石缝从选定脚点合拢。敌人离开脚点就能躲过。</summary>
    internal static SpellRecipe StoneRecipe { get; } = Build(charm: false);

    /// <summary>魅光从肩前发出。挡面和地形能截断它。</summary>
    internal static SpellRecipe CharmRecipe { get; } = Build(charm: true);

    /// <summary>两招共用直接点人的受理方式和各自的敌方资格判断。</summary>
    private static BasicSpellDefinition Definition(string id, string key, string icon, float cost, float range,
        SpellRecipe recipe) => new(id, "Cultiway.SkillV4." + key, "element_root/" + icon, cost, range, 0f,
        (input, aim) => WorldSpellCast.Create(id, recipe, input.Source, aim, resolvedPoint: input.Target),
        ActiveAbilityTargetMode.Object)
    {
        Role = BasicSpellRole.Control,
        Relation = SkillUseTargetRelation.Hostile,
        PrepareWithAim = true,
        AimRule = (source, order) => CanTarget(id, source, order),
    };

    /// <summary>以配方的真实接触事件挂上原版状态。</summary>
    /// <param name="charm">是否构造飞行的魅光。</param>
    private static SpellRecipe Build(bool charm)
    {
        SpellEventKind stops = SpellEventKind.Actor |
            (charm ? SpellEventKind.Obstacle | SpellEventKind.Blocked : SpellEventKind.None);
        return new SpellRecipe(new ControlShape(charm))
        {
            Gesture = charm ? SpellGesture.Charm : SpellGesture.Petrify,
            Origin = charm ? SpellOrigins.AboveSource(.5f) : SpellOrigins.AtSlot,
            Trajectory = charm ? FlyCharm : SpellTrajectories.Still,
            Windup = charm ? .19f : .30f,
            Duration = charm ? .42f : .16f,
            Contact = new ContactRule(stops, stops, force: charm ? 1f : 0f),
            Effects = [new(SpellEventKind.Actor, touch => Apply(touch, charm), SpellRepeat.OncePerPart,
                emits: SpellEventKind.StatusApplied)],
        };
    }

    /// <summary>魅光沿稍微弯曲的路线飞到原本瞄准的位置。</summary>
    private static Vector3 FlyCharm(in CastStep step, float age)
    {
        float fraction = Mathf.Clamp01(age / .40f);
        Vector3 end = step.Aim + Vector3.forward * .40f;
        Vector3 bend = new(-step.Forward.y, step.Forward.x, .36f);
        return Vector3.Lerp(step.Origin, end, fraction) + bend * (.75f * Mathf.Sin(fraction * Mathf.PI));
    }

    /// <summary>受理与接触都重新核对人物、距离、站位和任务边界。</summary>
    private static bool CanTarget(string id, Actor source, in ActiveAbilityTarget order)
    {
        if (World.world is not { } map || order.Object is not Actor { data: not null } target ||
            source?.data == null || !SkillTargetRelationResolver.IsHostile(source, target, order.AttackKingdom) ||
            target.hasStatus(id) || !WallSparkContact.IsGrounded(map, target) || target.under_forces ||
            ControllableUnit.isControllingUnit(target) || target.hasStatus("possessed")) return false;

        bool charm = id == CharmId;
        float range = charm ? CharmRange : StoneRange;
        if ((target.current_position - source.current_position).sqrMagnitude > range * range ||
            order.WorldScope?.IsValid() == false ||
            order.WorldScope?.Allows(id, WallSparkContact.TileAt(map, target.current_position)) == false) return false;

        return !charm || !target.hasTag("strong_mind") && !target.asset.skip_fight_logic &&
            source.kingdom != null && target.kingdom != null && source.kingdom != target.kingdom &&
            (order.AttackKingdom == null || source.kingdom == order.AttackKingdom) &&
            source.kingdom.isEnemy(target.kingdom);
    }

    /// <summary>只接受本次点选且仍在原世界中的那个人。</summary>
    private static Actor ReadTarget(WorldSpellCast world, long id, bool charm)
    {
        if (world.Order.Object is not Actor target || target.data == null || target.id != id ||
            World.world.units.get(id) != target || !world.Allows(target.current_position)) return null;
        if (recipients.GetValue(world, _ => target.data) != target.data) return null;
        var order = new ActiveAbilityTarget(target, target.current_position, attackKingdom: world.AttackKingdom,
            worldScope: world.Order.WorldScope);
        return CanTarget(charm ? CharmId : StoneId, world.Caster, order) ? target : null;
    }

    /// <summary>确认原版确实挂上状态后，才中止现有动作并记录效果。</summary>
    private static void Apply(SpellEffectContext context, bool charm)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor target = world.Local == null ? ReadTarget(world, hit.Target, charm) : world.ContactPerson(hit.Target);
        if (world.Local != null && target == null)
        {
            SpellOperations.ApplyStatus(context, charm ? "charmed" : "petrified", charm ? CharmTime : StoneTime);
            return;
        }
        if (target == null) return;

        using var sourceScope = new Core.Combat.CombatControl.SourceScope(world.Caster, target, world.CasterPower);
        string id = charm ? CharmId : StoneId;
        float duration = charm ? CharmTime : StoneTime;
        if (!target.addStatusEffect(id, duration, false) || ActiveStatus(target, id) is not { } status) return;
        if (world.Local != null)
        {
            context.EmitStatus(CombatStatusEffects.NativeApplication(target, id));
            return;
        }
        if (charm)
        {
            charms.Remove(target);
            charms.Add(target, new CharmBond(World.world, world.Caster, target, status, world.Order.WorldScope));
            if (BlocksAttack(target, target.attack_target) || BlocksAttack(target, target.beh_actor_target))
            {
                CombatWorldService.ReleaseActorTakeover(target);
                target.cancelAllBeh();
            }
            ShowCharm(target);
        }
        else
        {
            CombatWorldService.ReleaseActorTakeover(target);
            target.cancelAllBeh();
            target.updateStats();
        }
        context.EmitStatus(CombatStatusEffects.NativeApplication(target, id));
    }

    /// <summary>从原版状态表读取仍属于本人的状态。</summary>
    private static Status ActiveStatus(Actor actor, string id) =>
        actor?.data != null && actor.isAlive() && actor.getStatusesDict().TryGetValue(id, out Status status) &&
        !status.is_finished && status.sim_object == actor && status.getRemainingTime() > 0d ? status : null;

    /// <summary>战斗与绘制查询同一份石化状态。</summary>
    internal static bool IsPetrified(Actor actor) => ActiveStatus(actor, StoneId) != null;

    /// <summary>魅惑仅更改此人的出手对象，同国和仍属同一联盟的一方受保护。</summary>
    internal static bool BlocksAttack(Actor actor, BaseSimObject target) =>
        actor != null && target?.kingdom != null && charms.TryGetValue(actor, out CharmBond bond) &&
        ActiveStatus(actor, CharmId) == bond.Status && bond.IsCurrent(actor) && bond.Protects(target.kingdom);

    /// <summary>人物回收或死亡时关闭本招状态及临时敌我规则。</summary>
    internal static void Forget(Actor actor)
    {
        charms.Remove(actor);
        actor.finishStatusEffect(CharmId);
        actor.finishStatusEffect(StoneId);
    }

    /// <summary>卸载世界时丢弃临时敌我关系。原版会随世界卸载状态实例。</summary>
    internal static void ClearWorld() => charms = new();

    /// <summary>原版定时回调撤掉失效的魅惑，其余时间沿用原版心形反馈。</summary>
    internal static bool UpdateCharm(BaseSimObject target, WorldTile _)
    {
        Actor actor = target.a;
        if (!charms.TryGetValue(actor, out CharmBond bond) || !bond.IsCurrent(actor))
        {
            charms.Remove(actor);
            actor.finishStatusEffect(CharmId);
            return false;
        }
        if (ActiveStatus(actor, CharmId) == bond.Status) ShowCharm(actor);
        return true;
    }

    /// <summary>到期或被净化后释放对原施术者的引用。</summary>
    internal static void FinishCharm(Actor actor, Status status)
    {
        if (charms.TryGetValue(actor, out CharmBond bond) && bond.Status == status) charms.Remove(actor);
    }

    /// <summary>沿用原版心形特效，提示正在改变攻击选择的人物。</summary>
    private static void ShowCharm(Actor target) =>
        EffectsLibrary.spawnAt("fx_hearts", target.current_position, target.current_scale.y);

    /// <summary>记住本次涉及的真实人物和阵营，阵营一变就结束该条指令。</summary>
    private sealed class CharmBond(MapBox world, Actor source, Actor target, Status status, ConstructionWorldScope scope)
    {
        /// <summary>施术者与受术者的数据用于识别原版对象池复用。</summary>
        private readonly ActorData sourceIdentity = source.data, targetIdentity = target.data;

        /// <summary>命中当刻的两方归属。</summary>
        private readonly Kingdom protectedKingdom = source.kingdom, originalKingdom = target.kingdom;

        /// <summary>只由这一次原版状态实例控制攻击。</summary>
        internal Status Status { get; } = status;

        /// <summary>死亡、换世界、换阵营、休战和任务失效都结束魅惑。</summary>
        internal bool IsCurrent(Actor actor) => World.world == world && actor.data == targetIdentity &&
            actor.kingdom == originalKingdom && source.data == sourceIdentity && source.isAlive() &&
            source.kingdom == protectedKingdom && protectedKingdom.isEnemy(originalKingdom) &&
            scope?.IsValid() != false;

        /// <summary>本国始终使用实际原版阵营，联盟成员也必须当前友好。</summary>
        internal bool Protects(Kingdom kingdom)
        {
            if (kingdom == protectedKingdom) return true;
            var alliance = protectedKingdom.getAlliance();
            return alliance != null && kingdom.getAlliance() == alliance && !protectedKingdom.isEnemy(kingdom);
        }
    }

    /// <summary>石化合拢地面石裂，魅惑以起伏的带状光芒飞行。</summary>
    private sealed class ControlShape(bool charm) : SpellShape, IWorldSpellPlacement, IWorldSpellContacts
    {
        /// <summary>登记受术者身份，并在释放之前再次核对。</summary>
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            ReadTarget(world, step.TargetId, charm) != null;

        /// <summary>仅石化使用脚点覆盖面。魅光以窄小轮廓接触人物。</summary>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(frame.Size, charm ? Vector3.one * .16f : new Vector3(.70f, .70f, .20f)),
                frame.Forward, true);

        /// <summary>选中的人物仍在覆盖范围内时才报接触；魅光也保留场景和挡面接触。</summary>
        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Actor target = ReadTarget(world, part.Step.TargetId, charm);
            if (target != null)
            {
                float fraction = 1f;
                Vector3 foot = SpatialActorPose.Foot(target);
                Vector3 chest = foot + Vector3.forward * (SpatialActorPose.Height(target) * .40f);
                bool touches = charm ? part.Volume.SweepPoint(chest, chest - (next.Position - part.Frame.Position),
                    .25f, out fraction) : next.Progress >= 1f && part.VolumeAt(next).SweepPoint(foot, foot, 0f, out _);
                if (touches)
                {
                    Vector3 point = charm ? Vector3.Lerp(part.Frame.Position, next.Position, fraction) : foot;
                    contacts.Add(new SpellContact(charm ? fraction : 1f,
                        new SpellEvent(SpellEventKind.Actor, point, target.id, direction: next.Forward)));
                }
            }
            return part.Queries & ~SpellEventKind.Actor;
        }

        /// <summary>术式成形前先交代真正会合拢或出手的位置。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, .25f + .68f * frame.Progress, false);

        /// <summary>成形后沿实际轨迹和覆盖面推进画面。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, 1f, false);

        /// <summary>只在确认状态时于真实触点显示命中亮面。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.StatusApplied || brush is not WorldSpellBrush world) return;
            var hit = new SpellFrame(result.Point, frame.Forward, frame.Size, frame.Age, 1f, frame.Seed);
            world.UseArt(frame.Seed, static _ => new ContactGlint());
            world.KeepArt(frame.Seed, .27f, age => Paint(hit, world, 1f - age / .27f, true));
        }

        /// <summary>以原版单位的尺度画石片或魅光，不改变地图格。</summary>
        private void Paint(in SpellFrame frame, ISpellBrush brush, float alpha, bool impact)
        {
            Vector3 point = frame.Position;
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            if (charm)
            {
                Vector3 side = (Vector3)frame.Side * scale;
                Vector3 trail = (Vector3)frame.Forward * (.40f * scale);
                float wave = Mathf.Sin(frame.Age * 18f) * .11f;
                brush.Line(point - trail - side * (.12f + wave), point + side * .10f, .20f * scale, "#4e294f", alpha);
                brush.Line(point - trail * .65f + side * (.11f + wave), point, .11f * scale, "#c86294", alpha);
                brush.Disc(point, new Vector2(.12f, .09f) * scale, "#ffd1d7", alpha);
                return;
            }

            brush.Disc(point, new Vector2(.62f, .51f) * scale, "#343333", alpha * .72f);
            for (int index = 0; index < 5; index++)
            {
                float angle = (index * 2.4f + (frame.Seed & 7) * .19f);
                Vector3 ray = new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                float lift = impact ? .23f + index * .05f : .05f + frame.Progress * .18f;
                Vector3 edge = point + ray * ((.43f + index % 2 * .11f) * scale);
                Vector3 ridge = point + ray * (.20f * scale) + Vector3.forward * (lift * scale);
                brush.Line(edge, ridge, .15f * scale, "#635e55", alpha);
                brush.Disc(ridge, new Vector2(.095f, .06f) * scale, "#b6ad98", alpha);
            }
        }

        /// <summary>收势由当前法术画层统一回收。</summary>
        private sealed class ContactGlint : System.IDisposable
        {
            /// <summary>短闪沿用法术的画布，没有独立图层需要销毁。</summary>
            public void Dispose() { }
        }
    }
}

/// <summary>登记两种原版可计时、可解除且随人物回收的战斗状态。</summary>
internal sealed class StoneAndCharmStatuses : ICanInit
{
    /// <summary>定身和停动画用原版标签，禁止法术使用项目已有的标签。</summary>
    public void Init()
    {
        var stone = new StatusAsset
        {
            id = StoneAndCharmV4.StoneId,
            locale_id = "Cultiway.SkillV4.Petrify",
            path_icon = "ui/Icons/iconGreygoo",
            can_be_cured = true,
        };
        stone.base_stats.addTag("immovable");
        stone.base_stats.addTag("frozen_ai");
        stone.base_stats.addTag("stop_idle_animation");
        stone.base_stats.addTag(ActorControlTags.Silenced);
        stone.GetExtend<StatusAssetExtend>().negative = true;
        AssetManager.status.add(stone);

        var charm = new StatusAsset
        {
            id = StoneAndCharmV4.CharmId,
            locale_id = "Cultiway.SkillV4.Charm",
            path_icon = "ui/Icons/iconLovers",
            can_be_cured = true,
            affects_mind = true,
            opposite_tags = ["strong_mind"],
            action_interval = .85f,
            action = StoneAndCharmV4.UpdateCharm,
        };
        charm.GetExtend<StatusAssetExtend>().negative = true;
        AssetManager.status.add(charm);
    }
}
