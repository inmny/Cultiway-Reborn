// Copyright (c) Ullrich Praetz - https://github.com/friflo. All rights reserved.
// See LICENSE file in the project root for full license information.

using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Friflo.Engine.ECS.Utils;

/// <summary>按值复制的类型集合。保留 0 号位，支持 1 至 1024 号类型。</summary>
[StructLayout(LayoutKind.Explicit)]
public unsafe partial struct BitSet
{
    /// <summary>组件和标签各自可注册的最大编号。</summary>
    public const int MaxIndex = 1024;

    // 前四个字仍走展开的快速路径。高位随结构体复制，不共享数组，也不在修改时分配对象。
    [FieldOffset(0)] private fixed long words[MaxIndex / 64 + 1];
    [FieldOffset(0)] internal long l0;
    [FieldOffset(8)] private long l1;
    [FieldOffset(16)] private long l2;
    [FieldOffset(24)] private long l3;
    [FieldOffset((MaxIndex / 64 + 1) * sizeof(long))] private int lastHighWord;

    [FieldOffset((MaxIndex / 64 + 1) * sizeof(long) + sizeof(int))] private int firstHighWord;

    public readonly BitSetEnumerator GetEnumerator() => new BitSetEnumerator(this);
    internal readonly int FirstHighWord => firstHighWord;
    internal readonly int LastWord => lastHighWord == 0 ? 3 : lastHighWord;
    internal readonly long Word(int slot) {
        if ((uint)slot > MaxIndex / 64) throw new ArgumentOutOfRangeException(nameof(slot));
        return words[slot];
    }

    public BitSet(int[] indices) : this() {
        foreach (var index in indices) SetBit(index);
    }

    public readonly override string ToString() {
        int end = LastWord;
        while (end > 0 && words[end] == 0) end--;
        var text = new StringBuilder(l0.ToString("x16"));
        for (int i = 1; i <= end; i++) text.Append(' ').Append(words[i].ToString("x16"));
        return text.ToString();
    }

    public readonly int HashCode() {
        long hash = l0 ^ (l1 * 31) ^ (l2 * 131) ^ (l3 * 521);
        for (int i = 4; i <= lastHighWord; i++) hash = unchecked(hash * 31 + words[i]);
        return unchecked((int)hash ^ (int)(hash >> 32));
    }

    public void SetBit(int index) {
        if ((uint)index > MaxIndex) throw new ArgumentOutOfRangeException(nameof(index));
        int slot = index >> 6;
        words[slot] |= 1L << (index & 63);
        if (slot >= 4) IncludeRange(slot, slot);
    }

    public void ClearBit(int index) {
        if ((uint)index > MaxIndex) throw new ArgumentOutOfRangeException(nameof(index));
        int slot = index >> 6;
        words[slot] &= ~(1L << (index & 63));
        if (slot >= 4 && (slot == firstHighWord || slot == lastHighWord)) Trim();
    }

    public readonly bool Has(int index) {
        if ((uint)index > MaxIndex) throw new ArgumentOutOfRangeException(nameof(index));
        return (words[index >> 6] & (1L << (index & 63))) != 0;
    }

    // 高编号也常集中在一个字中。跳过前后的空字，单个高位查询只检查一个字。
    private void IncludeRange(int first, int last) {
        if (firstHighWord == 0 || first < firstHighWord) firstHighWord = first;
        if (last > lastHighWord) lastHighWord = last;
    }

    private void Trim() {
        if (lastHighWord == 0) return;
        while (lastHighWord >= firstHighWord && words[lastHighWord] == 0) lastHighWord--;
        if (lastHighWord < firstHighWord) {
            firstHighWord = lastHighWord = 0;
            return;
        }
        while (words[firstHighWord] == 0) firstHighWord++;
    }

    internal readonly bool IsDefault() => (l0 | l1 | l2 | l3) == 0 && lastHighWord == 0;

