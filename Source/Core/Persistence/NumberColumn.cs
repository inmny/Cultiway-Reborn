using System;
using System.IO;

namespace Cultiway.Core.Persistence;

/// <summary>连续数值列按最小值和有效位宽写入。人物页与旧卷共用，小范围编号无需四字节。</summary>
internal static class NumberColumn
{
    /// <summary>只在封卷或存档时执行，原有的只读切片仍可供查询。</summary>
    internal static void Write(BinaryWriter output, int[] values)
    {
        int min = values[0], max = min;
        foreach (int value in values)
        {
            if (value < min) min = value;
            if (value > max) max = value;
        }
        int bits = 0;
        for (uint range = (uint)((long)max - min); range != 0; range >>= 1) bits++;
        output.Write(min);
        output.Write((byte)bits);
        if (bits == 0) return;
        var bytes = new byte[(values.Length * bits + 7) / 8];
        int cursor = 0, used = 0;
        ulong word = 0;
        foreach (int value in values)
        {
            word |= (ulong)((long)value - min) << used;
            used += bits;
            while (used >= 8)
            {
                bytes[cursor++] = (byte)word;
                word >>= 8;
                used -= 8;
            }
        }
        if (used != 0) bytes[cursor] = (byte)word;
        output.Write(bytes);
    }

    /// <summary>单段最多一页，旧卷损坏时拒绝产生越界的编号。</summary>
    internal static int[] Read(BinaryReader input, int count)
    {
        int min = input.ReadInt32(), bits = input.ReadByte();
        if (bits > 32 || count < 1 || count > PersonPages.Width) throw new InvalidDataException("数值页损坏");
        int size = (bits * count + 7) / 8;
        var bytes = input.ReadBytes(size);
        if (bytes.Length != size) throw new EndOfStreamException();
        var values = new int[count];
        int cursor = 0, used = 0;
        ulong word = 0, mask = (1UL << bits) - 1;
        for (int i = 0; i < count; i++)
        {
            while (used < bits)
            {
                word |= (ulong)bytes[cursor++] << used;
                used += 8;
            }
            values[i] = checked((int)(min + (long)(word & mask)));
            word >>= bits;
            used -= bits;
        }
        return values;
    }
}
