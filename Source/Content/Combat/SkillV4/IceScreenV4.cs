using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>冰屏的四代配方、落点规则和随挡面移动的画法。</summary>
internal static class IceScreenV4
{
    /// <summary>一段定点冰屏，起冰完成后独立承受来袭，挡击后可以接其他效果。</summary>
    internal static SpellRecipe Recipe { get; } = new(new ScreenShape())
    {
        Origin = GroundSlot,
        Trajectory = SpellTrajectories.Still,
        Windup = IceScreenCast.Rise,
        Duration = IceScreenCast.Lifetime - IceScreenCast.Rise,
        PublicDecorations = [SpellV4Decorations.Ice],
        Contact = new ContactRule(SpellEventKind.None, SpellEventKind.None, barrier: IceScreenCast.Capacity),
    };

    /// <summary>基础冰屏从点选格的地表升起。</summary>
    /// <param name="aim">整次施放的瞄准资料。</param>
    /// <param name="slot">四代为这一段排出的阵位。</param>
    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => new(slot.x, slot.y, 0f);

    /// <summary>从实际朝向和尺寸得到矩形挡面，原画法按相同坐标绘制。</summary>
    private sealed class ScreenShape : SpellShape, ISpellShadowArt, IWorldSpellPlacement
    {
        /// <summary>直接施放核对距离，所有阵位都检查挡面覆盖的干地和任务许可。</summary>
        /// <param name="cast">本次施放的来源和任务范围。</param>
        /// <param name="step">四代为这一段排出的阵位。</param>
        /// <param name="volume">这一段实际挡面的边界。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var scope = cast.Order.WorldScope;
            if (scope?.IsValid() == false) return false;
            if (!step.IsFollowUp)
            {
                Actor caster = cast.Caster;
                if (caster == null || !IceScreenCast.InRange((Vector2)step.Aim - caster.current_position)) return false;
            }
            return IceScreenCast.CanPlaceSurface(volume.Centre, volume.Forward, volume.Half.x, volume.Half.y,
                scope, cast.WorldAbility);
        }

