#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using FirstPerson.Core;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    /// <summary>绘制室内人物时使用的房间，供当前人物查到实际座位。</summary>
    [ThreadStatic] private static Interior visitorSeatRoom;

    /// <summary>读取零级方院的院坪、廊道和后厅台阶。家具和墙顶不供访客站立。</summary>
    /// <param name="room">给出房间边界。</param>
    /// <param name="shell">布置完成的内模。</param>
    /// <returns>只含落脚表面的地面网格。</returns>
    private static ColumnField BuildVisitorGround(Interior room, MeshInstance shell)
    {
        MeshModel model = shell.Model;
        if (model.Name != EasternHall0ModelName) return null;

        ulong hidden = ulong.MaxValue;
        for (int i = 0; i < model.Parts.Length; i++)
        {
            string part = model.Parts[i].Name;
            if (part is "courtyard_ground" or "front_gate_foundation" or "front_gate_inner_ramp" or
                "rear_hall_podium" or "rear_hall_court_step" or "rear_hall_board_floor" ||
                part.StartsWith("gallery_", StringComparison.Ordinal) && part.EndsWith("_deck", StringComparison.Ordinal))
                hidden &= ~(1UL << i);
        }

        ColumnField ground = ColumnField.Empty(room.MinX, room.MinY, room.MaxX, room.MaxY, 0.05f);
        ground.Add(model, shell.Position, shell.Basis, hidden);
        return ground.Finish();
    }

    /// <summary>把访客也接到玩家所用的实际座高和地席坐姿。</summary>
    /// <param name="assembly">本机的 Worldfall 程序集。</param>
    /// <param name="house">原生室内场景类型。</param>
    /// <param name="harmony">室内补丁组。</param>
    private static void InstallVisitorSeats(Assembly assembly, Type house, Harmony harmony)
    {
        Type people = assembly.GetType("FirstPerson.People");
        harmony.Patch(AccessTools.Method(house, "DrawWalkers"), prefix: Hook(nameof(EnterVisitorSeatRoom)),
            finalizer: Hook(nameof(LeaveVisitorSeatRoom)));
        harmony.Patch(AccessTools.Method(people, "AddMesh"), transpiler: Hook(nameof(UseVisitorSeatPose)));
    }

    /// <summary>让当前这批访客从自己的房间选取座位。</summary>
    /// <param name="__instance">正在绘制人物的室内场景。</param>
    /// <param name="__state">上一次绘制使用的房间。</param>
    private static void EnterVisitorSeatRoom(object __instance, out Interior __state)
    {
        __state = visitorSeatRoom;
        visitorSeatRoom = TryHallInteraction(__instance, out Interior room, out _) ? room : null;
    }

    /// <summary>完成当前房间的绘制后恢复原有房间。</summary>
    /// <param name="__state">进入本次绘制前的房间。</param>
    private static void LeaveVisitorSeatRoom(Interior __state) => visitorSeatRoom = __state;

    /// <summary>在原生骨架应用动作前写入访客的实际坐姿。</summary>
    /// <param name="instructions">人物绘制的原始指令。</param>
    /// <param name="__originalMethod">提供人物坐标和坐下程度的原生方法。</param>
    private static IEnumerable<CodeInstruction> UseVisitorSeatPose(IEnumerable<CodeInstruction> instructions,
        MethodBase __originalMethod)
    {
        MethodInfo noteRest = AccessTools.Method(__originalMethod.DeclaringType, "NoteRest");
        List<CodeInstruction> code = new(instructions);
        int finish = code.FindIndex(instruction => instruction.Calls(noteRest));
        if (finish < 1 || code[finish - 1].opcode != OpCodes.Ldloca && code[finish - 1].opcode != OpCodes.Ldloca_S)
            throw new InvalidOperationException("找不到 Worldfall 人物坐姿写入点。");

        ParameterInfo[] parameters = __originalMethod.GetParameters();
        byte Argument(string name) => (byte)Array.FindIndex(parameters, parameter => parameter.Name == name);
        CodeInstruction rest = code[finish - 1];
        code.InsertRange(finish,
        [
            new CodeInstruction(rest.opcode, rest.operand).MoveLabelsFrom(code[finish]),
            new CodeInstruction(OpCodes.Ldarg_S, Argument("x")),
            new CodeInstruction(OpCodes.Ldarg_S, Argument("y")),
            new CodeInstruction(OpCodes.Ldarga_S, Argument("z")),
            new CodeInstruction(OpCodes.Ldarga_S, Argument("sit")),
            new CodeInstruction(OpCodes.Ldarg_S, Argument("lie")),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(FitVisitorSeat)))
        ]);
        return code;
    }

    /// <summary>把人物脚下对准实际地面，让椅面托住身体，地席使用盘坐。</summary>
    /// <param name="rest">接下来应用到人物的姿势。</param>
    /// <param name="x">访客横向位置。</param>
    /// <param name="y">访客纵向位置。</param>
    /// <param name="z">原生访客脚下高度。</param>
    /// <param name="sit">原生访客坐下的程度。</param>
    /// <param name="lie">原生访客躺下的程度。</param>
    private static void FitVisitorSeat(ref RestPose rest, float x, float y, ref float z, ref float sit, float lie)
    {
        Interior room = visitorSeatRoom;
        if (room == null || lie > 0f || !RoomInteractions.TryGetValue(room, out RoomInteraction interaction)) return;
        if (sit <= 0f)
        {
            // 原生访客以楼层平面为准，后厅实际铺板高过院坪。
            if (interaction.VisitorGround?.TopAt(x, y, float.PositiveInfinity, out float ground, out _) == true)
                z = Mathf.Max(z, ground);
            return;
        }

        int match = -1;
        float closest = 0.15f * 0.15f;
        for (int i = 0; i < interaction.SeatTops.Count; i++)
        {
            float[] place = room.Spots[interaction.FirstSeat + i];
            if (Mathf.Abs(place[4] - z) > 0.60f) continue;
            float dx = place[0] - x, dy = place[1] - y;
            float distance = dx * dx + dy * dy;
            if (distance >= closest) continue;
            closest = distance;
            match = i;
        }
        if (match < 0) return;

        int spot = interaction.FirstSeat + match;
        float[] seat = room.Spots[spot];
        RestStyle style = spot < interaction.FirstCushion ? RestStyle.Seat : RestStyle.CrossLegged;
        rest = RestPose.Of(style, sit, seat[2] * Mathf.Deg2Rad, interaction.SeatTops[match] - seat[4]);
        z = Mathf.Lerp(z, seat[4], sit);
        sit = 0f;
    }
}
#endif
