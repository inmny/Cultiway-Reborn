using System;
using System.IO;
using Newtonsoft.Json;
using PixelFx;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>每个动作只读取一个上游部位，可以由多个下游共享。</summary>
    internal enum Act { Sphere, Occlude, Cloud, Split, Pour, Arc, Scatter, Align, Ribbon, Mist }
    /// <summary>自然生成时按物质编译作用。单独试拍换材质保留原定结算。</summary>
    internal enum Matter { None, Sun, Moon, Blood, Water, Nectar, Ice }

    /// <summary>存档只记录选择、上游序号、相对尺寸和局部偏移。-1 表示天空本身。</summary>
    internal readonly struct Cue
    {
        public readonly Act Action;
        public readonly Matter Material;
        public readonly int From;
        public readonly float Scale, Offset;

        [JsonConstructor]
        public Cue(Act action, Matter material = Matter.None, int from = -1, float scale = 1, float offset = 0)
        {
            Action = action;
            From = from;
            Material = material;
            Scale = scale;
            Offset = offset;
        }
    }

    /// <summary>按声明顺序一次检查连接，位置只向后传播，动作之间不根据配方名称推断关系。</summary>
    internal sealed class Score
    {
        private readonly Cue[] steps;
        private readonly int[] cuts;
        internal int Count => steps.Length;
        internal Cue this[int i] => steps[i];
        internal int SplitAt(int index) => cuts[index + 1];
        internal int Rain { get; } = -1;
        internal int Strike { get; } = -1;
        internal bool Sun { get; }
        internal bool Moon { get; }
        internal bool Occult { get; }
        internal bool Red { get; }
        internal bool HasSplit { get; }
        internal bool Heat { get; }
        internal bool Twin => Sun && Moon;
        internal bool Wet => Rain >= 0 && steps[Rain].Material == Matter.Water;

        internal static bool Allows(Act action, Act? input)
        {
            if (!input.HasValue) return action is Act.Sphere or Act.Split or Act.Scatter or Act.Cloud or Act.Align or Act.Ribbon or Act.Mist;
            var need = action switch
            {
                Act.Occlude => Port.Occludable,
                Act.Split => Port.Rupture,
                Act.Pour => Port.Rain,
                Act.Arc => Port.Lightning,
                Act.Scatter => Port.Fragments,
                Act.Cloud => Port.Condense,
                _ => Port.None
            };
            return (Provides(input.Value) & need) != 0;
        }

        internal Score(params Cue[] source)
        {
            if (source == null || source.Length is < 1 or > 24) throw new InvalidDataException("天象动作数量无效");
            steps = (Cue[])source.Clone();
            cuts = new int[Count + 1];
            for (int i = 0; i < cuts.Length; i++) cuts[i] = -1;
            bool rocks = false;
            for (int i = 0; i < Count; i++)
            {
                var step = steps[i];
                int parent = step.From;
                if (parent < -1 || parent >= i || !(step.Scale >= .2f && step.Scale <= 3) || !(Math.Abs(step.Offset) <= 1))
                    throw new InvalidDataException("天象部位或尺寸无效 " + i);
                Act? input = parent < 0 ? null : steps[parent].Action;
                bool valid = Allows(step.Action, input) && step.Action switch
                {
                    Act.Sphere => step.Material is Matter.Sun or Matter.Moon or Matter.Blood,
                    Act.Split => cuts[parent + 1] < 0,
                    Act.Pour => Rain < 0 && step.Material is Matter.Water or Matter.Nectar or Matter.Ice,
                    Act.Arc => Strike < 0,
                    Act.Scatter => !rocks,
                    _ => true
                };
                if (!valid || step.Action is not (Act.Sphere or Act.Pour) && step.Material != Matter.None)
                    throw new InvalidDataException($"天象第 {i} 项 {step.Action} 不能接入 {input} 或重复认领释放");
                if (step.Action == Act.Split)
                {
                    HasSplit = true;
                    cuts[parent + 1] = i;
                }
                if (step.Action == Act.Pour) Rain = i;
                if (step.Action == Act.Arc) Strike = i;
                if (step.Action == Act.Scatter) rocks = true;
                if (step.Action == Act.Occlude) Occult = true;
                if (step.Material == Matter.Sun) Sun = true;
                if (step.Material is Matter.Moon or Matter.Blood) Moon = true;
                if (step.Material == Matter.Blood) Red = true;
            }
            Heat = Sun && !Occult && !Moon;
        }

        internal Cue[] Copy() => (Cue[])steps.Clone();

        /// <summary>只有被解锁的部位才参与变化，保留基础配方的其余动作与作用预算。</summary>
        internal Score Vary(int seed, int locked)
        {
            var parts = Copy();
            int parent = -1;
            for (int i = 0; i < parts.Length; i++)
            {
                if ((locked & (1 << i)) != 0) continue;
                var old = parts[i];
                if (old.Action == Act.Pour)
                {
                    var material = old.Material == Matter.Water && PixelMotion.Noise(seed, i + 90) < .35f
                        ? Matter.Ice : old.Material;
                    // 只改雨幕疏密，不改变主滴数或玩法总量。锁定母体仍可独立调整雨幕。
                    parts[i] = new Cue(old.Action, material, old.From,
                        Math.Max(.2f,Math.Min(3f,old.Scale*(.74f+.6f*PixelMotion.Noise(seed,i+53)))),old.Offset);
                }
                if (old.Action is Act.Sphere or Act.Cloud or Act.Ribbon && SplitAt(i) < 0)
                {
                    parent = i;
                    parts[i] = new Cue(old.Action, old.Material, old.From, Math.Max(.2f, Math.Min(3f, old.Scale * (.89f + .2f * PixelMotion.Noise(seed, i)))), old.Offset);
                }
            }
            // 独立飞散允许从星列或天空裂口发出。释放序号、落点和报酬仍由原玩法决定。
            if (locked==0 && Count==1 && parts[0].Action==Act.Scatter)
            {
                var origin=PixelMotion.Noise(seed,81)<.5f ? Act.Align : Act.Split;
                return new Score(new Cue(origin),new Cue(Act.Scatter,from:0));
            }
            if (parent >= 0 && Count < 24 && PixelMotion.Noise(seed, 117) < .37f)
            {
                Array.Resize(ref parts, Count + 1);
                parts[Count] = new Cue(Act.Split, from: parent);
                for (int i = 0; i < Count; i++)
                {
                    if ((locked & (1 << i)) != 0 || parts[i].From != parent || parts[i].Action is not (Act.Pour or Act.Arc)) continue;
                    // 把新增裂口插到可接收它的下一项之前，其他已编号的连接随之平移。
                    Array.Copy(parts, i, parts, i + 1, Count - i);
                    parts[i] = new Cue(Act.Split, from: parent);
                    for (int j = i + 1; j < parts.Length; j++)
                    {
                        var item = parts[j];
                        int from = j == i + 1 ? i : item.From >= i ? item.From + 1 : item.From;
                        parts[j] = new Cue(item.Action, item.Material, from, item.Scale, item.Offset);
                    }
                    break;
                }
            }
            return new Score(parts);
        }
    }
}
