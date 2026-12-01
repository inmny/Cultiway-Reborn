using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>火与雪沿着点选方向推进，雷云留在阵位上分拍落雷。</summary>
internal static class ElementalStormsV4
{
    /// <summary>三个风暴的地面半径。</summary>
    private const float FireRadius = 1.75f, IceRadius = 2.25f, CloudRadius = 4.2f;
    /// <summary>火、雪推进时长与各自的作用间隔。</summary>
    private const float FireDuration = 3.35f, FireInterval = .48f, IceDuration = 4.08f, IceInterval = .62f;
    /// <summary>云底高度、相邻雷击的开始间隔与落雷的横向倍率。</summary>
    private const float CloudHeight = 5.5f, CloudInterval = 1.05f, StrikeScale = .8f;

    /// <summary>火龙卷的正式技能编号、名称及灵力消耗。</summary>
    internal static BasicSpellDefinition FireDefinition { get; } =
        new("v4.fire_tornado", "Cultiway.SkillV4.FireTornado", "artifact_atoms/cauldron_fire", 10f, 17f, FireRadius)
        { AimRule = CanDirectStorm, AlsoCheckDefaultAim = true };

    /// <summary>冰雪涡的正式技能编号、名称及灵力消耗。</summary>
    internal static BasicSpellDefinition IceDefinition { get; } =
        new("v4.blizzard_vortex", "Cultiway.SkillV4.BlizzardVortex", "artifact_atoms/frost_jade", 10f, 16f, IceRadius)
        { AimRule = CanDirectStorm, AlsoCheckDefaultAim = true, Role = BasicSpellRole.Control };

    /// <summary>引雷云的正式技能编号、名称及灵力消耗。</summary>
    internal static BasicSpellDefinition ThunderDefinition { get; } =
        new("v4.thunder_cloud", "Cultiway.SkillV4.ThunderCloud", "artifact_atoms/thunder_pattern", 17f, 20f, CloudRadius);

    /// <summary>火龙卷从近身侧起转，边走边烧伤实际触到的人。</summary>
    internal static SpellRecipe FireRecipe { get; } = new(new FireShape())
    {
        Origin = NearCaster,
        Trajectory = SpellTrajectories.LevelToAim(FireDuration),
        Windup = .38f,
        Duration = FireDuration,
        PulseInterval = FireInterval,
        ContactEvents = [new(SpellEventKind.Released | SpellEventKind.Pulse, TouchStorm, emits: SpellEventKind.Actor)],
        Effects =
        [
            WorldSpellEffects.Damage(9f, ElementComposition.Static.Fire, repeat: SpellRepeat.EveryEvent),
            new(SpellEventKind.Damage, Burn, emits: SpellEventKind.StatusApplied),
        ],
    };

    /// <summary>冰雪涡推进得更慢，覆盖更宽，冻伤后使目标暂时减速。</summary>
    internal static SpellRecipe IceRecipe { get; } = new(new IceShape())
    {
        Origin = NearCaster,
        Trajectory = SpellTrajectories.LevelToAim(IceDuration),
        Windup = .46f,
        Duration = IceDuration,
        PulseInterval = IceInterval,
        ContactEvents = [new(SpellEventKind.Released | SpellEventKind.Pulse, TouchStorm, emits: SpellEventKind.Actor)],
        Effects =
        [
            WorldSpellEffects.Damage(5.5f, ElementComposition.Static.Ice, repeat: SpellRepeat.EveryEvent),
            new(SpellEventKind.Damage, Chill, emits: SpellEventKind.StatusApplied),
        ],
    };

    /// <summary>同一朵雷云从出手到结束共安排四次带独立预警的正式落雷。</summary>
    internal static SpellRecipe ThunderRecipe { get; } = new(new CloudShape())
    {
        Origin = GroundSlot,
        Windup = .32f,
        Duration = 3.88f,
        PulseInterval = CloudInterval,
        Effects = [new(SpellEventKind.Released | SpellEventKind.Pulse, ScheduleStrike)],
    };

