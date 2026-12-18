// Copyright (c) Ullrich Praetz - https://github.com/friflo. All rights reserved.
// See LICENSE file in the project root for full license information.


namespace Friflo.Engine.ECS.Utils;

public struct BitSetEnumerator
{
    private readonly BitSet bits;
    private long lng;
    private int lngPos;
    private int curPos;

    internal BitSetEnumerator(in BitSet bitSet) {
        bits = bitSet;
        lng = bitSet.l0;
    }

    /// <summary>当前置位的类型编号。</summary>
    public readonly int Current => curPos;
    
    // --- IEnumerator
    public void Reset() {
        lng     = bits.l0;
        lngPos  = 0;
        curPos  = 0;
    }
    
    public bool MoveNext()
    {
        while (true)
        {
            if (lng != 0) {
#if NETCOREAPP3_0_OR_GREATER
                var bitPos  = System.Numerics.BitOperations.TrailingZeroCount(lng);
#else
                var bitPos  = BitSet.TrailingZeroCount(lng);
#endif
                lng        ^= 1L << bitPos;
                curPos      = (lngPos << 6) + bitPos;
                return true;
            }
            if (lngPos >= bits.LastWord) return false;
            lngPos = lngPos == 3 ? bits.FirstHighWord : lngPos + 1;
            lng = bits.Word(lngPos);
        }
    }
}
