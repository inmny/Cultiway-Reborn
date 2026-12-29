using System;
using System.Collections.Generic;
using Cultiway.Content.WeaponControl;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using PixelFx.Cultiway;

namespace Cultiway.Content.Skills;

/// <summary>完整计算结束后一起交给各个显示方式的身体、持物与形体。</summary>
public sealed partial class ActionSimulation
{
    /// <summary>没有接管身体时共用空资料，发布后所有姿态资料均只读。</summary>
    private static readonly IReadOnlyDictionary<long, PresentedBody> noBodies = new Dictionary<long, PresentedBody>();

    /// <summary>最后完成的一轮身体与持物画面，推进过程不会修改其中的集合。</summary>
    private static PresentedFrame presentation;

    /// <summary>换世界时变化，旧轮次不得继续发布或覆盖新世界画面。</summary>
    private static long worldGeneration;

    /// <summary>从同一轮完成状态收集画面，不在各个绘制回调分别采集。</summary>
    /// <param name="time">本轮已经完整推进的世界时间。</param>
    private void PublishPresentation(double time)
    {
        Dictionary<long, PresentedBody> bodies = null;
        HashSet<long> releasedWeapons = null;
        weaponSpellBrush?.Begin((float)time);
        foreach (RunningCast running in casts)
        {
            if (running.Cast.Plan.UsesHeldWeapon) (releasedWeapons ??= new()).Add(running.SourceId);
            if (running.BodyControlled)
            {
                PublishActorAction(running);
                PaintWeaponSpellDecorations(running, time);
                (bodies ??= new())[running.SourceId] = new PresentedBody(running.Cast.BodyPose.Value,
                    running.Cast.Plan.Body.ControlsStance, running.Body.Weapon != null,
                    running.Body.Organ?.DrivesBody == true);
            }
        }
        weaponSpellBrush?.Publish();

        // 两处发布都在主线程连续完成，中间不让出、不调用游戏或其他订阅者。
        FormVisualInstance[] scene = visuals.ToArray();
        FormVisualScene.Publish(ProviderId, scene, PixelFxPresentation.Publish(time, terrain, scene));
        presentation = new PresentedFrame(bodies, terrain, releasedWeapons);
        PublishBodySurfaces(time);
        PublishContactDebug();
    }

    /// <summary>只由已经确认的真实身体接触登记局部表面变化。</summary>
    /// <param name="running">当前实际身体的持有者。</param><param name="point">实际接触点。</param>
    private static void ConfirmBodyFeedback(RunningCast running, UnityEngine.Vector3 point)
    {
        if (running.BodyControlled && running.Cast.BodyPose is BodyPose pose)
            running.Body.ConfirmSurfaceContact(in pose, point, running.Cast.Age);
    }

    /// <summary>按施放编号读取本次推进确认的根部位行程。只在游戏线程收集，不复制轨迹或持有执行对象。</summary>
    internal static void VisitTravel<T>(Dictionary<long,T> requested, Action<T,Vector2,Vector2> sample)
    {
        foreach (var running in casts)
            if (requested.TryGetValue(running.Id,out var entry) &&
                running.Cast.TryGetRootTravel(0, out var from, out var to) &&
                (to-from).sqrMagnitude > .0001f)
                sample(entry,to,from);
    }

    /// <summary>读取已经确认的整次战技位置。</summary>
    /// <param name="actor">人物编号。</param><param name="pose">已确认的姿态。</param>
    public static bool TryGetBodyPose(long actor, out BodyPose pose)
    {
        bool found = presentation.Bodies.TryGetValue(actor, out PresentedBody body);
        pose = body.Pose;
        return found;
    }

    /// <summary>只在战技负责人物站位时，向世界物体查询提供已确认的站位。</summary>
    /// <param name="actor">人物编号。</param><param name="pose">已确认的姿态。</param>
    internal static bool TryGetStancePose(long actor, out BodyPose pose)
    {
        bool found = presentation.Bodies.TryGetValue(actor, out PresentedBody body);
        pose = body.Pose;
        return found && body.ControlsStance;
    }