    /// <summary>移动风暴要有一小段路，防止把贴脚点击变成原地持续伤害。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="target">选中的地面位置或敌人。</param>
    private static bool CanDirectStorm(Actor caster, ActiveAbilityTarget target)
    {
        Vector2 point = target.Object?.current_position ?? (Vector2)target.Position;
        return (point - caster.current_position).sqrMagnitude >= .75f * .75f;
    }

    /// <summary>从施术者与瞄点间的近端起势，之后沿实际路线到达瞄点。</summary>
    /// <param name="aim">原出手点及瞄准方向。</param>
    /// <param name="slot">本份终点。</param>
    private static Vector3 NearCaster(in CastAim aim, Vector3 slot) =>
        Vector2.Lerp(aim.Source, slot, .18f);

    /// <summary>把雷云阵位落到地面，云体在它上方成形。</summary>
    /// <param name="aim">本次瞄准资料。</param>
    /// <param name="slot">雷云所在阵位。</param>
    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => (Vector2)slot;

    /// <summary>每拍用当时的风暴位置找敌人，进入和离开范围都取当前脚点。</summary>
    /// <param name="effect">风暴释放或周期作用的时点。</param>
    private static void TouchStorm(SpellEffectContext effect) =>
        WorldSpellEffects.ContactGroundCircle(effect, .9f, preferSelected: false);

    /// <summary>火伤实际扣血才点燃人物，余焰按本次扣血量走共用刷新规则。</summary>
    /// <param name="effect">真实扣血回报。</param>
    private static void Burn(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        Actor target = World.world.units.get(contact.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(target.current_position)) return;
        var hit = CombatDamageEffects.PrepareEffect(world.Caster, contact.Amount, ElementComposition.Static.Fire,
            attackerPowerLevel: world.PowerLevel);
        if (CombatStatusEffects.RefreshContactBurn(target, world.Caster, hit))
            ReportStatus(effect, target, StatusEffects.Burn);
    }

    /// <summary>冻伤后刷新脚下的减速，离开雪涡后仍可在短时间内恢复。</summary>
    /// <param name="effect">真实冻伤回报。</param>
    private static void Chill(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        Actor target = World.world.units.get(contact.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(target.current_position)) return;
        var applied = CombatStatusEffects.ApplyContactStatus(target, StatusEffects.Slow, 1.45f, world.Caster,
            world.PowerLevel ?? world.Caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Refresh,
            new BaseStats { [strings.S.multiplier_speed] = -.31f });
        if (!applied.IsNull && !applied.Tags.Has<TagRecycle>()) ReportStatus(effect, target, StatusEffects.Slow);
    }

    /// <summary>记录共享状态实际生效的时长与位置。</summary>
    /// <param name="effect">实际扣血后的效果入口。</param>
    /// <param name="target">成功受术的人物。</param>
    /// <param name="status">已经施加的状态。</param>
    private static void ReportStatus(SpellEffectContext effect, Actor target, StatusEffectAsset status) =>
        effect.Emit(new SpellEvent(SpellEventKind.StatusApplied, target.current_position, target.id,
            CombatStatusEffects.GetStatusRemaining(target, status), effect.Result.Direction));

