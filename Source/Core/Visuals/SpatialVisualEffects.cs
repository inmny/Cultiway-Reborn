using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Core.Visuals;

/// <summary>不同材料共用空间粒子的时间和运动资料。</summary>
internal enum SpatialParticleMaterial : byte
{
    /// <summary>稀疏灵光。</summary>
    Energy,
    /// <summary>生长和恢复时的叶片。</summary>
    Leaf,
    /// <summary>兵器、屏障和地面变化抛出的实体碎屑。</summary>
    Fragment,
    /// <summary>随真实积水变动的小水珠。</summary>
    Water,
}

/// <summary>只保存已发生作用的短暂表现，按世界时间在两个视角中生成同一份粒子和连接。</summary>
internal static class SpatialVisualEffects
{
    /// <summary>短时装饰的存储上限；满时省略装饰，不影响任何玩法实体。</summary>
    private const int Capacity = 768;
    /// <summary>每帧最多绘制既有数量的短时装饰。</summary>
    private const int DrawLimit = 384;
    private static int remaining;
    /// <summary>当前世界的短时表现。</summary>
    private static readonly List<Effect> effects = new(Capacity);
    /// <summary>本世界内递增的纯视觉种子，不消耗战斗随机数。</summary>
    private static int serial;
    /// <summary>可选空间视角最近一次提交的平面位置。</summary>
    private static Vector2 eye;
    /// <summary>可选空间视角的实际收集范围。</summary>
    private static float reach;
    /// <summary>最近一次空间收集所在显示帧。</summary>
    private static int viewFrame = -10;
    /// <summary>可选空间视角正在接收世界画面。</summary>
    internal static bool HasSpatialView => Time.frameCount - viewFrame <= 2;
    /// <summary>供验收检查回收是否完成。</summary>
    internal static int Count => effects.Count;

    /// <summary>开始发布同一份像素画面。</summary>
    internal static void BeginFrame() => remaining = DrawLimit;

    /// <summary>由显示边界提供当前实际视点，核心不依赖外部模组类型。</summary>
    /// <param name="position">当前视点的地图坐标。</param><param name="distance">当前收集距离。</param>
    internal static void SetView(Vector2 position, float distance) { eye = position; reach = distance; viewFrame = Time.frameCount; }

    /// <summary>仅用于省略不可见装饰，不参与作用范围和命中。</summary>
    /// <param name="position">作用位置。</param><param name="radius">装饰外缘。</param>
    internal static bool IsRelevant(Vector3 position, float radius = 0f)
    {
        if (HasSpatialView) return Vector2.Distance(position, eye) <= reach + radius;
        if (!MapBox.isRenderGameplay()) return false;
        Camera camera = World.world.camera;
        Vector3 p = camera.WorldToViewportPoint(new Vector3(position.x, position.y + position.z));
        float margin = radius / Mathf.Max(1f, camera.orthographicSize) + .05f;
        return p.x >= -margin && p.x <= 1f + margin && p.y >= -margin && p.y <= 1f + margin;
    }

    /// <summary>创建可组合的空间粒子，升高始终写入独立高度。</summary>
    /// <param name="position">起点。</param><param name="velocity">平面速度与升降速度。</param><param name="color">颜色。</param>
    /// <param name="size">世界尺寸。</param><param name="duration">世界秒数。</param><param name="material">实际材料对应的形体和亮度。</param>
    /// <param name="gravity">独立高度方向的加速度。</param>
    /// <param name="hold">碎面在接触处固定的世界秒数；仅影响显示采样。</param>
    internal static void Particle(Vector3 position, Vector3 velocity, Color color, float size, float duration,
        SpatialParticleMaterial material = SpatialParticleMaterial.Energy, float gravity = 0f, float hold = 0f)
    {
        if (effects.Count >= Capacity || !IsRelevant(position, size)) return;
        StartEffect(new Effect { Kind = Kind.Particle, Material = material, Start = position, End = velocity, Color = color,
            Size = size, Duration = duration, Started = World.world.getCurWorldTime(), Seed = ++serial, Gravity = gravity, Hold = hold });
    }

    /// <summary>保存真实两端，不把连锁、光束或牵引改成飞行弹丸。</summary>
    /// <param name="start">实际起点。</param><param name="end">实际终点。</param><param name="color">颜色。</param>
    /// <param name="width">宽度。</param><param name="duration">世界秒数。</param>
    internal static void Link(Vector3 start, Vector3 end, Color color, float width, float duration)
    {
        if (effects.Count >= Capacity || !IsRelevant((start + end) * .5f, Vector3.Distance(start, end))) return;
        StartEffect(new Effect { Kind = Kind.Link, Start = start, End = end, Color = color, Size = width,
            Duration = duration, Started = World.world.getCurWorldTime(), Seed = ++serial });
    }

