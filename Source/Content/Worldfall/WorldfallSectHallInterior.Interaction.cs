#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using FirstPerson.Core;
using HarmonyLib;
using strings;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    private const float HallGateStandOff = 0.42f;
    private static readonly ConditionalWeakTable<Interior, RoomInteraction> RoomInteractions = new();
    private static Func<KeyCode, bool> usePressed;
    private static Func<KeyCode, bool> useHeld;
    private static Func<bool> isTyping;
    private static FieldInfo houseEye;
    private static MethodInfo playDoor;
    /// <summary>从正门使用原生退出流程回到军营外。</summary>
    private static Action<FirstPerson.WorldBoxMod> leaveRoom;
    /// <summary>读取原生座位、玩家坐姿和访客避让位置。</summary>
    private static FieldInfo restSeatSpot, restSeatAt, currentRestSeat, currentRestStyle, playerRoom, roomWalkerSeat;
    /// <summary>取得正在控制角色的原生游戏控制器。</summary>
    private static Func<FirstPerson.WorldBoxMod> hallPlayer;

    private sealed class RoomInteraction
    {
        internal float[] Floors;
        internal int FirstSeat;
        /// <summary>修炼室坐垫从这个位置起登记在原生座位表里。</summary>
        internal int FirstCushion;
        internal readonly List<float> SeatTops = new();
        internal readonly List<BalconyDoor> Doors = new();
        /// <summary>从首层起逐层记录环廊和墙线。</summary>
        internal GalleryPlan[] Galleries;
        /// <summary>地面网格，供在抬高的后厅走动的访客落脚。</summary>
        internal ColumnField VisitorGround;
        /// <summary>单独绘制的活动门窗与水面。</summary>
        internal MeshInstance Leaves;
        internal Bounds[] Walls;
        /// <summary>军营正门及它对应的透景开口。</summary>
        internal BalconyDoor Gate;
        internal LightWindow? GateView;
        /// <summary>按住军营正门交互键的时间。松手时短按开关，长按离开。</summary>
        internal float GateUseAt = -1f;
        /// <summary>上一帧仍在操作正门时，才延续这次长按。</summary>
        internal int GateUseFrame = -1;
    }

    private sealed class BalconyDoor
    {
        internal Vector2 Center;
        internal Vector2 Normal;
        internal float Floor;
        internal float HalfWidth;
        internal float Height;
        internal int West;
        internal int East;
        internal float WestYaw;
        internal float EastYaw;
        /// <summary>高窗沿用门扇的转轴和开合动作，窗台承担行走阻挡。</summary>
        internal bool IsWindow;
        internal bool Open;
        internal float Opening;
    }

    /// <summary>接入内模的门窗、座位与行走交互。</summary>
    /// <param name="assembly">Worldfall 程序集。</param>
    /// <param name="house">原生第一人称室内类型。</param>
    /// <param name="harmony">现有模型补丁组。</param>
    /// <param name="hasGroundRoom">是否已加载有地面交互的内模。</param>
    private static void InstallRoomInteraction(Assembly assembly, Type house, Harmony harmony, bool hasGroundRoom)
    {
        if (!hasGroundRoom &&
            model?.Info("cultiway_doors") == null &&
            model?.Info("cultiway_casements") == null &&
            model?.Info("cultiway_seats") == null && model?.Info("cultiway_cushions") == null) return;
        Type world = typeof(FirstPerson.WorldBoxMod);
        Type floors = assembly.GetType("FirstPerson.RoomFloors");
        houseEye = AccessTools.Field(house, "Eye");
        roomBodyHeight = (Func<float>)AccessTools.PropertyGetter(floors, "BodyForTest").CreateDelegate(typeof(Func<float>));
        Type input = assembly.GetType("FirstPerson.PlayInput");
        usePressed = (Func<KeyCode, bool>)AccessTools.Method(input, "GetKeyDown",
            [typeof(KeyCode)]).CreateDelegate(typeof(Func<KeyCode, bool>));
        useHeld = (Func<KeyCode, bool>)AccessTools.Method(input, "GetKey",
            [typeof(KeyCode)]).CreateDelegate(typeof(Func<KeyCode, bool>));
        isTyping = (Func<bool>)AccessTools.Method(world, "IsTyping").CreateDelegate(typeof(Func<bool>));
        playDoor = AccessTools.Method(assembly.GetType("FirstPerson.FirstPersonAudio"), "PlayDoor", Type.EmptyTypes);
        leaveRoom = (Action<FirstPerson.WorldBoxMod>)AccessTools.Method(world, "ExitHouse", Type.EmptyTypes)
            .CreateDelegate(typeof(Action<FirstPerson.WorldBoxMod>));

        harmony.Patch(AccessTools.Method(world, "RoomDoorPrompt"), prefix: Hook(nameof(BalconyDoorPrompt)));
        harmony.Patch(AccessTools.Method(house, "Collect"), postfix: Hook(nameof(DrawBalconyDoors)));
        harmony.Patch(AccessTools.Method(house, "Free"), postfix: Hook(nameof(KeepHallWallsAndDoorsSolid)));
        if (LinkedRooms.Count > 0)
            harmony.Patch(AccessTools.Method(typeof(RoomFloor), nameof(RoomFloor.Build)),
                transpiler: Hook(nameof(FitLinkedRoomColumns)));
        harmony.Patch(AccessTools.Method(house, "OnYourFloor"), postfix: Hook(nameof(UseHallFloor)));
        harmony.Patch(AccessTools.Method(assembly.GetType("FirstPerson.Seats"), "Chair"), transpiler: Hook(nameof(FitHallChairs)));
        harmony.Patch(AccessTools.Method(floors, "Climbs"), prefix: Hook(nameof(UseHallDividersOnGroundFloor)));
        harmony.Patch(AccessTools.Method(world, "PoseCamera"), postfix: Hook(nameof(KeepSeatedCameraInside)));
        harmony.Patch(AccessTools.Method(world, "RoomBlocked"), postfix: Hook(nameof(KeepRoomCameraInside)));
        InstallHallCushionPose(assembly, harmony);
        InstallVisitorSeats(assembly, house, harmony);
    }

    private static float Number(string value) => float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static float[] HallFloors(MeshModel roomModel) => Array.ConvertAll(
        roomModel.Info("cultiway_storeys").Split(','), value => Number(value) / RoomModelScale);

    private static int HallFloor(float[] floors, float z)
    {
        for (int i = floors.Length - 1; i > 0; i--)
            if (z >= floors[i] - 0.08f) return i;
        return 0;
    }

    // CabinBuilder reuses the same 7:4 conversion for its windows, lamps and floor bounds.
    private static Vec3 RoomPoint(Vec3 origin, string[] fields, int index) => origin +
        new Vec3(Number(fields[index]), Number(fields[index + 1]), Number(fields[index + 2])) * (1f / RoomModelScale);

    private static void SetUpRoomInteraction(Interior room, MeshModel roomModel)
    {
        RoomInteraction interaction = new() { Floors = HallFloors(roomModel), FirstSeat = room.Spots.Count };
        MeshInstance shell = room.Meshes[0];
        interaction.VisitorGround = BuildVisitorGround(room, shell);
        interaction.Walls = ReadHallWalls(shell);
        interaction.GateView = ReadRoomGate(shell);
        AddHallSeatSpots(room, interaction, roomModel.Info("cultiway_seats"), false);
        AddHallCushions(room, interaction);

        ulong drawingOnly = AddRoomOpenings(room, roomModel, interaction, false) |
                            AddRoomOpenings(room, roomModel, interaction, true);
        if (roomModel.Info("cultiway_gallery_plan") is string galleryPlan)
        {
            string[] storeys = galleryPlan.Split('|');
            interaction.Galleries = new GalleryPlan[storeys.Length];
            for (int i = 0; i < storeys.Length; i++)
                interaction.Galleries[i] = new GalleryPlan(storeys[i], interaction.Doors[i].Center);
        }
        if (roomModel.Info("cultiway_water_surface_part") is string water)
        {
            int part = roomModel.PartIndex(water);
            if (part is >= 0 and < 64) drawingOnly |= 1UL << part;
        }
        if (drawingOnly != 0)
        {
            // 行走只读取固定网格，活动门窗与水面在绘制时单独加入。
            shell.Hidden |= drawingOnly;
            interaction.Leaves = shell.Copy();
            interaction.Leaves.Hidden = ~drawingOnly;
            interaction.Leaves.EnsurePose();
            PoseBalconyDoors(interaction, 0f);
        }
        RoomInteractions.Add(room, interaction);
    }

    /// <summary>登记模型上的门扇或窗扇，供同一套开合动作绘制。</summary>
    /// <param name="room">当前室内。</param>
    /// <param name="roomModel">标有开口和转轴的模型。</param>
    /// <param name="interaction">当前室内的交互数据。</param>
    /// <param name="isWindow">读取窗扇记录时为真。</param>
    /// <returns>要从固定模型中隐藏的活动部件。</returns>
    private static ulong AddRoomOpenings(Interior room, MeshModel roomModel, RoomInteraction interaction, bool isWindow)
    {
        string records = roomModel.Info(isWindow ? "cultiway_casements" : "cultiway_doors");
        if (records == null) return 0;

        Vec3 origin = room.Meshes[0].Position;
        ulong leaves = 0;
        foreach (string record in records.Split('|'))
        {
            string[] fields = record.Split(',');
            Vec3 sill = RoomPoint(origin, fields, 3);
            BalconyDoor door = new()
            {
                Center = new Vector2(sill.X, sill.Y), Floor = sill.Z,
                Normal = new Vector2(Number(fields[6]), Number(fields[7])),
                HalfWidth = Number(fields[8]) / (2f * RoomModelScale), Height = Number(fields[9]) / RoomModelScale,
                West = roomModel.PartIndex(fields[1]), East = fields[2].Length == 0 ? -1 : roomModel.PartIndex(fields[2]),
                WestYaw = Number(fields[10]) * Mathf.Deg2Rad, EastYaw = Number(fields[11]) * Mathf.Deg2Rad,
                IsWindow = isWindow, Open = fields[12] == "1"
            };
            door.Opening = door.Open ? 1f : 0f;
            leaves |= 1UL << door.West;
            if (door.East >= 0) leaves |= 1UL << door.East;
            interaction.Doors.Add(door);
            if (!isWindow && fields[0] == "front_gate" && interaction.GateView.HasValue) interaction.Gate = door;
        }
        return leaves;
    }

    /// <summary>把模型标好的椅面或坐垫加入原生座位表。</summary>
    /// <param name="room">大殿室内。</param>
    /// <param name="interaction">当前室内的座位和门信息。</param>
    /// <param name="records">模型记录的座面和接近位置。</param>
    /// <param name="cushion">盘腿坐时以坐垫表面支撑整个人物。</param>
    private static void AddHallSeatSpots(Interior room, RoomInteraction interaction, string records, bool cushion)
    {
        if (records == null) return;
        Vec3 origin = room.Meshes[0].Position;
        foreach (string record in records.Split('|'))
        {
            string[] fields = record.Split(',');
            Vec3 seat = RoomPoint(origin, fields, 1);
            float floor = cushion ? seat.Z : origin.Z + Number(fields[7]) / RoomModelScale;
            room.Spots.Add([seat.X, seat.Y, Number(fields[4]), 1f, floor]);
            interaction.SeatTops.Add(seat.Z);
        }
    }

    /// <summary>记录三楼的坐垫，统一使用原生座位的靠近、占用和起身规则。</summary>
    /// <param name="room">大殿室内。</param>
    /// <param name="interaction">当前室内的座位和门信息。</param>
    private static void AddHallCushions(Interior room, RoomInteraction interaction)
    {
        interaction.FirstCushion = room.Spots.Count;
        AddHallSeatSpots(room, interaction, room.Meshes[0].Model.Info("cultiway_cushions"), true);
    }

    /// <summary>接入原生盘腿坐姿和座位占用。</summary>
    /// <param name="assembly">当前使用的 Worldfall。</param>
    /// <param name="harmony">大殿使用的补丁组。</param>
    private static void InstallHallCushionPose(Assembly assembly, Harmony harmony)
    {
        Type seat = assembly.GetType("FirstPerson.RestSeat");
        restSeatSpot = AccessTools.Field(seat, "Spot");
        restSeatAt = AccessTools.Field(seat, "At");
        roomWalkerSeat = AccessTools.Field(assembly.GetType("FirstPerson.RoomWalkers"), "YouSeat");
        Type world = typeof(FirstPerson.WorldBoxMod);
        currentRestSeat = AccessTools.Field(world, "_poseSeat");
        currentRestStyle = AccessTools.Field(world, "_pose");
        playerRoom = AccessTools.Field(world, "Interior");
        hallPlayer = (Func<FirstPerson.WorldBoxMod>)AccessTools.PropertyGetter(world, "Instance").CreateDelegate(typeof(Func<FirstPerson.WorldBoxMod>));
        harmony.Patch(AccessTools.Method(world, "Begin", [typeof(RestStyle), seat]), prefix: Hook(nameof(UseHallCushionPose)));
        harmony.Patch(AccessTools.Method(assembly.GetType("FirstPerson.HouseInterior"), "Collect"),
            prefix: Hook(nameof(ReserveHallCushion)), postfix: Hook(nameof(RestoreRoomWalkerSeat)));
    }

    /// <summary>判断原生选中的位置是不是这座大殿的坐垫。</summary>
    /// <param name="house">当前使用的房间控制器。</param>
    /// <param name="seat">原生选中的座位。</param>
    /// <returns>选中修炼室坐垫时为真。</returns>
    private static bool IsHallCushion(object house, object seat)
    {
        if (!TryHallInteraction(house, out _, out RoomInteraction interaction)) return false;
        int spot = (int)restSeatSpot.GetValue(seat);
        return spot >= interaction.FirstCushion && spot < interaction.FirstSeat + interaction.SeatTops.Count;
    }

    /// <summary>坐垫沿用原生落座流程，坐姿改为盘腿。</summary>
    /// <param name="___Interior">当前房间控制器。</param>
    /// <param name="seat">原生选中的座位。</param>
    /// <param name="style">即将开始的原生坐姿。</param>
    private static void UseHallCushionPose(object ___Interior, object seat, ref RestStyle style)
    {
        if (style == RestStyle.Seat && IsHallCushion(___Interior, seat)) style = RestStyle.CrossLegged;
    }

    /// <summary>在室内访客选座期间，临时登记玩家已经占用的坐垫。</summary>
    /// <param name="__instance">当前处理的房间控制器。</param>
    /// <param name="__state">占座前访客看到的原生位置。</param>
    private static void ReserveHallCushion(object __instance, out (bool Changed, object Previous) __state)
    {
        __state = default;
        FirstPerson.WorldBoxMod world = hallPlayer();
        if (world == null || !ReferenceEquals(playerRoom.GetValue(world), __instance)) return;
        __state = ReserveHallCushionFor(world, __instance);
    }

    /// <summary>让访客跳过有人盘腿坐着的垫子。</summary>
    /// <param name="world">持有玩家坐姿的游戏控制器。</param>
    /// <param name="house">玩家所在的室内。</param>
    /// <returns>是否登记了坐垫，以及登记前的原生位置。</returns>
    private static (bool Changed, object Previous) ReserveHallCushionFor(FirstPerson.WorldBoxMod world, object house)
    {
        if ((RestStyle)currentRestStyle.GetValue(world) != RestStyle.CrossLegged) return default;
        object seat = currentRestSeat.GetValue(world);
        if (!IsHallCushion(house, seat)) return default;
        object previous = roomWalkerSeat.GetValue(null);
        roomWalkerSeat.SetValue(null, restSeatAt.GetValue(seat));
        return (true, previous);
    }

    /// <summary>访客更新完成后恢复原生的占座位置。</summary>
    /// <param name="__state">占座前访客看到的原生位置。</param>
    private static void RestoreRoomWalkerSeat((bool Changed, object Previous) __state)
    {
        if (__state.Changed) roomWalkerSeat.SetValue(null, __state.Previous);
    }

    private static bool TryHallInteraction(object house, out Interior room, out RoomInteraction interaction)
    {
        room = (Interior)visitedRoom.GetValue(house);
        interaction = null;
        return room != null && RoomInteractions.TryGetValue(room, out interaction);
    }

    private static void UseHallFloor(object __instance, float z, ref bool __result)
    {
        if (__result && TryHallInteraction(__instance, out _, out RoomInteraction interaction))
            __result = HallFloor(interaction.Floors, z) == HallFloor(interaction.Floors, floorHeight());
    }

    private static bool UseHallDividersOnGroundFloor(Interior ____room, ref bool __result)
    {
        // 原生的矩形实体属于一楼玄关，楼上阳台由实际墙和栏杆拦住。
        if (____room == null || !RoomInteractions.TryGetValue(____room, out RoomInteraction interaction) ||
            HallFloor(interaction.Floors, floorHeight()) == 0) return true;
        __result = true;
        return false;
    }

    /// <summary>保留原生座椅搜索，只加上墙体检查，并在原座椅上填写椅面高度。</summary>
    /// <param name="instructions">原生座椅搜索指令。</param>
    /// <param name="__originalMethod">原生座椅搜索方法，用来取得座椅字段。</param>
    /// <returns>继续使用原坐标和朝向的座椅搜索指令。</returns>
    private static IEnumerable<CodeInstruction> FitHallChairs(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        ParameterInfo[] parameters = __originalMethod.GetParameters();
        MethodInfo taken = AccessTools.Method(parameters[0].ParameterType, "SeatTaken");
        Type seat = parameters[3].ParameterType.GetElementType();
        FieldInfo spot = AccessTools.Field(seat, "Spot"), top = AccessTools.Field(seat, "Top"), knee = AccessTools.Field(seat, "Knee");
        List<CodeInstruction> code = new(instructions);
        int occupied = code.FindIndex(instruction => instruction.Calls(taken));
        int height = code.FindIndex(instruction => instruction.StoresField(top));
        if (occupied < 1 || height <= occupied || !code[occupied - 1].IsLdloc())
            throw new InvalidOperationException("找不到 Worldfall 的座椅位置或椅面高度写入点。");

        code.InsertRange(height + 1,
        [
            new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_3), new(OpCodes.Ldfld, spot),
            new(OpCodes.Ldarg_3), new(OpCodes.Ldflda, top), new(OpCodes.Ldarg_3), new(OpCodes.Ldflda, knee),
            new(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(FitHallSeatHeight)))
        ]);
        code.InsertRange(occupied + 1,
        [
            new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1), code[occupied - 1].Clone(),
            new(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(SeatBehindHallWall)))
        ]);
        return code;
    }

    /// <summary>写入实际椅面高度，保留原生选中的位置、朝向和楼层。</summary>
    /// <param name="house">当前室内控制器。</param>
    /// <param name="spot">原生选中的座椅编号。</param>
    /// <param name="top">原生座椅的椅面高度。</param>
    /// <param name="knee">是否按人物膝盖推算椅面高度。</param>
    private static void FitHallSeatHeight(object house, int spot, ref float top, ref bool knee)
    {
        if (!TryHallInteraction(house, out _, out RoomInteraction interaction)) return;
        int index = spot - interaction.FirstSeat;
        if (index < 0 || index >= interaction.SeatTops.Count) return;
        top = interaction.SeatTops[index];
        knee = false;
    }

    private static bool BalconyDoorPrompt(FirstPerson.WorldBoxMod __instance, object ___Interior,
        object ____audio, ref string ___Prompt, ref bool __result)
    {
        if (!TryHallInteraction(___Interior, out _, out RoomInteraction interaction)) return true;
        Vector2 eye = (Vector2)houseEye.GetValue(___Interior);
        ViewState view = __instance.View;
        BalconyDoor door = AimedBalconyDoor(interaction, eye, floorHeight(), view.Z, view.Yaw, view.Pitch);
        if (door != interaction.Gate || door == null) interaction.GateUseAt = -1f;
        if (door == null) return true;

        string prompt = door.IsWindow
            ? "E:" + (door.Open ? "Cultiway.Worldfall.CloseWindow" : "Cultiway.Worldfall.OpenWindow").Localize()
            : door.Open ? "E:Close the door" : "E:Open the door";
        if (door == interaction.Gate)
        {
            ___Prompt = prompt + "|Hold E:Leave";
            UseRoomGate(__instance, interaction, eye, ____audio);
        }
        else
        {
            ___Prompt = prompt;
            if (!isTyping() && usePressed(KeyCode.E)) ToggleRoomDoor(door, eye, ____audio);
        }

        __result = true;
        return false;
    }

    /// <summary>短按开关房间正门，长按从同一个门口离开。</summary>
    /// <param name="world">当前第一人称控制器。</param><param name="interaction">房间的门和交互状态。</param>
    /// <param name="eye">角色脚下的位置。</param><param name="audio">原生播放门响的组件。</param>
    private static void UseRoomGate(FirstPerson.WorldBoxMod world, RoomInteraction interaction, Vector2 eye, object audio)
    {
        if (interaction.GateUseFrame != Time.frameCount - 1) interaction.GateUseAt = -1f;
        interaction.GateUseFrame = Time.frameCount;
        if (isTyping())
        {
            interaction.GateUseAt = -1f;
            return;
        }
        if (usePressed(KeyCode.E))
        {
            interaction.GateUseAt = Time.unscaledTime;
            return;
        }
        if (interaction.GateUseAt < 0f) return;
        if (!useHeld(KeyCode.E))
        {
            interaction.GateUseAt = -1f;
            ToggleRoomDoor(interaction.Gate, eye, audio);
        }
        else if (Time.unscaledTime - interaction.GateUseAt >= 0.45f)
        {
            interaction.GateUseAt = -1f;
            leaveRoom(world);
        }
    }

    /// <summary>开关门窗。角色站在门槛上时先留出合门的空间。</summary>
    /// <param name="door">本次操作的门或窗。</param><param name="eye">角色脚下的位置。</param>
    /// <param name="audio">原生播放门响的组件。</param>
    private static void ToggleRoomDoor(BalconyDoor door, Vector2 eye, object audio)
    {
        if (!door.IsWindow && door.Open && AtDoorSill(door, eye, 0.24f)) return;
        door.Open = !door.Open;
        playDoor.Invoke(audio, null);
    }

    private static BalconyDoor AimedBalconyDoor(RoomInteraction interaction, Vector2 eye, float feet,
        float eyeZ, float yaw, float pitch)
    {
        Vector2 forward = new(Mathf.Cos(yaw), Mathf.Sin(yaw));
        BalconyDoor aimed = null;
        float closest = 1.65f;
        foreach (BalconyDoor door in interaction.Doors)
        {
            float normalDistance = Vector2.Dot(door.Center - eye, door.Normal);
            if (door.IsWindow ? normalDistance >= 0f : Mathf.Abs(feet - door.Floor) > 0.38f) continue;
            float toward = Vector2.Dot(forward, door.Normal);
            if (Mathf.Abs(toward) < 0.25f) continue;
            float distance = normalDistance / toward;
            Vector2 hit = eye + forward * distance;
            if (distance < 0f || distance > closest || !AtDoorSill(door, hit, 0.04f)) continue;
            float height = eyeZ + pitch * distance - door.Floor;
            if (door.IsWindow)
            {
                if (height < 0f || height > door.Height) continue;
                Vector3 start = new(eye.x, eye.y, eyeZ);
                Vector3 end = new(hit.x, hit.y, door.Floor + height);
                if (HallWallTravel(interaction, start, end, Vector3.zero) < 1f) continue;
            }
            else if (height < -0.08f || height > door.Height + 0.18f) continue;
            aimed = door;
            closest = distance;
        }
        return aimed;
    }

    private static bool AtDoorSill(BalconyDoor door, Vector2 point, float margin)
    {
        Vector2 delta = point - door.Center;
        float lateral = delta.x * door.Normal.y - delta.y * door.Normal.x;
        return Mathf.Abs(Vector2.Dot(delta, door.Normal)) <= margin && Mathf.Abs(lateral) <= door.HalfWidth + margin;
    }

    private static void KeepHallWallsAndDoorsSolid(object __instance, Vector2 p, ref bool __result)
    {
        if (!__result || !TryHallInteraction(__instance, out Interior room, out RoomInteraction interaction)) return;
        float feet = floorHeight();
        Vector2 from = (Vector2)houseEye.GetValue(__instance);
        if ((interaction.Galleries == null && IsEasternHallRoom(room) && interaction.Gate is BalconyDoor gate &&
             HallFloor(interaction.Floors, feet) == 0 && EntersGateStandOff(gate, from, p)) ||
            HallWallBlocksBody(interaction, from, p, feet))
        {
            __result = false;
            return;
        }
        foreach (BalconyDoor door in interaction.Doors)
        {
            if (door.IsWindow || Mathf.Abs(feet - door.Floor) > 0.38f || (door.Open && door.Opening >= 0.75f)) continue;
            float before = Vector2.Dot(from - door.Center, door.Normal);
            float after = Vector2.Dot(p - door.Center, door.Normal);
            if (before * after > 0f && Mathf.Abs(before) <= Mathf.Abs(after)) continue;
            bool crossing = before * after < 0f;
            Vector2 at = crossing ? Vector2.LerpUnclamped(from, p, before / (before - after)) : p;
            if (!AtDoorSill(door, at, 0.14f)) continue;
            __result = false;
            return;
        }
    }

    /// <summary>在政厅正门内侧留出门扇活动的距离，已经靠近门槛的人物仍可后退。</summary>
    private static bool EntersGateStandOff(BalconyDoor gate, Vector2 from, Vector2 to)
    {
        Vector2 before = from - gate.Center, after = to - gate.Center;
        float afterDepth = Vector2.Dot(after, gate.Normal);
        if (afterDepth >= HallGateStandOff) return false;
        float beforeDepth = Vector2.Dot(before, gate.Normal);
        if (afterDepth > beforeDepth) return false;

        Vector2 across = new(gate.Normal.y, -gate.Normal.x);
        float halfWidth = gate.HalfWidth + 0.14f;
        float beforeSide = Vector2.Dot(before, across), afterSide = Vector2.Dot(after, across);
        if (beforeDepth >= HallGateStandOff)
        {
            float crossing = (beforeDepth - HallGateStandOff) / (beforeDepth - afterDepth);
            return Mathf.Abs(Mathf.LerpUnclamped(beforeSide, afterSide, crossing)) <= halfWidth ||
                Mathf.Abs(afterSide) <= halfWidth;
        }
        return Mathf.Abs(afterSide) <= halfWidth &&
            (afterDepth < beforeDepth || Mathf.Abs(beforeSide) > halfWidth);
    }

    private static void DrawBalconyDoors(object __instance, List<MeshInstance> meshes, float dt)
    {
        if (!TryHallInteraction(__instance, out Interior room, out RoomInteraction interaction) || interaction.Leaves == null) return;
        MeshInstance shell = room.Meshes[0];
        interaction.Leaves.Palette = shell.Palette;
        interaction.Leaves.SortDepth = shell.SortDepth;
        PoseBalconyDoors(interaction, dt);
        meshes.Add(interaction.Leaves);
    }

    private static void PoseBalconyDoors(RoomInteraction interaction, float dt)
    {
        foreach (BalconyDoor door in interaction.Doors)
        {
            door.Opening = Mathf.MoveTowards(door.Opening, door.Open ? 1f : 0f, dt * 3.6f);
            float fraction = Mathf.SmoothStep(0f, 1f, door.Opening);
            interaction.Leaves.PartRotation[door.West] = DoorRotation(door.WestYaw * fraction);
            if (door.East >= 0) interaction.Leaves.PartRotation[door.East] = DoorRotation(door.EastYaw * fraction);
        }
    }

    private static Mat3 DoorRotation(float yaw)
    {
        float cosine = Mathf.Cos(yaw), sine = Mathf.Sin(yaw);
        return new Mat3(new Vec3(cosine, sine, 0f), new Vec3(-sine, cosine, 0f), new Vec3(0f, 0f, 1f));
    }
}
#endif
