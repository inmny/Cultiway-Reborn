using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

internal sealed partial class RealmDisplayRenderSystem
{
    /// <summary>卷内只绘制当前查看者的常驻气象，沿用地图笔法和演武的前后画层。关窗时释放两张纹理。</summary>
    internal sealed class Portrait : IInkTarget
    {
        /// <summary>本地画布以脚点为原点，笔画密度与地图近景一致。</summary>
        private const int Density = 16, Side = 256;
        private static readonly Vector2 Corner = new(-Side / (2 * Density), Side / (2 * Density));
        private readonly List<RealmMark> marks = new();
        private readonly SpellInkBatch batch = new();
        private PixelPreviewViewport viewport;
        private PixelWorldCanvas rear, front;
        private Look look;
        private WaySign sign;
        private bool echo;
        private int seed;
        private float scale;
        private Visuals.AspectState aspect;

        /// <summary>人物和武器位于气象的前后层之间，灵兽在旁边单独显示。</summary>
        internal Texture Behind => viewport?.Ground;
        internal Texture Above => viewport?.Image;

        /// <summary>换人或刷新时读一次本人修法。附体时按人物志的规则读取命魂境界。</summary>
        internal bool Bind(ActorExtend body)
        {
            var context = SkillCasterContextService.Resolve(body);
            var owner = context.IsValid ? context.Owner : body;
            ReadMarks(owner, marks);
            if (marks.Count == 0 || PixelWorldBatch.SupportedShader() == null) return false;
            look = Look.Choose(owner, marks, out var main, out _, out echo, out _);
            if (look.Body == null) return false;
            sign = Look.Aside(owner, marks);
            seed = (int)body.Base.id;
            scale = Look.RealmScale(main) * (main.Aspect.State.Step >= 5 ? .83f : 1);
            aspect = main.Aspect.State;
            if (viewport != null) return true;
            viewport = PixelPreviewViewport.Create();
            rear = new PixelWorldCanvas(viewport.transform, "卷中地影", RenderSortingLayerNames.Objects_4, -1, Side, Side, Density);
            front = new PixelWorldCanvas(viewport.transform, "卷中气象", RenderSortingLayerNames.EffectsTop_5, 0, Side, Side, Density);
            return true;
        }

        /// <summary>只用窗口时钟推进静息动作，不向地图提交人物或特效。</summary>
        internal void Draw(float time, Rect view)
        {
            rear.Clear();
            front.Clear();
            var pose = new InkPose(Vector2.zero, Vector2.zero, Vector2.up * 1.48f,
                time + seed % 73 * .23f, 0, scale, seed, aspect: aspect);
            try
            {
                look.Submit(batch, this, pose, echo, sign, out _);
                batch.Draw();
                rear.Publish();
                front.Publish();
                viewport.Draw(view);
            }
            finally { batch.Reset(); }
        }

        /// <summary>卷心只看一个人，不受地图远近和附近人数影响。</summary>
        bool IInkTarget.Visible(SpellInkBatch group, in InkPose pose, float margin, out float detail)
        {
            detail = 1;
            return true;
        }

        void IInkTarget.Apply(InkLines lines)
        {
            foreach (var mark in lines.Marks) mark.Draw(mark.Rear ? rear : front, Corner, Density);
        }

        internal void Clear()
        {
            if (viewport == null) return;
            rear.Dispose();
            front.Dispose();
            viewport.Release();
            viewport = null;
            rear = front = null;
            look = default;
            aspect = default;
            sign = default;
            batch.Reset(true);
        }
    }
}
