using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.Performance;

/// <summary>分帧只持有组游标。系统生命周期、命令缓冲和叶节点计时交给同一套 ECS 接口。</summary>
internal sealed class CooperativeSystemRootRunner
{
    private readonly List<GroupFrame> stack = new();
    private int depth;
    private UpdateTick tick;
    public bool Active => depth != 0;

    private sealed class GroupFrame
    {
        internal SystemGroup Group;
        internal int Index, Revision;
        internal BaseSystem Next
        {
            get
            {
                if (Revision != Group.ChildRevision) throw new InvalidOperationException("模拟期间系统组发生变化");
                return Index < Group.ChildSystems.Count ? Group.ChildSystems[Index] : null;
            }
        }
    }

    public void Start(SystemRoot root, UpdateTick updateTick)
    {
        Abort();
        tick = updateTick;
        if (root?.Enabled == true) PushGroup(root);
    }

    public string GetNextPhaseName()
    {
        if (!Active) return "cultiway.root.idle";
        GroupFrame frame = stack[depth - 1];
        var child = frame.Next;
        if (child == null) return "cultiway.root.finish." + frame.Group.Name;
        string name = child is ICooperativeSystemStep step ? step.CooperativePhaseName : child.Name;
        return "cultiway.system." + frame.Group.Name + "." + name;
    }

    public bool Step()
    {
        try
        {
            while (Active)
            {
                GroupFrame frame = stack[depth - 1];
                BaseSystem child = frame.Next;
                if (child == null)
                {
                    frame.Group.FinishStep();
                    frame.Group = null;
                    depth--;
                    return !Active;
                }
                if (!child.Enabled) { frame.Index++; continue; }
                if (child is ICooperativeSystemStep cooperative)
                {
                    if (cooperative.StepCooperatively()) frame.Index++;
                }
                else if (child is SystemGroup nested)
                {
                    frame.Index++;
                    PushGroup(nested);
                }
                else frame.Group.ExecuteStep(frame.Index++);
                return false;
            }
            return true;
        }
        catch { Abort(); throw; }
    }

    public void Abort()
    {
        while (depth > 0)
        {
            var frame = stack[--depth];
            frame.Group.AbortStep();
            frame.Group = null;
        }
    }

    private void PushGroup(SystemGroup group)
    {
        if (depth == stack.Count) stack.Add(new GroupFrame());
        GroupFrame frame = stack[depth++];
        frame.Group = group;
        frame.Revision = group.ChildRevision;
        frame.Index = 0;
        try { group.BeginStep(tick); }
        catch { Abort(); throw; }
    }
}
