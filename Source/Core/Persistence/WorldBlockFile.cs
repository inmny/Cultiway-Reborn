using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Cultiway.Core.Persistence;

/// <summary>一份地图快照附带的不可变二进制块。目录随所属存档段保存，旧地图的人物尾标在它之前。</summary>
internal sealed class WorldBlockFile : IDisposable
{
    private const long Signature = 0x314b4c42445743;
    private const string Key = "Cultiway.Blocks.1";
    private static readonly ConditionalWeakTable<SaveCustomData, WorldBlockFile> files = new();
    private readonly List<Func<byte[]>> sources = new();
    private FileStream input;
    private long start, length;
    internal static WorldBlockFile Find(SaveCustomData data) => data != null && files.TryGetValue(data, out var file) ? file : null;

    /// <summary>只在正式文件保存中收集。内存导出始终自包含。</summary>
    internal static WorldBlockFile Begin(SaveCustomData data)
    {
        files.Remove(data);
        data.set(Key, false);
        if (!PersonPages.SavingFile) return null;
        var file = new WorldBlockFile();
        files.Add(data, file);
        return file;
    }

    internal long Add(int size, Func<byte[]> read)
    {
        long offset = length;
        length += size;
        sources.Add(read);
        return offset;
    }

    /// <summary>只按顺序复制本次快照引用的块，支持原子替换原存档。</summary>
    internal static void Append(SaveCustomData data, string path)
    {
        var file = Find(data);
        if (file == null || file.sources.Count == 0) return;
        using var sink = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
        using var writer = new BinaryWriter(sink);
        long offset = sink.Position;
        foreach (var read in file.sources) writer.Write(read());
        if (sink.Position - offset != file.length) throw new InvalidDataException("附加卷大小不符");
        writer.Write(offset);
        writer.Write(Signature);
        files.Remove(data);
    }

    /// <summary>先定位块目录。文件句柄绑定到这一代，覆盖存档后仍能读旧卷。</summary>
    internal static long Prepare(SaveCustomData data, string folder)
    {
        data.get(Key, out bool present, false);
        if (!present) return 0;
        var file = new WorldBlockFile { input = new FileStream(Path.Combine(folder, "map.wbox"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete) };
        try
        {
            using var reader = new BinaryReader(file.input, System.Text.Encoding.UTF8, true);
            file.input.Seek(-16, SeekOrigin.End);
            file.start = reader.ReadInt64();
            file.length = file.input.Length - 16 - file.start;
            if (reader.ReadInt64() != Signature || file.start <= 0 || file.length <= 0) throw new InvalidDataException("附加卷尾标损坏");
            files.Remove(data);
            files.Add(data, file);
            return file.start;
        }
        catch { file.Dispose(); throw; }
    }

    internal void Validate(long offset, int size)
    {
        if (offset < 0 || size <= 0 || offset > length - size) throw new InvalidDataException("附加卷越界");
    }

    internal void Mark(SaveCustomData data) => data.set(Key, length > 0);

    internal byte[] Read(long offset, int size, byte[] digest)
    {
        Validate(offset, size);
        var bytes = new byte[size];
        lock (this)
        {
            if (input == null) throw new OperationCanceledException("原世界已关闭");
            input.Position = start + offset;
            int read = 0;
            while (read < size)
            {
                int n = input.Read(bytes, read, size - read);
                if (n == 0) throw new EndOfStreamException();
                read += n;
            }
        }
        if (!PersonPages.Checksum(bytes).SequenceEqual(digest)) throw new InvalidDataException("附加卷校验失败");
        return bytes;
    }

    public void Dispose()
    {
        lock (this) { input?.Dispose(); input = null; }
    }
}
