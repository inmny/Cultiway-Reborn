using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Core.Persistence;

namespace Cultiway.Core.Chronicles;

/// <summary>随存档传递的封卷目录。负一是公开旧史，其余为人物资料层级。</summary>
public sealed class ChronicleIndex
{
    public long First, Last, Offset;
    public int Shelf, Count, Length;
    public bool Protected, HasSource, Compacted;
    public long[] Pages;
    public int[] Keys;
    public byte[] Digest;
}

public sealed partial class Chronicle
{
    private WorldBlockFile coldFile;
    /// <summary>目录散列需要跨进程稳定。打开后仍按完整见证人核对。</summary>
    private static int KeyCode(string text)
    {
        int code = 17;
        foreach (char c in text) code = unchecked(code * 31 + c);
        return code;
    }

    private ChronicleIndex[] WriteDirectory(WorldBlockFile file)
    {
        var indexes = new List<ChronicleIndex>();
        foreach (var v in volumes) Add(v, -1);
        for (int i = 0; i < memory.Length; i++)
            foreach (var v in memory[i].Sealed.Values) Add(v, i);
        return indexes.ToArray();

        void Add(Volume volume, int shelf)
        {
            indexes.Add(new ChronicleIndex
            {
                First = volume.First,
                Last = volume.Last,
                Count = volume.Count,
                Shelf = shelf,
                Protected = volume.Protected,
                HasSource = volume.HasSource,
                Compacted = volume.Compacted,
                Keys = volume.names,
                Pages = volume.Pages,
                Offset = file.Add(volume.Size, volume.Bytes),
                Length = volume.Size,
                Digest = volume.Entry?.Digest ?? PersonPages.Checksum(volume.Raw)
            });
        }
    }

    private void LoadDirectory(ChronicleIndex[] directory, WorldBlockFile file)
    {
        if (directory == null || directory.Length == 0) return;
        if (file == null) throw new InvalidDataException("地图缺少历史附加卷");
        coldFile = file;
        var ends = new long[memory.Length + 1];
        // 首卷前允许其他分段的独立数据。史册内部仍要求连续、无重叠并逐卷校验。
        long offset = directory[0]?.Offset ?? 0;
        foreach (var index in directory)
        {
            if (index == null || index.Shelf < -1 || index.Shelf >= memory.Length || index.First <= ends[index.Shelf + 1] ||
                index.Last < index.First || index.Last - index.First < index.Count - 1 || index.Count < 1 || index.Count > BlockSize || index.Digest?.Length != 32 ||
                index.Keys == null || index.Offset != offset || (index.Shelf >= 0 && index.Pages == null))
                throw new InvalidDataException("史册分卷目录有误");
            var shelf = index.Shelf < 0 ? null : memory[index.Shelf];
            var tail = shelf == null ? milestones.Blocks.FirstOrDefault() : shelf.Tail;
            if (index.Last > (shelf == null ? sequence : memorySerial) || tail?.Items.Count > 0 && index.Last >= tail.Items[0].Id)
                throw new InvalidDataException("史册分卷与近期资料重叠");
            file.Validate(index.Offset, index.Length);
            ends[index.Shelf + 1] = index.Last;
            offset += index.Length;
            var volume = new Volume(index, file);
            if (shelf == null) RegisterVolume(volume);
            else RegisterMemory(shelf, volume);
        }
    }
}