    /// <summary>原版平面绘制使用已发布的同轮脚下地表。</summary>
    /// <param name="foot">人物的脚点。</param>
    internal static float NativeBodyGround(Vector3 foot) => presentation.Terrain?.Sample(foot.x, foot.y) ?? 0f;

    /// <summary>被固定的人物是否需要保留自然器官带动的主体。</summary>
    /// <param name="actor">人物编号。</param>
    private static bool DrivesNativeBody(long actor) => presentation.Bodies.TryGetValue(actor, out PresentedBody body) &&
        (body.Pose.Joint != null || body.OrganDrivesBody);

    /// <summary>原版与第一人称的静态持物随整份画面切换，受理但尚未发布时仍显示原持物。</summary>
    /// <param name="actor">当前真实人物。</param>
    public static bool IsWeaponBorrowed(Actor actor) => actor?.data != null &&
        (WeaponControlFlight.IsBorrowed(actor) || presentation.ReleasedWeapons?.Contains(actor.data.id) == true ||
         presentation.Bodies.TryGetValue(actor.data.id, out PresentedBody body) && body.Weapon);

    /// <summary>身体收势与器物归还各有时点，同一件装备在离手时不能再借一次。</summary>
    private static bool HasReleasedWeapon(long source)
    {
        foreach (RunningCast running in casts)
            if (running.SourceId == source && running.Cast.Plan.UsesHeldWeapon && !running.Cast.Finished)
                return true;
        return false;
    }

    /// <summary>实际借用控制在受理时取得，供玩法检查，不作为绘制状态使用。</summary>
    /// <param name="actor">实际人物。</param>
    public static bool HasWeaponControl(Actor actor)
    {
        if (actor?.data == null) return false;
        if (WeaponControlFlight.IsBorrowed(actor)) return true;
        if (ConstructedActorImpulse.TryBody(actor.data.id, out var body) &&
            Array.Exists(body.Basis.Parts, part => part.Attachment == "item")) return true;
        foreach (RunningCast running in casts)
            if (running.SourceId == actor.data.id && !running.Cast.Finished &&
                (running.Cast.Plan.UsesHeldWeapon || running.BodyControlled && running.Body?.Weapon != null))
                return true;
        return false;
    }

    /// <summary>同一轮完成的身体与持物资料，不保存人物或借用器物对象。</summary>
    private readonly struct PresentedFrame
    {
        private readonly IReadOnlyDictionary<long, PresentedBody> bodies;
        /// <summary>该轮人物位置和持物。</summary>
        internal IReadOnlyDictionary<long, PresentedBody> Bodies => bodies ?? noBodies;

        /// <summary>与本轮身体同刻的不可变地表，用于原版投影。</summary>
        internal readonly AbilityHeightField Terrain;

        internal readonly HashSet<long> ReleasedWeapons;

        /// <summary>接收已完成资料，后续不再修改集合。</summary>
        /// <param name="bodies">共同身体。</param>
        /// <param name="terrain">同轮绝对高度地表，空值为原版平地。</param>
        /// <param name="releasedWeapons">本轮仍借用装备的人物。</param>
        internal PresentedFrame(Dictionary<long, PresentedBody> bodies, AbilityHeightField terrain, HashSet<long> releasedWeapons)
        {
            this.bodies = bodies;
            Terrain = terrain;
            ReleasedWeapons = releasedWeapons;
        }
    }

    /// <summary>一名人物本轮只有一份已经确认的战技资料。</summary>
    /// <param name="pose">战技处理后的实际位置。</param><param name="controlsStance">是否负责站位。</param>
    /// <param name="weapon">是否借用当前装备。</param><param name="organDrivesBody">器官是否带动人物主体。</param>
    private readonly struct PresentedBody(BodyPose pose, bool controlsStance, bool weapon, bool organDrivesBody)
    {
        internal readonly BodyPose Pose = pose;
        internal readonly bool ControlsStance = controlsStance;
        internal readonly bool Weapon = weapon;
        internal readonly bool OrganDrivesBody = organDrivesBody;
    }
}
