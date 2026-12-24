using System;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>从正式时刻表冻结首尾位置、成员与放行顺序，供目录和离线绘图共同使用。</summary>
internal sealed class CastPicture
{
    internal readonly struct Place(Vector3 start, Vector3 end, int delay, int member, int turn)
    {
        internal readonly Vector3 Start = start, End = end;
        internal readonly int Delay = delay, Member = member, Turn = turn;
    }

    internal readonly Place[] Slots;
    internal readonly int[] Numbers;
    internal readonly SpellGesture[] Gestures;
    internal readonly int Releases;
    internal readonly bool Distributes;
    internal readonly SpellFlightRoute[] Path;

    internal CastPicture(SpellRecipe recipe)
    {
        var formation = recipe.Arrangement;
        var swarm = recipe.Swarm;
        Path = swarm?.Path is { Length: > 0 } path ? (SpellFlightRoute[])path.Clone() : [];
        Slots = new Place[formation.Slots.Length];
        Numbers = new int[1 + (recipe.Companions?.Length ?? 0)];
        Gestures = new SpellGesture[Numbers.Length];
        for (int i = 0; i < Slots.Length; i++)
        {
            var slot = formation.Slots[i];
            int kind = recipe.CastOrder?[i] ?? 0;
            var member = recipe.MemberAt(i);
            Numbers[kind]++;
            Gestures[kind] = member.Gesture;
            Distributes |= member.Swarm?.Distribute == true;
            if (i == 0 || slot.Delay != Slots[i-1].Delay) Releases++;
            var start = new Vector3(slot.Side, slot.Forward, 0);
            var end = start;
            if (swarm != null)
            {
                int index = formation.FirstSlot + i;
                start = swarm.Offset(index,0,Vector2.up);
                end = swarm.Offset(index,.15f + swarm.Shift*.001f,Vector2.up);
            }
            Slots[i] = new Place(start,end,slot.Delay,kind,slot.Turn);
        }
    }
}
