using System;
using System.Collections.Generic;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>一个城月内有效的授业来源。只为已选中且能缴付的学员建立个人档。</summary>
    private sealed class School
    {
        /// <summary>每名在场导师贡献自己的席位。</summary>
        internal const int Seats = 4;

        /// <summary>书、资质和实际扣费落在同一导师身上。</summary>
        internal sealed class Lesson(Actor actor)
        {
            /// <summary>本轮在场且提供席位的修士。</summary>
            internal readonly Actor Teacher = actor;
            /// <summary>当前能讲授的主修版本。</summary>
            internal readonly CultibookAsset Book = actor.GetExtend().GetMainCultibook();
            /// <summary>导师本人掌握的深度。</summary>
            internal readonly float Depth = actor.GetExtend().GetMainCultibookMastery();
            /// <summary>每位导师每轮只读一次近期亲练情况，不逐学员读取人物。</summary>
            private readonly float evidence = LocalSupply(actor);

            /// <summary>本地教学同时参考导师亲练和当下课址，只在导师登记时读取地块。</summary>
            private static float LocalSupply(Actor teacher)
            {
                var person = teacher.GetExtend();
                var rule = person.GetMainCultibook()?.GetCultivateMethod()?.EnvironmentRule;
                if (!person.HasCultisys<Components.Xian>() || ModClass.I.SubWorldManager?.IsAway(teacher) == true) return 0;
                return GrowthOutlook.Evidence(person) + .35f * CultivationEnvironmentService.Support(
                    person, rule, teacher.current_tile, CultivationField.Radius(person), 30);
            }
            /// <summary>本月还可以教的人数。</summary>
            internal int Left = Seats;

            /// <summary>偏好延续原课。初学按先天元素、老师所学及余位分流。</summary>
            internal float Score(uint seed, string prior)
            {
                if (Book == null || Depth <= 0) return 0;
                if (prior != null) return prior == Book.id ? 8 : 0;
                return 1 + evidence + Math.Min(1, Depth / 60) + Left * .12f +
                    (Book.Pattern?.Element == InnateElement(seed) ? 1.5f : 0);
            }
        }

        /// <summary>只保留尚有余位和资源的来源。</summary>
        private readonly List<Lesson> active;

        /// <summary>按身份排定初始顺序，避免受城市遍历顺序影响。</summary>
        internal School(Actor[] teachers)
        {
            active = new List<Lesson>(teachers.Length);
            foreach (var teacher in teachers)
                if (teacher.current_tile != null) active.Add(new Lesson(teacher));
            active.Sort(static (a,b) => a.Teacher.id.CompareTo(b.Teacher.id));
        }

        /// <summary>只比较相邻少数候选，耗尽的导师立即移出。枯竭不会截断其他街区。</summary>
        internal bool Assign(uint seed, string prior, out Lesson lesson, out float paid)
        {
            while (active.Count > 0)
            {
                int start = (int)(seed % active.Count);
                int best = start;
                float score = active[start].Score(seed, prior);
                for (int i = 1; i < Math.Min(8, active.Count); i++)
                {
                    int index = (start + i) % active.Count;
                    float value = active[index].Score(seed, prior);
                    if (value <= score) continue;
                    score = value;
                    best = index;
                }
                lesson = active[best];
                paid = Combat.SkillV4.SpiritFlow.Take(lesson.Teacher.current_tile.tile_id, 1f, surplus: false);
                if (paid <= 0 || --lesson.Left == 0)
                {
                    active[best] = active[active.Count - 1];
                    active.RemoveAt(active.Count - 1);
                }
                if (paid > 0) return true;
            }
            lesson = null;
            paid = 0;
            return false;
        }
    }
}
