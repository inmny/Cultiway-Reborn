using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿点选方向推出一截低位暖光，只在首次触及受伤友方时恢复生命。</summary>
/// <param name="order">正式入口交付的作用倍率、阵营和地块许可。</param>
/// <param name="appearance">本阵位的巨相大小和长成时间。</param>
/// <param name="assignedReceiver">选人配方指定的伤员，普通点选留空。</param>
internal sealed partial class DawnLineCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    Actor assignedReceiver = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DawnLine", "element_root/pos",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Point)
    {
        Role = BasicSpellRole.Support,
        Pattern = new("#ffe49c")
        {
            Release = Windup, Sequential = true, Power = true,
            TransferReach = Range, CanTransfer = CanSelectReceiver,
            VisualScale = true, VisualGrowth = true,
            Create = (_, aim, _, look, _) => new DawnLineCast(aim, look, aim.Object as Actor),
            Results = [SpellResultKind.Healed]
        },
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.dawn_line";

    /// <summary>一次受理的灵力、脚下到最远光沿的距离和基础生命恢复量。</summary>
    internal const float Cost = 4f, Range = 4.8f, BaseHeal = 8f;

    /// <summary>光沿离脚点的起步距离、横轴半长、圆角和前进速度。</summary>
    internal const float StartReach = .27f, HalfSpan = .23f, Rim = .12f, Speed = 17f;

    /// <summary>生发前的收身、人物回正、双片展开和空收的世界秒数。</summary>
    internal const float Windup = .12f, Recovery = .16f, HealFade = .32f, EmptyFade = .18f;

    /// <summary>巨相实收后的金片有更长的翻折和消散时间。</summary>
    internal const float CrownFade = .96f;

    /// <summary>选人配方认准原人物；普通点选沿线寻找首名伤员。</summary>
    private readonly Actor receiver = assignedReceiver;
    private readonly ActorData receiverIdentity = assignedReceiver?.data;

    /// <summary>是否使用有独立折面构造的画法。</summary>
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>点选位置和当前朝向，生发后锁住方向与低位出光中心。</summary>
    private Vector2 aim, forward;
    private Vector3 origin, stop;
    private Kingdom kingdom;

    /// <summary>这一拍实际抵达的光沿中心、阶段时点和治疗回读。</summary>
    private float reach, time, releasedAt = -1f, stoppedAt = -1f, restored;
    private bool blocked;

    /// <summary>本次施放的原像素画法。</summary>
    private DawnLineDrawing drawing;

    /// <summary>结算后的余光可自行在原触点消退。</summary>
    protected override bool SurvivesSource => stoppedAt >= 0f;

    /// <summary>供基础法术表按点选方式建立一次施放。</summary>
    /// <param name="order">已受理的瞄准和作用请求。</param>
    internal static DawnLineCast Create(ActiveAbilityTarget order) => new(order);

    /// <summary>从真实脚位起势，画出短暂收拢的金面。</summary>
    /// <param name="input">正式施放入口解析出的点选位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = Source.flip ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        ReadStance();
        drawing = Own(new DawnLineDrawing(Root, IsGrand));
        Note("曙线蓄光", EffectEventKind.Preparing, Along(StartReach), 0f);
        Draw();
    }

    /// <summary>先收身，再逐帧扫过实际路段，最后按首个结果收光。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previousTime = time;
        time = elapsed;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (releasedAt < 0f)
            {
                ReadStance();
                if (time >= Windup)
                {
                    releasedAt = time;
                    Note("曙线生发", EffectEventKind.Released, origin, time);
                    Sweep(StartReach, time, 1f);
                }
            }
            else
            {
                float endAt = releasedAt + (Range - Rim - StartReach) / Speed;
                float end = Mathf.Min(time, endAt);
                float nextReach = Mathf.Min(Range - Rim, StartReach + (end - releasedAt) * Speed);
                Sweep(nextReach, end, Mathf.InverseLerp(previousTime, time, end));
                if (stoppedAt < 0f && time >= endAt)
                    Stop(Along(Range), end, "曙线落空", EffectEventKind.Recovering);
            }
        }

        float fade = restored > 0f ? (IsGrand ? CrownFade : HealFade) : EmptyFade;
        if (stoppedAt >= 0f && time - stoppedAt >= fade)
        {
            Note("曙线收尽", EffectEventKind.Completed, stop, time);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>以人物实际脚位和体高取低位出光点，地图方向来自点选。</summary>
    private void ReadStance()
    {
        Vector3 foot = SpatialActorPose.Foot(Source);
        if (receiver != null && receiver.data == receiverIdentity && receiver.isAlive())
            aim = receiver.current_position;
        Vector2 offset = aim - (Vector2)foot;
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
        origin = LightOrigin(Source);
    }

    /// <summary>取真实脚点上方的低位出光位置。</summary>
    /// <param name="actor">施术者。</param>
    internal static Vector3 LightOrigin(Actor actor) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .32f, .23f, .45f);

    /// <summary>沿出光方向从原脚位量取光沿坐标。</summary>
    /// <param name="distance">脚位到光沿中心的距离。</param>
    private Vector3 Along(float distance) => origin + (Vector3)forward * distance;

    /// <summary>让整张人物贴图短促收身、向前送光并回正。</summary>
    /// <param name="actor">原版当前绘制的人物。</param>
    /// <param name="renderer">人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive &&
            PaintBody(actor, renderer, forward, time / Windup, releasedAt < 0f ? -1f : time - releasedAt);
    }

    /// <summary>按真实朝向给整身贴图画收身、送光和回正。</summary>
    /// <param name="actor">显示的人物。</param>
    /// <param name="renderer">整身贴图。</param>
    /// <param name="direction">本束光的出手方向。</param>
    /// <param name="gather">蓄光的完成比例。</param>
    /// <param name="flight">生发后经过的世界秒数，蓄光时为负。</param>
    internal static bool PaintBody(Actor actor, SpriteRenderer renderer, Vector2 direction, float gather, float flight)
    {
        if (renderer.sprite == null || flight >= Recovery) return false;
        float lean = flight < 0f ? -.10f * Mathf.SmoothStep(0f, 1f, gather)
            : .21f * (1f - PixelMotion.EaseOut(flight / Recovery));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        bool right = Mathf.Abs(direction.x) > .01f ? direction.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)direction * lean,
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>将旧入口的实际光沿和收势结果交给共用画法。</summary>
    private void Draw()
    {
        if (releasedAt < 0f)
        {
            drawing.Prepare(Along(StartReach), forward, time / Windup, Vector3.one);
            return;
        }

        float flight = time - releasedAt;
        float extent = IsGrand ? appearance.At(flight, appearance.Seconds) : 0f;
        drawing.Flight(Along(reach), forward, reach, flight, Vector3.one, extent,
            impact: stoppedAt >= 0f ? stop : null, age: stoppedAt >= 0f ? time - stoppedAt : 0f,
            healed: restored > 0f, blocked: blocked);
    }

    /// <summary>冻结最后位置和作用时点，后续只推进余光。</summary>
    /// <param name="point">光沿最后接触或抵达的位置。</param>
    /// <param name="at">本次施放的实际停止时点。</param>
    /// <param name="phase">导出时使用的阶段名。</param>
    /// <param name="kind">实际停止的原因。</param>
    /// <param name="target">触到的人物编号，没有时为零。</param>
    private void Stop(Vector3 point, float at, string phase, EffectEventKind kind, long target = 0)
    {
        stop = point;
        stoppedAt = at;
        blocked = kind == EffectEventKind.Clash;
        Note(phase, kind, point, at, target);
    }

    /// <summary>在当前世界内记录自然收势前发生的中止。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Note("曙线中止", EffectEventKind.Interrupted,
                stoppedAt >= 0f ? stop : Along(releasedAt >= 0f ? reach + Rim : StartReach), time);
    }

    /// <summary>向实录提交真实的出手、触点或世界结果。</summary>
    /// <param name="phase">要记录的动作名称。</param><param name="kind">事件类别。</param>
    /// <param name="point">包含实际高度的地图位置。</param><param name="at">从施放开始量取的时点。</param>
    /// <param name="target">实际受术者的编号。</param><param name="amount">恢复事件的实际入账量。</param>
    private void Note(string phase, EffectEventKind kind, Vector3 point, float at, long target = 0, float amount = 0f) =>
        Report(phase, point, at, forward, target, kind: kind, strength: amount, height: point.z);
}