    /// <summary>在已发生作用的位置展开波纹，允许表达向内汇聚。</summary>
    /// <param name="center">实际中心。</param><param name="radius">真实范围。</param><param name="color">颜色。</param>
    /// <param name="duration">世界秒数。</param><param name="inward">是否向内汇聚。</param><param name="delay">装饰延迟。</param>
    internal static void Ring(Vector3 center, float radius, Color color, float duration, bool inward = false, float delay = 0f)
    {
        if (effects.Count >= Capacity || !IsRelevant(center, radius)) return;
        StartEffect(new Effect { Kind = Kind.Ring, Start = center, Color = color, Size = radius, Duration = duration,
            Started = World.world.getCurWorldTime() + delay, Inward = inward, Seed = ++serial });
    }

    /// <summary>保持该组短时表现的上限，推进和回收统一交给 PixelFX。</summary>
    private static void StartEffect(Effect effect)
    {
        PixelFxPresentation.Play(effect);
        effects.Add(effect);
    }

    /// <summary>世界切换时释放短时资料与视点，不保留旧世界时间。</summary>
    internal static void ClearWorldState()
    {
        foreach (Effect effect in effects) effect.Cancelled = true;
        effects.Clear();
        serial = 0;
        viewFrame = -10;
    }

    /// <summary>短时装饰的实际形式。</summary>
    private enum Kind
    {
        /// <summary>短暂碎屑。</summary>
        Particle,
        /// <summary>真实连锁两端。</summary>
        Link,
        /// <summary>短暂作用波纹。</summary>
        Ring,
    }
    /// <summary>一次作用的冻结起点和纯显示参数。</summary>
    private sealed class Effect : EffectInstance
    {
        /// <summary>实际形式。</summary>
        internal Kind Kind;
        /// <summary>粒子的实体材质；连接不使用此项。</summary>
        internal SpatialParticleMaterial Material;
        /// <summary>起点，以及连接终点或粒子速度。</summary>
        internal Vector3 Start, End;
        /// <summary>语义颜色。</summary>
        internal Color Color;
        /// <summary>尺寸、存活时间和高度加速度。</summary>
        internal float Size, Duration, Gravity, Hold;
        /// <summary>开始世界时间。</summary>
        internal double Started;
        /// <summary>固定形状种子。</summary>
        internal int Seed;
        /// <summary>波纹是否收拢。</summary>
        internal bool Inward;
        /// <summary>换世界或正常到期后退出共同画面。</summary>
        internal bool Cancelled;
        private double time;

        public override bool Completed => Cancelled || time - Started >= Duration;

        public override void Update(double time) => this.time = time;

        public override void Dispose() => effects.Remove(this);

        public override void Draw(List<PixelDraw> output)
        {
            float age = (float)(time - Started);
            if (age < 0f || !IsRelevant(Start, Kind == Kind.Link ? Vector3.Distance(Start, End) : Size)) return;
            age = Mathf.Max(0f, age - Hold);
            float progress = Mathf.Clamp01(age / Mathf.Max(.0001f, Duration - Hold));
            Color color = Color;
            color.a *= (1f - progress) * (1f - progress);
            Color32 pixel = color;
            var tint = new Rgba32(pixel.r, pixel.g, pixel.b, pixel.a);
            if (Kind == Kind.Link)
            {
                Vector3 delta = End - Start;
                DrawPose("cultiway:shape/beam", (Start + End) * .5f, delta,
                    new Vector3(Size, delta.magnitude, Size), tint, output);
                return;
            }
            if (remaining <= 0) return;
            remaining--;
            if (Kind == Kind.Ring)
            {
                float scale = Inward ? 1f - progress * .9f : .1f + progress * .9f;
                DrawPose("cultiway:shape/ring", Start, Vector3.right, Vector3.one * (Size * scale * 2f), tint, output);
                return;
            }

            Vector3 point = Start + End * age + Vector3.forward * (Gravity * age * age * .5f);
            string painter = Material switch
            {
                SpatialParticleMaterial.Leaf => "cultiway:shape/leaf",
                SpatialParticleMaterial.Fragment or SpatialParticleMaterial.Water => "cultiway:shape/shard",
                _ => "cultiway:shape/spark"
            };
            Vector3 size = Vector3.one * (Size * (1f - progress * .55f));
            if (Material == SpatialParticleMaterial.Water) size.z *= 1.45f;
            float angle = Seed * 1.29f + age * 2f;
            DrawPose(painter, point, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)), size, tint, output);
        }

        private void DrawPose(string painter, Vector3 point, Vector3 direction, Vector3 size, Rgba32 tint,
            List<PixelDraw> output)
        {
            var pose = new EffectPose(PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(direction),
                PixelFxMeshView.Shared(size), tint, 1f, time, true);
            PixelFxPresentation.TryPaint(painter, in pose, output);
        }
    }
}
