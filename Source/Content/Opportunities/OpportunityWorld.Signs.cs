using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Core;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>发生的变化，与选哪一种形体无关。</summary>
    internal enum Change { Rise, Create, Found, Flourish, Inherit, Decline, Fall, Awaken, Transform }
    /// <summary>可独立选择的剪影。</summary>
    internal enum Icon { Auto, Relic, Portrait, Pearl, Flower, Tree, Peak, Gate, Seal, Wing, Star, Shard, Scale, Plume }
    /// <summary>材质决定表面处理，不改变几何和结算。</summary>
    internal enum Patina { Natural, Jade, Gilt, Astral, Ember, Frost, Ink, Storm, Blood, Spirit }
    /// <summary>位置分布，单体不随风平移。</summary>
    internal enum Spread { Single, Ring, Fan, Spiral, Crown, Ridge, Branch }
    /// <summary>出现与退场的运动曲线。</summary>
    internal enum Gesture { Rise, Open, Gather, Descend, Burst, Fade }
    /// <summary>部位提供的空间能力。连线只能取已解析的位置。</summary>
    [Flags]
    internal enum Port
    {
        None = 0, Center = 1, Edge = 2, Tip = 4, Crown = 8, Surface = 16, Outlet = 32,
        Occludable = 64, Rupture = 128, Rain = 256, Lightning = 512, Fragments = 1024, Condense = 2048
    }

    /// <summary>原有天象和物象可提供的连接，不依赖事件名称。</summary>
    internal static Port Provides(Act action) => action switch
    {
        Act.Sphere => Port.Occludable | Port.Rupture | Port.Rain | Port.Condense | Port.Surface,
        Act.Cloud => Port.Rain | Port.Lightning | Port.Rupture,
        Act.Align => Port.Lightning | Port.Fragments,
        Act.Ribbon => Port.Rupture,
        Act.Split => Port.Rain | Port.Lightning | Port.Fragments,
        _ => Port.None
    };

    /// <summary>同一种传导可以使用剑尖、门顶或花冠。</summary>
    internal static Port Provides(Icon icon) => Port.Center | Port.Edge | icon switch
    {
        Icon.Relic or Icon.Shard => Port.Tip | Port.Surface,
        Icon.Gate => Port.Crown | Port.Outlet | Port.Surface,
        Icon.Tree or Icon.Flower or Icon.Peak or Icon.Portrait => Port.Crown | Port.Surface,
        Icon.Pearl or Icon.Seal => Port.Surface | Port.Outlet,
        Icon.Wing or Icon.Plume => Port.Tip,
        _ => Port.None
    };

    /// <summary>实际变化的有界快照。只在候选通过初筛后采集外观。</summary>
    internal sealed class Origin
    {
        public Change Reason;
        public long Owner, Space, Cause;
        public float X, Y;
        public int Rank, Element, Seed, Detail, Count;
        public string Name, Identity;
        /// <summary>与近身反馈配对的体系。阵眼、驻地等在事件时确有的端点单独保存。</summary>
        public string SystemId;
        public Crafting.InscribedNode[] Connections;
        public Icon Form;
        public PortraitRecord Face;
        public ArtifactAppearance? Item;
        public float Wood, Rock, Wet, Heat, Spirit;
        public int Style, Dragon, Pattern;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int NaturalCode, Growth;
        public Crafting.InscribedNode[] Nodes;
        public MaterialLot[] Materials;
        public int Folded, Lowered;
        public string Ink;
        public float Impurity;
        public bool Sustained;
        internal float Merit(int repetitions) =>
            Math.Min(5, Rank + Math.Min(1, Detail * .06f) + .45f * Spirit +
                .4f * Math.Max(Heat, Math.Max(Wet, Wood)) + .22f / (1 + repetitions));
    }

    /// <summary>空间父级与能量连接分开。两个引用都只能指向先前完成定位的部位。</summary>
    internal struct Figure
    {
        public Icon Form;
        public Patina Surface;
        public Gesture Motion;
        public Spread Layout;
        public Port Mount;
        public int Parent, Link, Count;
        public float Size, Lag;
    }

    /// <summary>持久化已选好的小图，不在读取、旋转镜头时重新抽取。</summary>
    internal sealed class Sign
    {
        public long Id, SkyId, FactId;
        public Origin Source;
        public Figure[] Parts;
        public double Start;
        public float Radius, Duration;
        public int Strength, Voices;
        public bool Answered;
        [JsonIgnore] internal object Paint;
        [JsonIgnore] private SignTerrain terrain;
        [JsonIgnore] private Passage[] timing;
        [JsonIgnore] private Figure[] compiled;
        internal SignTerrain Field => terrain ??= new SignTerrain(this);
        internal Passage[] Timeline
        {
            get
            {
                if (compiled == Parts) return timing;
                timing = Passage.Compile(Parts);
                compiled = Parts;
                return timing;
            }
        }
        /// <summary>下次需提交的波次及累计回执。绘制与重复读档都不改变它。</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int Step;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public Exchange Budget;
        internal float Radiance => Budget == null || Budget.Request <= 0 ? 1 :
            .79f + .44f * Math.Min(1, Budget.Draw / Budget.Request);
        /// <summary>整场的世界跨度。参数随事件冻结，屏幕像素只影响取样密度。</summary>
        [JsonIgnore] internal float Span => Radius * (.85f + .075f * Strength * Strength);
        /// <summary>计入离开主体的真实驻地端点，仍裁去整个不可见场景。</summary>
        internal float Reach
        {
            get
            {
                float bound = Span * 3;
                if (Source.Connections != null) foreach (var n in Source.Connections)
                    bound = Math.Max(bound, Math.Abs(n.x - Source.X) + Math.Abs(n.y - Source.Y) + 3);
                return bound;
            }
        }

        internal float Phase(double now) => (float)Math.Max(0, Math.Min(1, (now - Start) / Duration));
        internal void Validate()
        {
            if (Step is < 0 or > 5 || Budget != null && !Budget.Valid || Source == null || Source.Growth is < 0 or > 7 || Strength is < 1 or > 5 || Source.Connections?.Length > 16 || Source.Reason is < Change.Rise or > Change.Transform ||
                Source.Rank is < 1 or > 5 || !double.IsFinite(Start) || !float.IsFinite(Source.X) || !float.IsFinite(Source.Y) || Source.Element is < 0 or > 7 || Parts == null ||
                Parts.Length is < 1 or > 8 || !(Duration > 0 && Duration <= 60 && Radius > 0 && Radius <= 80))
                throw new InvalidDataException("异象来源或规模无效");
            for (int i = 0; i < Parts.Length; i++)
            {
                var part = Parts[i];
                if (part.Form is <= Icon.Auto or > Icon.Plume || part.Layout is < Spread.Single or > Spread.Branch ||
                    part.Motion is < Gesture.Rise or > Gesture.Fade || part.Surface is < Patina.Natural or > Patina.Spirit ||
                    part.Count is < 1 or > 32 || !(part.Size > 0 && part.Size <= 2 && part.Lag >= 0 && part.Lag < 1) ||
                    part.Parent < -1 || part.Parent >= i || part.Link < -1 || part.Link >= i ||
                    (i > 0 && part.Parent < 0) || (i == 0 && part.Count != 1) ||
                    (part.Form == Icon.Relic && Source.Item == null) || (part.Form == Icon.Portrait && Source.Face == null) || (part.Parent >= 0 && (Provides(Parts[part.Parent].Form) & part.Mount) == 0))
                    throw new InvalidDataException("异象连接无效");
            }
        }
    }

    /// <summary>组合阶段只读数值，不访问游戏或随机数全局状态。可锁定部分维度重新排布。</summary>
    internal static class Arrangement
    {
        private static readonly Patina[] tones = { Patina.Gilt, Patina.Jade, Patina.Frost, Patina.Ember, Patina.Natural, Patina.Astral, Patina.Storm, Patina.Ink };

        internal static Figure[] Compose(Origin source, int seed, int tier, int locks = 0, Figure[] prior = null)
        {
            int slot = 0;
            int Pick(int n) => (int)(FortuneSample.Mix(seed, source.Seed, ++slot) % (uint)n);
            bool ending = source.Reason is Change.Decline or Change.Fall;
            var root = source.Form == Icon.Auto ? Icon.Seal : source.Form;
            var color = source.Ink switch
            {
                "lightning" => Patina.Storm,
                "wood" => Patina.Jade,
                "ice" or "water" => Patina.Frost,
                "fire" => Patina.Ember,
                "metal" or "yang" => Patina.Gilt,
                "yin" => Patina.Ink,
                _ => tones[source.Element]
            };
            if (ending) color = Patina.Ink;
            int count = Math.Clamp(2 + tier + Pick(2), 2, 7);
            if (prior != null && locks != 0) count = prior.Length;
            var plan = new Figure[count];
            var used = new HashSet<Icon> { root };
            for (int i = 0; i < count; i++)
            {
                bool main = i == 0;
                Icon shape = root;
                if (!main)
                {
                    float best = float.MinValue;
                    for (var kind = Icon.Relic; kind <= Icon.Plume; kind++)
                    {
                        float chance = Pick(100) / 100f;
                        if (used.Contains(kind) || kind == Icon.Relic && !source.Item.HasValue ||
                            kind == Icon.Portrait && source.Face == null) continue;
                        chance += kind switch
                        {
                            Icon.Relic => 1.6f,
                            Icon.Tree => source.Wood * .9f + (source.Element == 1 ? .75f : 0),
                            Icon.Peak => source.Rock,
                            Icon.Flower => source.Wet * .7f,
                            Icon.Plume => source.Heat * .8f,
                            Icon.Wing => source.Style == 2 ? 1 : .15f,
                            Icon.Scale => source.Style == 3 ? .9f : 0,
                            Icon.Seal => source.Style == 1 ? 1 : .1f,
                            Icon.Shard => source.Element == 0 ? .65f : .12f,
                            Icon.Star => source.Spirit * .4f,
                            Icon.Portrait or Icon.Gate => -.7f,
                            _ => 0
                        };
                        if (chance > best) { best = chance; shape = kind; }
                    }
                }
                bool locked = prior != null && i < prior.Length;
                if (locked && (locks & 1) != 0 &&
                    (prior[i].Form != Icon.Portrait || source.Face != null) &&
                    (prior[i].Form != Icon.Relic || source.Item != null)) shape = prior[i].Form;
                used.Add(shape);
                int parent = main ? -1 : i > 1 && Pick(3) == 0 ? Pick(i) : 0;
                var ports = main ? Port.Center : Provides(plan[parent].Form);
                Port mount = Port.Center;
                if (!main)
                {
                    int possible = 0;
                    for (int bit = 1; bit <= (int)Port.Outlet; bit <<= 1)
                        if ((ports & (Port)bit) != 0 && Pick(++possible) == 0) mount = (Port)bit;
                }
                var arrangement = main ? Spread.Single : (Spread)(1 + Pick(6));
                if (shape is Icon.Peak or Icon.Tree && !main) arrangement = Spread.Ridge;
                if (shape == Icon.Wing && !main) arrangement = Spread.Fan;
                var finish = Pick(4) == 0 ? (Patina)(1 + Pick(9)) : color;
                if (main) finish = shape is Icon.Portrait or Icon.Relic || source.Materials != null ? Patina.Natural : color;
                // 变化只决定动势偏好。物体、排布和色调仍分别由形态、地域、器物决定。
                var action = ending ? Gesture.Fade : (Gesture)Pick(5);
                if (main)
                    action = source.Reason switch
                    {
                        Change.Found => Gesture.Rise,
                        Change.Flourish => Gesture.Open,
                        Change.Inherit => Gesture.Gather,
                        Change.Transform => Gesture.Burst,
                        _ => action
                    };
                if (locked && (locks & 2) != 0) finish = prior[i].Surface;
                if (locked && (locks & 4) != 0) arrangement = prior[i].Layout;
                if (locked && (locks & 8) != 0) action = prior[i].Motion;
                plan[i] = new Figure
                {
                    Form = shape,
                    Mount = mount,
                    Parent = parent,
                    Link = i > 1 && Pick(2) == 0 ? Pick(i) : -1,
                    Layout = arrangement,
                    Surface = finish,
                    Motion = action,
                    Count = main ? 1 : shape switch
                    {
                        Icon.Peak or Icon.Tree or Icon.Gate => 1 + Pick(3),
                        Icon.Wing => 2,
                        _ => Math.Clamp(2 + tier / 2 + Pick(3) + (i == 1 ? Math.Min(4, source.Count) : 0), 3, 10)
                    },
                    Size = main ? (shape == Icon.Pearl ? .68f : .89f) : i == 1 ? .39f : .14f + .01f * Pick(11),
                    Lag = i * .047f
                };
                if (locked && (locks & 4) != 0)
                {
                    ref var next = ref plan[i];
                    var old = prior[i];
                    next.Parent = old.Parent; next.Link = old.Link;
                    next.Count = old.Count; next.Size = old.Size; next.Lag = old.Lag;
                    next.Mount = main || (Provides(plan[old.Parent].Form) & old.Mount) != 0 ? old.Mount : Port.Center;
                }
            }
            return plan;
        }
    }
}