        /// <summary>挡面从脚点向上延伸。</summary>
        /// <param name="frame">这一段当前的位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            var half = Vector3.Scale(new Vector3(IceScreenCast.HalfLength, IceScreenCast.HalfDepth,
                IceScreenCast.Height * .5f), frame.Size);
            return new SpellVolume(frame.Position + Vector3.forward * half.z, half, frame.Forward, false);
        }

        /// <summary>尚未生效时先画从地表凝起的冰片。</summary>
        /// <param name="frame">这一段当前的起冰时点和姿态。</param>
        /// <param name="brush">四代画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Paint(world, frame, frame.Progress * IceScreenCast.Rise);
        }

        /// <summary>成屏后画同一段冰面，跟随四代给出的轨迹。</summary>
        /// <param name="frame">这一段当前的位置、朝向和尺寸。</param>
        /// <param name="brush">四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Paint(world, frame, frame.Age + IceScreenCast.Rise);
        }

        /// <summary>实际拦截时起裂，自然到期时融散，耗尽时从最后一处挡点碎开。</summary>
        /// <param name="frame">收到事件的挡面姿态。</param>
        /// <param name="result">四代已确认的事件。</param>
        /// <param name="brush">管理这一段画面的四代画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Intercepted or SpellEventKind.Expired)) return;

            double now = world.PictureTime;
            ScreenArt art = world.FindArt<ScreenArt>(frame.Seed) ?? GetArt(world, frame.Seed);
            art.Fit(frame, frame.Age + IceScreenCast.Rise);
            Vector3? hit = result.Kind == SpellEventKind.Intercepted ? art.Strike(result.Point, now) : null;
            art.WaitForDraw();
            world.KeepArt(frame.Seed, IceScreenCast.Tail, _ => art.WithdrawIfEnded(now, hit));
        }

        /// <summary>让同一段的原画法沿用起冰时钟和最新姿态。</summary>
        /// <param name="world">管理这一段画面的四代画笔。</param>
        /// <param name="frame">这一段当前的姿态。</param>
        /// <param name="age">从开始起冰经过的秒数。</param>
        private static void Paint(WorldSpellBrush world, in SpellFrame frame, float age) =>
            GetArt(world, frame.Seed).Fit(frame, age);

        /// <summary>为每段冰屏保留一份独立画面。</summary>
        /// <param name="world">管理画面的四代画笔。</param>
        /// <param name="seed">这一段的独立编号。</param>
        private static ScreenArt GetArt(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, _ => new ScreenArt(seed, world));
    }

    /// <summary>沿用原屏的像素片，在发布时把原画法的局部坐标放到实际挡面上。</summary>
    private sealed class ScreenArt : EffectInstance, IDisposable
    {
        /// <summary>在固定朝向下绘制原始尺寸的冰片和裂缝。</summary>
        private readonly IceScreenDrawing drawing;

        /// <summary>原画法采用的实际姿态和起冰进度。</summary>
        private SpellFrame pose;
        private float age;

        /// <summary>收到挡击后一帧内仍会绘制的挡面继续在场。</summary>
        private bool drawn;

        /// <summary>按共同世界时钟播放原冰屏。</summary>
        /// <param name="seed">这一段画面的细节种子。</param>
        internal ScreenArt(int seed, WorldSpellBrush world)
        {
            drawing = new IceScreenDrawing(Vector2.zero, Vector2.up, world.PictureTime, seed, default,
                Vector2.left);
            if (world.Cast?.Local == null) PixelFxPresentation.Play(this);
        }

        /// <summary>保存这一段实际绘制的姿态。</summary>
        /// <param name="frame">已推进的挡面姿态。</param>
        /// <param name="age">用原画法单位表示的起冰进度。</param>
        internal void Fit(in SpellFrame frame, float age)
        {
            pose = frame;
            this.age = age;
            drawn = true;
        }

        /// <summary>将裂纹留在受力的冰片上，冰片移走时裂纹随之移动。</summary>
        /// <param name="point">四代确认的挡击点。</param>
        /// <param name="now">收到挡击的世界秒数。</param>
        internal Vector3 Strike(Vector3 point, double now)
        {
            Vector3 delta = point - pose.Position;
            var local = new Vector3(
                Mathf.Clamp(-Vector2.Dot(delta, pose.Side) / pose.Size.x, -IceScreenCast.HalfLength,
                    IceScreenCast.HalfLength),
                Mathf.Clamp(Vector2.Dot(delta, pose.Forward) / pose.Size.y, -IceScreenCast.HalfDepth,
                    IceScreenCast.HalfDepth),
                Mathf.Clamp(delta.z / pose.Size.z, 0f, IceScreenCast.Height));
            drawing.Strike(local, now);
            return local;
        }

        /// <summary>等待本帧绘制确认挡面是否还有余力。</summary>
        internal void WaitForDraw() => drawn = false;

        /// <summary>仅当执行器本帧已停止绘制这一段时开始退场。</summary>
        /// <param name="time">挡面结束时的世界秒数。</param>
        /// <param name="hit">导致耗尽的局部触点，自然到期时为空。</param>
        internal void WithdrawIfEnded(double time, Vector3? hit)
        {
            if (!drawn) drawing.Withdraw(time, hit);
        }

        /// <summary>跟随共同像素特效时钟。</summary>
        /// <param name="time">当前世界秒数。</param>
        public override void Update(double time) => drawing.Update(time);

        /// <summary>检查原冰屏的余势是否结束。</summary>
        public override bool Completed => drawing.Completed;

        /// <summary>把每片原冰和裂纹摆到这一段的实际位置。</summary>
        /// <param name="output">共同像素画层的绘制资料。</param>
        public override void Draw(List<PixelDraw> output)
        {
            int first = output.Count;
            drawing.DrawAtAge(output, age);
            var foot = new Point(pose.Position.x, pose.Position.y, pose.Position.z);
            for (int index = first; index < output.Count; index++)
            {
                PixelDraw piece = output[index];
                output[index] = new PixelDraw(piece.Image, foot + Offset(piece.Position), Offset(piece.Right),
                    Offset(piece.Up), piece.Placement, piece.Tint, piece.Light, piece.RelativeHeight);
            }
        }

        /// <summary>把原画法的三个方向按当前挡面缩放并转向。</summary>
        /// <param name="local">原画法使用的位置差或绘制方向。</param>
        private Point Offset(Point local)
        {
            Vector2 flat = -pose.Side * (local.X * pose.Size.x) + pose.Forward * (local.Y * pose.Size.y);
            return new Point(flat.x, flat.y, local.Z * pose.Size.z);
        }

        /// <summary>施放回收时一起结束画面。</summary>
        public override void Dispose() => drawing.Dispose();
    }
}
