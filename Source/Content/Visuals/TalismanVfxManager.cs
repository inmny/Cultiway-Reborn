using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Visuals;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>纸符和卷轴共用真实的准备、释放及中断时钟。</summary>
internal static partial class TalismanVfxManager
{
    /// <summary>蓄势末段用于举纸，按法术自己的实际时点截取。</summary>
    internal const float PreparationWindow = .22f;
    private const float WithdrawalTime = .17f;
    private static readonly List<Activation> activations = new();
    private static readonly List<PixelDraw> pixels = new();

    /// <summary>读取本次载体的配色、封存功力和画面种子，后续可独立于已消耗的物品播放。</summary>
    internal static Activation Capture(Entity item, Entity skillContainer, bool scroll, float powerLevel)
    {
        SkillContainer skill = skillContainer.GetComponent<SkillContainer>();
        Color accent = skill.ColorPalette.GetColor(0, SkillVfxColor.GetElementColor(skill.Asset.Element));
        return new Activation(skill.SkillEntityAssetID, item.Id, scroll, accent,
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 11f, powerLevel)));
    }

    /// <summary>通用施法序列从实际首发进入同一出手画面。</summary>
    internal static void QueueActivation(BaseSimObject caster, Entity item, Entity skillContainer,
        Vector3 direction, float powerLevel, bool scroll) =>
        Capture(item, skillContainer, scroll, powerLevel).Release(caster, direction);

    /// <summary>原版和空间视角共读同一份纸面和余势。</summary>
    internal static void Append(List<SpatialVisualMeshInstance> output, PixelWorldCanvas ground)
    {
        double now = World.world.getCurWorldTime();
        pixels.Clear();
        for (int i = activations.Count - 1; i >= 0; i--)
        {
            if (activations[i].Draw(now, pixels, ground)) continue;
            activations[i].Listed = false;
            activations.RemoveAt(i);
        }
        PixelFxMeshView.Append(pixels, null, output);
    }

    /// <summary>切换世界时回收所有尚未结束的纸面。</summary>
    internal static void ClearWorldState()
    {
        activations.Clear();
        papers.Clear();
    }

    /// <summary>一次纸张启用的姿势和阶段，实发以后只持有已冻结的世界坐标。</summary>
    internal sealed class Activation(string skill, int seed, bool scroll, Color accent, float power)
    {
        private readonly PixelImage[] frames = Paper(skill, scroll);
        internal bool Listed;
        internal Vector3 Position { get; private set; }
        internal float Scale => 1f + 2f * power;
        private Vector3 direction, hand;
        private float size, preparation;
        private double changedAt;
        private Phase phase;

        /// <summary>在法术实际蓄势的末段升起纸张。</summary>
        internal bool Prepare(BaseSimObject caster, Vector3 forward, float progress)
        {
            if (phase == Phase.Released) return false;
            preparation = Mathf.Clamp01(progress);
            Locate(caster, forward, preparation);
            bool beginning = phase != Phase.Preparing;
            phase = Phase.Preparing;
            Show();
            return beginning;
        }

        /// <summary>等首拍被受理后才将纸张化为离手余势。</summary>
        internal void Release(BaseSimObject caster, Vector3 forward)
        {
            if (phase == Phase.Released || caster == null || caster.isRekt()) return;
            Locate(caster, forward, 1f);
            phase = Phase.Released;
            changedAt = World.world.getCurWorldTime();
            Show();
            PixelFxPresentation.TalismanEvent(skill, seed, caster, Position, direction, accent);
        }

        /// <summary>未释放的纸面缩回原来举纸的位置，可在后续真实准备时重新起势。</summary>
        internal bool Withdraw()
        {
            if (phase != Phase.Preparing) return false;
            phase = Phase.Withdrawing;
            changedAt = World.world.getCurWorldTime();
            return true;
        }

        private void Show()
        {
            if (Listed) return;
            Listed = true;
            activations.Add(this);
        }

        private void Locate(BaseSimObject caster, Vector3 forward, float progress)
        {
            float height = caster.isActor() ? SpatialActorPose.Height(caster.a) : .9f;
            // 巨兽和极小体型也以普通人形的纸张尺寸为参照。
            size = Mathf.Clamp(height, .85f, 1.35f) * Scale;
            direction = (Vector2)forward;
            if (direction.sqrMagnitude < .0001f) direction = caster.isActor() && caster.a.flip ? Vector3.left : Vector3.right;
            direction.Normalize();
            hand = caster.isActor() ? SpatialActorPose.Hand(caster.a, direction, height * .48f) : caster.GetSimPos();
            Raise(height, progress);
        }

        private void Raise(float height, float progress)
        {
            float lift = PixelMotion.EaseOut(progress);
            float elevation = size * (scroll ? .24f : .43f);
            Vector3 clearOfFace = Vector3.right * (.38f * (1f - Mathf.Abs(direction.x)) * height);
            Position = hand + (direction * (size * .23f) + Vector3.forward * elevation + clearOfFace) * lift;
        }

        /// <summary>本地施术只交给当前窗口的画层，释放时点由首份真实出手决定。</summary>
        internal void Sample(Vector3 foot, float progress, bool released, double now, List<PixelDraw> output, PixelWorldCanvas ground)
        {
            if (phase != Phase.Released)
            {
                preparation = Mathf.Clamp01(progress);
                size = Scale;
                direction = Vector3.right;
                hand = foot + new Vector3(.32f, 0, .48f);
                Raise(1f, released ? 1f : preparation);
                phase = released ? Phase.Released : Phase.Preparing;
                if (released) changedAt = now;
            }
            Draw(now, output, ground);
        }

        internal void Reset() => phase = Phase.Hidden;
        private List<PixelDraw> destination;
        /// <summary>本拍纸张的地面画层，和纸面使用同一场地。</summary>
        private PixelWorldCanvas shade;

        internal bool Draw(double now, List<PixelDraw> output, PixelWorldCanvas ground)
        {
            destination = output;
            shade = ground;
            float age = (float)(now - changedAt);
            switch (phase)
            {
                case Phase.Preparing:
                    DrawPaper(Position, Mathf.Lerp(.59f, .97f, PixelMotion.EaseOut(preparation)),
                        scroll ? preparation * .66f : preparation, 0f, 1f);
                    return true;
                case Phase.Withdrawing:
                    if (age >= WithdrawalTime) return false;
                    float returning = PixelMotion.EaseOut(age / WithdrawalTime);
                    DrawPaper(Vector3.Lerp(Position, hand, returning),
                        Mathf.Lerp(Mathf.Lerp(.59f, .97f, PixelMotion.EaseOut(preparation)), .13f, returning),
                        preparation * (scroll ? .66f : 1f) * (1f - returning), 0f, 1f - returning * .76f);
                    return true;
                case Phase.Released:
                    float life = Mathf.Lerp(.34f, .52f, power);
                    if (age >= life) return false;
                    DrawRelease(age, life);
                    return true;
                default:
                    return false;
            }
        }

        private void DrawPaper(Vector3 point, float scale, float opening, float burn, float alpha)
        {
            if (scroll)
            {
                int frame = Mathf.RoundToInt(Mathf.Clamp01(opening) * (ScrollFrames.Length - 1));
                var paper = frames[frame];
                float width = size * scale * paper.Width / ScrollFrames[ScrollFrames.Length - 1].Width;
                shade.Shadow(point, width * .51f, size * scale * .12f, alpha);
                AddImage(paper, point, width, size * scale * .45f, Color.white, alpha);
            }
            else
            {
                int frame = Mathf.RoundToInt(Mathf.Clamp01(burn) * (SealFrames.Length - 1));
                shade.Shadow(point, size * scale * .265f, size * scale * .12f, alpha * (1f - burn));
                AddImage(frames[frame], point, size * scale * .53f, size * scale, Color.white, alpha);
                float rise = Mathf.Clamp01(opening);
                if (burn == 0f && rise > .08f)
                    AddImage(SealLight, point + Vector3.forward * size * scale * (.44f * rise - .31f),
                        size * scale * .27f, size * scale * .14f, accent, alpha * (.25f + rise * .5f), light: true);
            }
        }

        private void DrawRelease(float age, float life)
        {
            float t = age / life;
            float snap = PixelMotion.EaseOut(age / .09f);
            Vector3 point = Position + (direction * .29f + Vector3.forward * .08f) * (size * snap);
            if (scroll)
            {
                float open = Mathf.Lerp(.67f, 1f, snap);
                float fade = 1f - Mathf.InverseLerp(.12f, .31f, age);
                if (fade > 0f) DrawPaper(point, Mathf.Lerp(.98f, 1f, snap), open, 0f, fade);
                DrawWriting(point, t);
            }
            else
            {
                float burn = Mathf.InverseLerp(.023f, life * .70f, age);
                if (burn < 1f) DrawPaper(point, 1f, 1f, burn, 1f);
            }

            float flash = 1f - Mathf.InverseLerp(.018f, .105f, age);
            if (flash > 0f)
            {
                float width = size * (scroll ? .79f : .54f);
                AddImage(ReleaseFlash, point, width * (.72f + .28f * snap), size * (scroll ? .46f : .83f),
                    Color.Lerp(accent, new Color(1f, .90f, .58f), .5f), flash * .88f, light: true);
            }
            DrawShreds(age, life);
        }

        private void DrawWriting(Vector3 point, float time)
        {
            int count = 2 + Mathf.RoundToInt(power * 3f);
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Clamp01((time - i * .045f) / .82f);
                if (t <= 0f || t >= 1f) continue;
                float spread = (i - (count - 1) * .5f) * .11f;
                Vector3 ribbon = point + direction * size * (.12f + .67f * t) +
                    (Vector3.right * spread + Vector3.forward * (.17f + spread * .55f)) * size;
                AddImage(Writing, ribbon, size * (.44f - t * .22f), size * (.115f - t * .052f),
                    Color.Lerp(accent, new Color(.92f, 1f, .93f), .65f), (1f - t) * .96f);
            }
        }

        private void DrawShreds(float age, float life)
        {
            Vector3 side = Vector3.Cross(Vector3.forward, direction);
            int count = 7 + Mathf.RoundToInt(power * 13f);
            float bright = Mathf.Lerp(.52f, .92f, power);
            Color hot = scroll ? Color.Lerp(accent, new Color(.94f, 1f, .92f), .58f) :
                Color.Lerp(new Color(1f, .54f, .16f), accent, .25f);
            for (int i = 0; i < count; i++)
            {
                float a = PixelMotion.Noise(seed, i * 3), b = PixelMotion.Noise(seed, i * 3 + 1);
                float c = PixelMotion.Noise(seed, i * 3 + 2);
                float t = (age - a * .09f) / (life * (.55f + b * .40f));
                if (t < 0f || t >= 1f) continue;
                float fan = (a - .5f) * (scroll ? .86f : .65f);
                Vector3 point = Position + size * (direction * (.10f + (.29f + b * .70f) * t) +
                    side * (fan * (.35f + t)) + Vector3.forward * ((c - .5f) * (scroll ? .27f : .71f) + t * (.65f - t)));
                float width = size * (.045f + c * .085f) * (1f - t * .60f);
                AddImage(Shred, point, width, width * (scroll ? .51f : .82f),
                    Color.Lerp(hot, new Color(.44f, .21f, .20f), t * .62f), (1f - t) * bright);
            }
        }

        private void AddImage(PixelImage art, Vector3 center, float width, float height, Color tint, float alpha,
            bool light = false)
        {
            Color32 color = tint;
            destination.Add(new PixelDraw(art, PixelFxMeshView.Shared(center), PixelFxMeshView.Shared(Vector3.right * width),
                PixelFxMeshView.Shared(Vector3.forward * height), PixelPlacement.Billboard,
                new Rgba32(color.r, color.g, color.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f)),
                light, relativeHeight: true));
        }
    }

    private enum Phase { Hidden, Preparing, Released, Withdrawing }
}
