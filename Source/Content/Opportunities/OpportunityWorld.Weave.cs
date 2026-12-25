using System;
using System.IO;
using System.Collections.Generic;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>同一部位的图像、作用与可沉积的物质。只有释放动作占用独立的落点。</summary>
    private readonly struct Trait(Act action, Matter matter, Gift effect, int element, Prize prize,
        float sun = 0, float moon = 0)
    {
        internal readonly Act Action = action;
        internal readonly Matter Material = matter;
        internal readonly Gift Effect = effect;
        internal readonly int Element = element;
        internal readonly Prize Prize = prize;
        internal readonly float Sun = sun, Moon = moon;
        internal bool Emits => Action is Act.Pour or Act.Arc or Act.Scatter;
        internal string Token => Material == Matter.None ? Action.ToString() : Material.ToString();
    }

    private static readonly Trait[] Traits =
    {
        new(Act.Sphere, Matter.Sun, Gift.Hot, 3, Prize.Flame, .8f, -.4f),
        new(Act.Sphere, Matter.Moon, Gift.Wild, 5, Prize.Dew, 0, .7f),
        new(Act.Sphere, Matter.Blood, Gift.Dirty|Gift.Wild, 7, Prize.Fruit, -.5f, .8f),
        new(Act.Align, Matter.None, Gift.Insight|Gift.Charge, 0, Prize.Blank, .2f, .2f),
        new(Act.Ribbon, Matter.None, Gift.Clean|Gift.Insight, 1, Prize.Spring, 0, .4f),
        new(Act.Mist, Matter.None, Gift.Insight|Gift.Clean, 6, Prize.Dew, .4f),
        new(Act.Split, Matter.None, Gift.Opening, 7, Prize.Fragment),
        new(Act.Cloud, Matter.None, 0, 2, Prize.None),
        new(Act.Occlude, Matter.None, Gift.Dirty|Gift.Wild, 7, Prize.None),
        new(Act.Pour, Matter.Water, Gift.Wet|Gift.Clean|Gift.Growth, 2, Prize.Spring),
        new(Act.Pour, Matter.Nectar, Gift.Growth|Gift.Wild|Gift.Clean, 5, Prize.Dew),
        new(Act.Pour, Matter.Ice, Gift.Wet, 2, Prize.Fragment),
        new(Act.Arc, Matter.None, Gift.Charge|Gift.Bolt, 4, Prize.Blank),
        new(Act.Scatter, Matter.None, Gift.Impact|Gift.Hot, 0, Prize.Stone)
    };

    /// <summary>已支付的作用总额。与 Parts 一起写档，不按名称或读档时的环境重新选择。</summary>
    internal sealed class Weave
    {
        public Gift Background;
        public Gift[] Releases;
        public Act[] Emitters;
        public Reach Shape;
        public Prize Prize;
        public int Element, Months, Samples, Radius, Producer;
        public float Sun, Moon;
        public string Cause;
        public long ParentFact;

        internal Pattern Bind(string name, Score plan)
        {
            if (Months is <1 or >6 || Samples is <1 or >12 || Radius is <8 or >32 ||
                Releases == null || Emitters == null || Emitters.Length != Releases.Length || Releases.Length > 3 || Producer < -1 || Producer >= Releases.Length)
                throw new InvalidDataException("天象作用量无效");
            Gift all = Background;
            foreach (var release in Releases) all |= release;
            return new Pattern(name, plan, all, Element, Prize, Sun, Moon, Radius, Months, Shape, Samples);
        }

        internal Gift At(int index) => Releases.Length == 0 ? Background : Background | Releases[index % Releases.Length];

        internal static Weave Compile(Score plan, int months, int samples, int radius, uint seed)
        {
            var value = new Weave { Months = months, Samples = samples, Radius = radius, Producer = -1 };
            var branches = new List<Gift>(3);
            var emitters = new List<Act>(3);
            int choices = 0;
            bool fixedShape = false;
            for (int i = 0; i < plan.Count; i++)
            {
                var cue = plan[i];
                int k = Array.FindIndex(Traits, p => p.Action == cue.Action && p.Material == cue.Material);
                if (k < 0) throw new InvalidDataException("未登记的天象部位");
                var part = Traits[k];
                if (part.Emits)
                {
                    branches.Add(part.Effect);
                    emitters.Add(part.Action);
                }
                else value.Background |= part.Effect;
                value.Sun += part.Sun;
                value.Moon += part.Moon;
                if (cue.Action is Act.Sphere or Act.Align or Act.Ribbon) value.Shape |= Reach.Heaven;
                if (cue.Action is Act.Split or Act.Align or Act.Ribbon) fixedShape = true;
                if (cue.Action != Act.Sphere && cue.Action != Act.Occlude) value.Shape |= Reach.Band;
                if (part.Prize == Prize.None || plan.Occult && cue.Action == Act.Sphere) continue;
                if (Core.FortuneSample.Mix(seed, i, 82) % ++choices != 0) continue;
                value.Prize = part.Prize;
                value.Element = part.Element;
                value.Producer = part.Emits ? branches.Count - 1 : -1;
            }
            if (plan.Occult)
            {
                value.Background &= ~Gift.Hot;
                value.Sun = -.85f;
                value.Moon = Math.Max(.3f, value.Moon);
            }
            if (!fixedShape && (plan.Occult || plan[0].Action is Act.Cloud or Act.Mist)) value.Shape |= Reach.Sweep;
            value.Releases = branches.ToArray();
            value.Emitters = emitters.ToArray();
            return value;
        }
    }
}