    internal readonly bool Equals(in BitSet other) {
        if (l0 != other.l0 || l1 != other.l1 || l2 != other.l2 || l3 != other.l3 ||
            lastHighWord != other.lastHighWord) return false;
        for (int i = 4; i <= lastHighWord; i++) {
            if (words[i] != other.words[i]) return false;
        }
        return true;
    }

    public readonly int GetBitCount() {
        int count = NumberOfSetBits(l0) + NumberOfSetBits(l1) + NumberOfSetBits(l2) + NumberOfSetBits(l3);
        for (int i = 4; i <= lastHighWord; i++) count += NumberOfSetBits(words[i]);
        return count;
    }

    public readonly bool HasAll(in BitSet bitSet) {
        if ((l0 & bitSet.l0) != bitSet.l0 || (l1 & bitSet.l1) != bitSet.l1 ||
            (l2 & bitSet.l2) != bitSet.l2 || (l3 & bitSet.l3) != bitSet.l3) return false;
        if (bitSet.lastHighWord == 0) return true;
        if (lastHighWord < bitSet.lastHighWord || firstHighWord > bitSet.firstHighWord) return false;
        for (int i = bitSet.firstHighWord; i <= bitSet.lastHighWord; i++) {
            if ((words[i] & bitSet.words[i]) != bitSet.words[i]) return false;
        }
        return true;
    }

    public readonly bool HasAny(in BitSet bitSet) {
        if (((l0 & bitSet.l0) | (l1 & bitSet.l1) | (l2 & bitSet.l2) | (l3 & bitSet.l3)) != 0) return true;
        if (lastHighWord == 0 || bitSet.lastHighWord == 0) return false;
        int end = Math.Min(lastHighWord, bitSet.lastHighWord);
        for (int i = Math.Max(firstHighWord, bitSet.firstHighWord); i <= end; i++) {
            if ((words[i] & bitSet.words[i]) != 0) return true;
        }
        return false;
    }

    internal void Add(in BitSet right) {
        l0 |= right.l0;
        l1 |= right.l1;
        l2 |= right.l2;
        l3 |= right.l3;
        if (right.lastHighWord == 0) return;
        for (int i = right.firstHighWord; i <= right.lastHighWord; i++) words[i] |= right.words[i];
        IncludeRange(right.firstHighWord, right.lastHighWord);
    }

    internal void Remove(in BitSet right) {
        l0 &= ~right.l0;
        l1 &= ~right.l1;
        l2 &= ~right.l2;
        l3 &= ~right.l3;
        if (lastHighWord == 0 || right.lastHighWord == 0) return;
        for (int i = right.firstHighWord; i <= right.lastHighWord; i++) words[i] &= ~right.words[i];
        Trim();
    }

    internal static BitSet Add(in BitSet left, in BitSet right) {
        var result = left;
        result.Add(right);
        return result;
    }

    internal static BitSet Remove(in BitSet left, in BitSet right) {
        var result = left;
        result.Remove(right);
        return result;
    }

    internal static BitSet Added(in BitSet left, in BitSet right) => Remove(right, left);
    internal static BitSet Removed(in BitSet left, in BitSet right) => Remove(left, right);

    internal static BitSet Changed(in BitSet left, in BitSet right) {
        var result = new BitSet { lastHighWord = Math.Max(left.lastHighWord, right.lastHighWord) };
        for (int i = 0; i <= result.LastWord; i++) result.words[i] = left.words[i] ^ right.words[i];
        if (result.lastHighWord > 0) {
            result.firstHighWord = 4;
            result.Trim();
        }
        return result;
    }

    internal static BitSet Intersect(in BitSet left, in BitSet right) {
        var result = new BitSet {
            l0 = left.l0 & right.l0, l1 = left.l1 & right.l1,
            l2 = left.l2 & right.l2, l3 = left.l3 & right.l3,
            lastHighWord = Math.Min(left.lastHighWord, right.lastHighWord)
        };
        for (int i = 4; i <= result.lastHighWord; i++) result.words[i] = left.words[i] & right.words[i];
        if (result.lastHighWord > 0) {
            result.firstHighWord = 4;
            result.Trim();
        }
        return result;
    }
}