    /// <summary>每拍先在云下挑选落点，然后交给普通四代落雷完成预警和真实接地。</summary>
    /// <param name="effect">同一朵云的释放或周期事件。</param>
    private static void ScheduleStrike(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellFrame frame = effect.Part.Frame;
        Vector2 centre = effect.Result.Point;
        if (!world.Allows(centre)) return;

        // 先扣出整道落雷的半径，保证每个警戒圈都能落在云下。
        float scale = WorldSpellEffects.GroundScale(frame.Size);
        float search = (CloudRadius - LightningSkills.Basic.Radius * StrikeScale) * scale;
        int beat = effect.Result.Kind == SpellEventKind.Released ? 0 :
            Mathf.RoundToInt(effect.Part.NextPulse / CloudInterval);
        Vector2 focus = centre + Unit(beat * 2.39996f + frame.Seed * .78f) * (search * .7f);
        Vector2 point = world.Allows(focus) ? focus : centre;
        float nearest = float.PositiveInfinity;
        long selected = 0;
        Actor caster = world.Caster;
        var enemies = new CombatTargeting.CastEnemies(caster.id, world.AttackKingdom ?? caster.kingdom);
        foreach (Actor enemy in CombatTargeting.EnemiesAround(centre, search, enemies))
        {
            Vector2 foot = enemy.current_position;
            float distance = (foot - focus).sqrMagnitude;
            if (enemy.position_height > LightningCast.GroundHeight || !world.Allows(foot) || distance > nearest ||
                distance == nearest && enemy.id >= selected) continue;
            point = foot;
            nearest = distance;
            selected = enemy.id;
        }

        // 落点从预警开始锁住。到放电时由原术检查当前位置、屏障和地表。
        SpellRecipe strike = LightningV4.Recipe.Copy();
        strike.Size = Vector3.Scale(frame.Size, new Vector3(StrikeScale, StrikeScale,
            CloudHeight / LightningSkills.Basic.Height));
        strike.KeepsCastDamageOrigin = true;
        effect.Spawn(strike, new CastAim(point, point, frame.Forward));
    }

