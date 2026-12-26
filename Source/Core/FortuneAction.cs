using System;
using System.Collections.Generic;

namespace Cultiway.Core;

/// <summary>一炉或一招只允许同一人得到一次有代价的偏转。没有偏转的动作不分配人员表。</summary>
public sealed class FortuneAction
{
    /// <summary>当前同步执行的片段。跨帧通过原命中事件显式传递动作。</summary>
    [ThreadStatic] private static FortuneAction active;
    private HashSet<long> paid;
    internal static FortuneAction Current => active;
    internal bool Available(long person) => paid == null || !paid.Contains(person);
    internal void Mark(long person) => (paid ??= new()).Add(person);

    /// <summary>嵌套反应返回时恢复先前动作，不跨等待点持有。</summary>
    internal readonly struct Binding : IDisposable
    {
        private readonly FortuneAction prior;
        internal Binding(FortuneAction action)
        {
            prior = active;
            active = action;
        }
        public void Dispose() => active = prior;
    }
}
