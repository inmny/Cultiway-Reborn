// Copyright (c) Ullrich Praetz - https://github.com/friflo. All rights reserved.
// See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;

// ReSharper disable UseCollectionExpression
// ReSharper disable once CheckNamespace
namespace Friflo.Engine.ECS;


internal struct EntityChange
{
    internal            ComponentTypes                  componentTypes;
    internal            Tags                            tags;
    internal            Archetype                       oldArchetype;   //  8
    internal            int                             entityId;       //  4
}

internal class Playback
{
    /// <summary>
    /// Store indexes into <see cref="entityChanges"/> instead the <see cref="EntityChange"/> value directly.<br/>
    /// 只在字典里保存位置，避免扩容时复制组件和标签集合。
    /// </summary> 
    internal readonly   Dictionary<int, int>            entityChangesIndexes;   //  8
    internal            EntityChange[]                  entityChanges;          //  8
    internal            int                             entityChangesCount;     //  4
    internal readonly   EntityStore                     store;                  //  8
    
    // 同一批内按实体编号记录当前索引类型的最后一次写入，跨批复用。
    internal readonly Dictionary<int, int> lastIndexedWrite = new();

    internal Playback(EntityStore store) {
        this.store              = store;
        entityChangesIndexes    = new Dictionary<int, int>();
        entityChanges           = Array.Empty<EntityChange>();
    }
    
    public EntityChange[] ResizeChanges() {
        return ArrayUtils.Resize(ref entityChanges, Math.Max(8, 2 * entityChanges.Length));
    }
}
