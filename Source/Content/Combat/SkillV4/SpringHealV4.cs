using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>基础回春的收息、单体恢复与实收反馈。</summary>
internal static class SpringHealV4
{
    /// <summary>默认原地施放只为结束检测留出一小段时间，计入原收息时长。</summary>
    private const float SettleTime = .01f;

    /// <summary>默认在自己的脚下收息，轨迹结束时结算一次。</summary>
    internal static SpellRecipe Recipe { get; } = new(new GatheringLeaves())
    {
        Origin = SpellOrigins.AtSlot,
        Trajectory = SpellTrajectories.Still,
        Windup = SpringHealCast.GatherTime - SettleTime,
        Duration = SettleTime,
        SharesEffect = true,
        Effects = [new(SpellEventKind.Expired, SpellOperations.Bind(HealRecipient, SpellOperations.Restore(0)), SpellRepeat.OncePerPart, emits: SpellEventKind.Healed)],
    };

    /// <summary>确认锁定的人仍接触本份春息，从原恢复入口取得实际增加量。</summary>
    /// <param name="effect">四代交给恢复效果的终点事件和本份阵位资料。</param>
    private static void HealRecipient(SpellEffectContext effect)
    {
        if (effect.World is not WorldSpellCast world || world.Order.WorldScope?.IsValid() == false ||
            !world.Allows(effect.Result.Point)) return;
        Actor caster = world.Caster;
        CastStep step = effect.Part.Step;
        Actor recipient = step.IsFollowUp ? FindRecipient(step.TargetId) : caster;
        if (recipient?.data == null || !recipient.isAlive() ||
            !SkillTargetRelationResolver.IsFriendly(caster, recipient, world.AttackKingdom)) return;

        Vector3 foot = SpatialActorPose.Foot(recipient);
        if (!world.Allows(foot)) return;
        float height = SpatialActorPose.Height(recipient);
        Vector3 head = foot + Vector3.forward * height;
        if (!effect.Part.Volume.SweepPoint(foot, head, Mathf.Min(.42f, height * .5f), out _)) return;

        var before = SpringHealCast.ReadLife(recipient);
        float requested = SpringHealCast.RequestRecovery(before, world.EffectScale * effect.Part.Recipe.Potency * step.EffectShare);
        if (effect.Part.Recipe.Arrangement?.EvenShares == true &&
            !recipient.GetExtend().HasComponent<YuanshenSoulCarrierState>())
        {
            // 先把整次治疗折成整数，再分给各拍。小额治疗不会因分得更细而多补。
            float full = SpringHealCast.RequestRecovery((0f, before.Maximum), world.EffectScale);
            long total = full > 0f ? Mathf.Max(1, Mathf.RoundToInt(full)) : 0;
            int count = effect.Part.Recipe.Count;
            int index = step.FormationIndex;
            requested = total * (index + 1) / count - total * index / count;
        }
        if (!(requested > 0f)) return;
        CombatResourceEffects.RestoreHealth(recipient, requested);
        float restored = SpringHealCast.ReadLife(recipient).Current - before.Current;
        if (restored > 0f)
            effect.Emit(new SpellEvent(SpellEventKind.Healed, foot, recipient.id, restored));
    }

    /// <summary>取上一招实际触点指向的人物；无人物编号的触点没有受术者。</summary>
    /// <param name="id">本份接续带来的人物编号。</param>
    private static Actor FindRecipient(long id) => id != 0 ? World.world.units.get(id) : null;

    /// <summary>用同一组三层叶片绘制收息、展叶和空收。</summary>
    private sealed class GatheringLeaves : SpellShape
    {
        /// <summary>春息围绕脚点和衣摆；治疗目标由效果规则指定。</summary>
        /// <param name="frame">当前叶片的姿态和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = Vector3.Scale(new Vector3(.85f, .30f, .36f), frame.Size);
            return new SpellVolume(frame.Position + Vector3.forward * (half.z + .08f), half, frame.Forward, true);
        }

        /// <summary>用共用蓄势进度合拢叶片。</summary>
        /// <param name="frame">本阵位蓄势进度。</param>
        /// <param name="brush">四代画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress);

        /// <summary>释放后沿四代轨迹携带合拢的叶片。</summary>
        /// <param name="frame">本阵位当前的位置和尺寸。</param>
        /// <param name="brush">四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, 1f);

        /// <summary>轨迹结束时收叶，收到实际恢复结果后在受术者的结算脚点展叶。</summary>
        /// <param name="frame">本阵位当前的姿态和画面尺寸。</param>
        /// <param name="result">四代确认的结束或实收事件。</param>
        /// <param name="brush">延续并回收本阵位画面的画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Expired or SpellEventKind.Healed)) return;

            bool restored = result.Kind == SpellEventKind.Healed;
            Actor recipient = world.Cast.Local != null ? null : FindRecipient(result.Target) ?? world.Cast.Caster;
            float height = recipient == null ? 1f : SpatialActorPose.Height(recipient);
            Vector3 anchor = result.Point;
            Vector3 size = frame.Size;
            SpringHealLeaves leaves = world.UseArt(frame.Seed, static root => new SpringHealLeaves(root));
            world.KeepArt(frame.Seed, restored ? SpringHealCast.FinishAfter : SpringHealCast.EmptyAfter,
                age => leaves.Draw(anchor, height, 1f, age, restored, size));
        }

        /// <summary>按当前轨迹位置和收息进度绘制合拢中的叶片。</summary>
        /// <param name="frame">当前阵位的姿态和尺寸。</param>
        /// <param name="brush">持有本阵位画层的画笔。</param>
        /// <param name="gather">收息完成比例。</param>
        private static void Paint(in SpellFrame frame, ISpellBrush brush, float gather)
        {
            if (brush is not WorldSpellBrush world) return;
            SpringHealLeaves leaves = world.UseArt(frame.Seed, static root => new SpringHealLeaves(root));
            float height = world.Cast.BodyHeight;
            leaves.Draw(frame.Position, height, gather, -1f, false, frame.Size);
        }
    }
}