    /// <summary>把一个角度转为地面方向。</summary>
    /// <param name="angle">用弧度表示的角度。</param>
    private static Vector2 Unit(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));

    /// <summary>移动风暴的作用圈与实际半径一致，主形和节奏由火、雪各自绘制。</summary>
    /// <param name="radius">活动范围的半径。</param>
    /// <param name="interval">两拍作用之间的秒数。</param>
    /// <param name="rim">贴地边界的颜色。</param>
    private abstract class DriftingShape(float radius, float interval, string rim) : SpellShape
    {
        /// <summary>按实际尺寸报告脚下的圆形范围。</summary>
        /// <param name="frame">当前风暴位置与大小。</param>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, radius);

        /// <summary>阵位先亮出第一拍的范围，再露出成形中的主体。</summary>
        /// <param name="frame">起势时的位置与进度。</param>
        /// <param name="brush">世界像素画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, 0f);

        /// <summary>主体沿真正的风暴位置移动，每次作用时边缘短暂提亮。</summary>
        /// <param name="frame">当前活动位置与时间。</param>
        /// <param name="brush">世界像素画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && !world.Cast.Allows(frame.Position)) return;
            float beat = 1f - Mathf.Clamp01(Mathf.Repeat(frame.Age, interval) / .16f);
            Paint(frame, brush, 1f - Mathf.InverseLerp(.88f, 1f, frame.Progress), beat);
        }

        /// <summary>先画真实边界，再按视觉尺寸绘制空中材料。</summary>
        /// <param name="frame">当前活动或起势的状态。</param>
        /// <param name="brush">世界像素画笔。</param>
        /// <param name="strength">当前成形或消散的程度。</param>
        /// <param name="beat">本拍实际作用后保留的亮度。</param>
        private void Paint(in SpellFrame frame, ISpellBrush brush, float strength, float beat)
        {
            float reach = radius * WorldSpellEffects.GroundScale(frame.ContactSize);
            const float segment = Mathf.PI * 2f / 16f;
            for (int i = 0; i < 16; i++)
            {
                Vector3 start = frame.Position + (Vector3)(Unit(i * segment) * reach);
                Vector3 end = frame.Position + (Vector3)(Unit((i + .64f) * segment) * reach);
                brush.Line(start, end, .13f, "#302936", strength * (.42f + .30f * beat));
                brush.Line(start, end, .064f, rim, strength * (.45f + .27f * beat));
            }
            DrawBody(frame, brush, radius * WorldSpellEffects.GroundScale(frame.Size), strength, beat);
        }

        /// <summary>按风暴自身材质画移动主体。</summary>
        /// <param name="frame">当前时间、位置及方向。</param>
        /// <param name="brush">世界像素画笔。</param>
        /// <param name="reach">可见主体的横向尺寸。</param>
        /// <param name="strength">成形或消散的程度。</param>
        /// <param name="beat">实际作用时的亮度。</param>
        protected abstract void DrawBody(in SpellFrame frame, ISpellBrush brush, float reach, float strength, float beat);
    }

    /// <summary>火焰绕着炭红色的火芯向高处翻卷。</summary>
    private sealed class FireShape() : DriftingShape(FireRadius, FireInterval, "#ff9c54")
    {
        /// <summary>从窄火根画到随风偏斜的开口，两条火带交错露出暗芯。</summary>
        /// <param name="frame">当前风暴形态。</param>
        /// <param name="brush">世界像素画笔。</param>
        /// <param name="reach">可见风暴半径。</param>
        /// <param name="strength">成形或消散的程度。</param>
        /// <param name="beat">实际作用时的亮度。</param>
        protected override void DrawBody(in SpellFrame frame, ISpellBrush brush, float reach, float strength, float beat)
        {
            float height = frame.Size.z * 3.65f * Mathf.Sqrt(strength);
            float turn = -frame.Age * 8.6f + frame.Seed;
            Vector3 lean = (Vector3)frame.Forward * (.42f * reach);
            brush.Disc(frame.Position, new Vector2(.57f, .28f) * reach, "#53262c", .8f * strength);
            Vector3 axis = frame.Position + (lean + Vector3.forward * height) * .77f;
            brush.Line(frame.Position, axis, reach * .32f, "#752b30", strength);
            for (int band = 0; band < 2; band++)
            {
                Vector3 previous = frame.Position;
                for (int i = 1; i <= 16; i++)
                {
                    float rise = i / 16f;
                    float angle = turn + band * Mathf.PI + rise * 8.6f;
                    float spread = reach * Mathf.Lerp(.11f, .69f, rise) * strength;
                    Vector3 point = frame.Position + lean * (rise * rise) + (Vector3)(Unit(angle) * spread) +
                        Vector3.forward * (height * rise);
                    float width = reach * Mathf.Lerp(.10f, .22f, rise);
                    brush.Line(previous, point, width * 1.58f, "#812831", strength);
                    brush.Line(previous, point, width, Mathf.Sin(angle) < 0f ? "#ff873b" : "#bc4840", strength);
                    if (Mathf.Sin(angle) < -.42f)
                        brush.Line(previous, point, width * .43f, "#ffe297", strength * (.65f + .35f * beat));
                    previous = point;
                }
            }
        }
    }

    /// <summary>冰雪涡贴地横卷，三道雪浪从暗蓝的近地层扫出冰棱。</summary>
    private sealed class IceShape() : DriftingShape(IceRadius, IceInterval, "#8bdaf2")
    {
        /// <summary>画由窄到宽的雪浪与外侧飞起的碎冰。</summary>
        /// <param name="frame">当前风暴形态。</param>
        /// <param name="brush">世界像素画笔。</param>
        /// <param name="reach">可见风暴半径。</param>
        /// <param name="strength">成形或消散的程度。</param>
        /// <param name="beat">实际作用时的亮度。</param>
        protected override void DrawBody(in SpellFrame frame, ISpellBrush brush, float reach, float strength, float beat)
        {
            float spread = reach * Mathf.Lerp(.35f, 1f, strength);
            float turn = frame.Age * 4.2f + frame.Seed;
            float height = frame.Size.z * strength;
            brush.Disc(frame.Position, new Vector2(.47f, .30f) * spread, "#354e75", .8f * strength);
            for (int band = 0; band < 3; band++)
            {
                Vector3 previous = frame.Position + Vector3.forward * (.4f * height);
                for (int i = 1; i <= 12; i++)
                {
                    float sweep = i / 12f;
                    float angle = turn + band * 2.0944f + sweep * 2.2f;
                    Vector3 point = frame.Position + (Vector3)(Unit(angle) * (.94f * spread * sweep)) +
                        Vector3.forward * (height * Mathf.Lerp(.20f, .78f, sweep * sweep));
                    float width = reach * (.05f + .24f * Mathf.Sin(sweep * Mathf.PI));
                    brush.Line(previous, point, width * 1.28f, "#354e75", strength);
                    brush.Line(previous, point, width, "#87c7e2", strength);
                    if (i >= 6)
                        brush.Line(previous, point, width * .46f, "#e2f5ff", strength * (.66f + .34f * beat));
                    previous = point;
                }
                Vector3 shard = previous + (Vector3)(Unit(turn + band * 2.0944f + 2.2f) * (.08f * reach)) +
                    Vector3.forward * (.42f * height);
                brush.Line(previous, shard, .15f, "#b6eeff", strength);
            }
        }
    }

    /// <summary>云身在同一个阵位翻动，靠下一拍的亮边与落点预警告知放电。</summary>
    private sealed class CloudShape : SpellShape
    {
        /// <summary>用云下的覆盖范围描述这朵云占用的阵位。</summary>
        /// <param name="frame">当前云的位置与尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, CloudRadius);

        /// <summary>云团聚起时先在地面投下影子。</summary>
        /// <param name="frame">初次起势的画面。</param>
        /// <param name="brush">世界像素画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, 0f);

        /// <summary>每道落雷蓄势时抬亮云底，最后一闪后云团收散。</summary>
        /// <param name="frame">同一朵雷云的活动时间。</param>
        /// <param name="brush">世界像素画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            float cycle = Mathf.Repeat(frame.Age, CloudInterval);
            float charge = cycle < LightningSkills.Basic.Windup
                ? cycle / LightningSkills.Basic.Windup
                : 1f - Mathf.InverseLerp(LightningSkills.Basic.Windup, LightningSkills.Basic.Windup + .12f, cycle);
            Paint(frame, brush, 1f - Mathf.InverseLerp(.92f, 1f, frame.Progress), charge);
        }

        /// <summary>横向厚云层的暗缘在下，短促的淡紫高光沿云口亮起。</summary>
        /// <param name="frame">雷云的阵位、时间及尺寸。</param>
        /// <param name="brush">世界像素画笔。</param>
        /// <param name="strength">云团聚散的程度。</param>
        /// <param name="charge">与本拍落雷对应的蓄势亮度。</param>
        private static void Paint(in SpellFrame frame, ISpellBrush brush, float strength, float charge)
        {
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            float width = scale * Mathf.Lerp(.58f, 1f, strength);
            Vector3 baseOfCloud = frame.Position + Vector3.forward * (CloudHeight * frame.Size.z);
            brush.Disc(frame.Position, new Vector2(2.95f, 1.28f) * width, "#252c40", strength * .37f);
            for (int i = -2; i <= 2; i++)
            {
                float wave = Mathf.Sin(frame.Age * 2.7f + i * 1.4f + frame.Seed);
                float span = 1.28f - Mathf.Abs(i) * .18f;
                Vector3 lump = baseOfCloud + new Vector3(i * 1.02f * width, -.5f * width,
                    (.23f + wave * .14f) * width);
                brush.Disc(lump, new Vector2(span + .16f, .72f) * width, "#29273e", strength);
                brush.Disc(lump + Vector3.forward * (.53f * width), new Vector2(span, .67f) * width,
                    i % 2 == 0 ? "#625e82" : "#494669", strength);
                if (charge > .12f && i % 2 == 0)
                    brush.Line(lump + new Vector3(-.36f, -.06f) * width, lump + new Vector3(.43f, .12f) * width,
                        .19f * width, "#c0acfa", strength * charge);
            }
        }
    }
}
