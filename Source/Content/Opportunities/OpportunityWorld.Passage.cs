using System;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>纯数值的部件时序。挂点和连线两端都到达后才点亮后续部件。</summary>
    internal readonly struct Passage
    {
        /// <summary>开始生长、成形、开始退出和消失的当地相位。</summary>
        internal readonly float Begin, Ready, Release, End;
        /// <summary>运动只表达方向和聚散，形体与材质独立选择。</summary>
        internal readonly Gesture Motion;

        private Passage(float start, float ready, float release, float end, Gesture motion)
        {
            Begin = start; Ready = ready; Release = release; End = end; Motion = motion;
        }

        /// <summary>先按拓扑次序求部件起点，再将回收错开。分段结果不读画面或随机流。</summary>
        internal static Passage[] Compile(Figure[] parts)
        {
            var result = new Passage[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                float start = .045f + part.Lag * .72f;
                if (part.Parent >= 0)
                {
                    var parent = result[part.Parent];
                    float delay = part.Mount is Port.Tip or Port.Crown ? .61f : .29f;
                    start = Math.Max(start, parent.Begin + (parent.Ready - parent.Begin) * delay);
                }
                if (part.Link >= 0) start = Math.Max(start, result[part.Link].Begin + .045f);
                start = Math.Min(.59f, start);
                bool collapse = part.Motion == Gesture.Fade;
                float duration = part.Motion switch
                {
                    Gesture.Fade => .14f,
                    Gesture.Burst => .23f,
                    Gesture.Gather => .44f,
                    _ => .37f
                };
                float ready = Math.Min(.69f, start + duration * (i == 0 ? 1 : .67f));
                float release = Math.Max(ready + .045f, (collapse ? .39f : .744f) - part.Lag * .28f);
                result[i] = new Passage(start, ready, release, .966f - part.Lag * .26f, part.Motion);
            }
            return result;
        }

        /// <summary>各段独立求值，支持暂停、跳帧和从任意进度恢复。</summary>
        internal float Grow(float phase) => Math.Clamp((phase - Begin) / (Ready - Begin), 0, 1);
        internal float Leave(float phase) => Math.Clamp((phase - Release) / (End - Release), 0, 1);

        /// <summary>只改变向上的投影距离，场地垂足始终固定。</summary>
        internal float Height(float phase)
        {
            float rise = Grow(phase), exit = Leave(phase);
            float lift = Motion switch
            {
                Gesture.Descend => 1.18f - .64f * rise,
                Gesture.Fade => .56f,
                Gesture.Burst => .10f + .47f * rise + .12f * Mathf.Sin(rise * Mathf.PI),
                Gesture.Rise => .07f + .56f * rise,
                _ => .19f + .37f * rise
            };
            return lift * (1 - .83f * exit * exit);
        }
    }
}
