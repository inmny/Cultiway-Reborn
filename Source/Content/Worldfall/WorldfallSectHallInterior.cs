#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FirstPerson.Core;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

/// <summary>把宗门大殿、东人军营、政厅和码头的实际正门接到 Worldfall 室内。</summary>
internal static partial class WorldfallSectHallInterior
{
    /// <summary>室内独立网格的名称。</summary>
    private const string ModelName = WorldfallMeshes.SectHallFamily + "_interior";
    private const string EasternHall0AssetId = "hall_Cultiway.EasternHuman_0";
    private const string EasternHall0ModelName = "building_cultiway_" + EasternHall0AssetId + "_interior";
    /// <summary>元文化蒙古包的独立内模。</summary>
    private const string YuanHall0ModelName = "building_cultiway_" + EasternHall0AssetId + "_s_yuan_interior";
    /// <summary>东人一级政厅建筑编号。</summary>
    private const string EasternHall1AssetId = "hall_Cultiway.EasternHuman_1";
    /// <summary>一级方院政厅的独立内模。</summary>
    private const string EasternHall1ModelName = "building_cultiway_" + EasternHall1AssetId + "_interior";
    /// <summary>一级元文化蒙古包的独立内模。</summary>
    private const string YuanHall1ModelName = "building_cultiway_" + EasternHall1AssetId + "_s_yuan_interior";
    /// <summary>东人二级政厅建筑编号。</summary>
    private const string EasternHall2AssetId = "hall_Cultiway.EasternHuman_2";
    /// <summary>二级方院政厅的独立内模。</summary>
    private const string EasternHall2ModelName = "building_cultiway_" + EasternHall2AssetId + "_interior";
    /// <summary>二级元文化瓦阁的独立内模。</summary>
    private const string YuanHall2ModelName = "building_cultiway_" + EasternHall2AssetId + "_s_yuan_interior";
    /// <summary>只计算一次每档外观的门槛坐标。</summary>
    private static readonly Dictionary<MeshModel, Vec3?> Sills = new();
    /// <summary>保留每座大殿这次实际绘制的门口，建筑销毁后随之回收。</summary>
    private static readonly ConditionalWeakTable<Building, Doorway> Doors = new();
    /// <summary>室内取色和外景都对应实际进入的那座建筑。</summary>
    private static readonly ConditionalWeakTable<Interior, Building> HallRooms = new();
    /// <summary>门扉使用的材质。不同轮次的外观都有独立门部件。</summary>
    private static readonly string[] DoorSlots = ["door", "window_gold", "gold", "door_lacquer"];
    /// <summary>让原生地面检查容纳多层网格。</summary>
    private static readonly FieldInfo Storeys = AccessTools.Field(typeof(Interior), "Storeys");
    /// <summary>三层室内网格。</summary>
    private static MeshModel model;
    private static MeshModel easternHall0Model;
    /// <summary>已加载的元文化蒙古包内模。</summary>
    private static MeshModel yuanHall0Model;
    /// <summary>已加载的一级方院政厅内模。</summary>
    private static MeshModel easternHall1Model;
    /// <summary>已加载的一级蒙古包内模。</summary>
    private static MeshModel yuanHall1Model;
    /// <summary>已加载的二级方院政厅内模。</summary>
    private static MeshModel easternHall2Model;
    /// <summary>已加载的二级元文化瓦阁内模。</summary>
    private static MeshModel yuanHall2Model;
    /// <summary>原生房间请求对应的建筑和用于显示的名称。</summary>
    private static FieldInfo roomBuilding;
    private static FieldInfo roomName;
    /// <summary>读取角色正在参观的建筑。</summary>
    private static PropertyInfo visitedBuilding;
    /// <summary>记录室内当前持有的附身角色。</summary>
    private static FieldInfo visitor;
    /// <summary>把离开室内的角色放回外侧门前的原生方法。</summary>
    private static MethodInfo placeBody;
    /// <summary>角色在室内实际踩到的高度。</summary>
    private static Func<float> floorHeight;

    /// <summary>外侧正门的真实位置，随模型的朝向和镜像更新。</summary>
    private sealed class Doorway
    {
        /// <summary>门槛在世界内的位置。</summary>
        internal Vec3 Sill;
        /// <summary>面向门外的单位向量。</summary>
        internal Vector2 Outward;
        /// <summary>建筑主体的放置点。</summary>
        internal Vec3 Position;
        /// <summary>建筑主体的方向和大小，用于把阳台视点放回室外。</summary>
        internal Mat3 Basis;
        /// <summary>为同一建筑资产选择当前外观对应的房间。</summary>
        internal MeshModel RoomModel;
        /// <summary>透过门窗看到的前廊或栈桥。</summary>
        internal MeshInstance OutlookGeometry;
    }

    /// <summary>接入原生大厅的进入、室内构造和离开流程。</summary>
    /// <param name="assembly">已核对版本的 Worldfall。</param>
    /// <param name="harmony">现有模型补丁组。</param>
    /// <param name="models">已从资源包加载的网格。</param>
    internal static void Install(Assembly assembly, Harmony harmony, IReadOnlyDictionary<string, MeshModel> models)
    {
        models.TryGetValue(ModelName, out model);
        models.TryGetValue(BarracksModelName, out barracksModel);
        models.TryGetValue(EasternHall0ModelName, out easternHall0Model);
        models.TryGetValue(YuanHall0ModelName, out yuanHall0Model);
        models.TryGetValue(EasternHall1ModelName, out easternHall1Model);
        models.TryGetValue(YuanHall1ModelName, out yuanHall1Model);
        models.TryGetValue(EasternHall2ModelName, out easternHall2Model);
        models.TryGetValue(YuanHall2ModelName, out yuanHall2Model);
        models.TryGetValue(DockOfficeModelName, out dockOfficeModel);
        LoadLinkedRooms(models.Values);
        bool hasGroundRoom = barracksModel != null || easternHall0Model != null || yuanHall0Model != null ||
            easternHall1Model != null || yuanHall1Model != null || easternHall2Model != null || yuanHall2Model != null ||
            dockOfficeModel != null || LinkedRooms.Count != 0;
        if (model == null && !hasGroundRoom)
            return;
        if (model != null)
        {
            ApplyHallWood(model);
            ApplyHallDecor(model);
        }
        if (barracksModel != null) ApplyHallWood(barracksModel);
        if (easternHall0Model != null) ApplyHallWood(easternHall0Model);
        if (yuanHall0Model != null) ApplyHallWood(yuanHall0Model);
        if (easternHall1Model != null) ApplyHallWood(easternHall1Model);
        if (yuanHall1Model != null) ApplyHallWood(yuanHall1Model);
        if (easternHall2Model != null) ApplyHallWood(easternHall2Model);
        if (yuanHall2Model != null) ApplyHallWood(yuanHall2Model);
        if (dockOfficeModel != null) ApplyHallWood(dockOfficeModel);
        Type rooms = assembly.GetType("FirstPerson.Towns.Rooms");
        Type ask = assembly.GetType("FirstPerson.Towns.RoomAsk");
        Type house = assembly.GetType("FirstPerson.HouseInterior");
        Type world = typeof(FirstPerson.WorldBoxMod);
        roomBuilding = AccessTools.Field(ask, "B");
        roomName = AccessTools.Field(ask, "Name");
        visitedBuilding = AccessTools.Property(house, "House");
        visitedRoom = AccessTools.Property(house, "Room");
        visitor = AccessTools.Field(house, "_body");
        floorHeight = (Func<float>)AccessTools.PropertyGetter(assembly.GetType("FirstPerson.RoomFloors"), "Feet")
            .CreateDelegate(typeof(Func<float>));
        placeBody = AccessTools.Method(world, "PlaceBody", [typeof(Actor), typeof(Vector2)]);

        harmony.Patch(AccessTools.Method(rooms, "CanEnter"), postfix: Hook(nameof(EnableRoom)));
        harmony.Patch(AccessTools.Method(rooms, "Build"), postfix: Hook(nameof(LoadRoom)));
        harmony.Patch(AccessTools.Method(typeof(Interior), nameof(Interior.Daylight)), prefix: Hook(nameof(RefreshRoomColors)));
        InstallHallLighting(assembly, harmony);
        InstallRoomOutlook(house, harmony, hasGroundRoom);
        if (hasGroundRoom) InstallGroundRoomView(world, harmony);
        if (dockOfficeModel != null)
            harmony.Patch(AccessTools.Method(assembly.GetType("FirstPerson.HouseOccupancy"), "Look"),
                transpiler: Hook(nameof(ExcludeDockedShipsFromOffice)));
        if (barracksModel != null || easternHall0Model?.Info("cultiway_beds") != null || easternHall1Model?.Info("cultiway_beds") != null ||
            easternHall2Model?.Info("cultiway_beds") != null || yuanHall2Model?.Info("cultiway_beds") != null ||
            LinkedRooms.Values.Any(static room => room.Info("cultiway_beds") != null))
            InstallCourtyardBedAccess(assembly, harmony);
        InstallRoomInteraction(assembly, house, harmony, hasGroundRoom);
        harmony.Patch(AccessTools.Method(world, "DistanceToBuilding"), postfix: Hook(nameof(UseDoorDistance)));
        harmony.Patch(AccessTools.Method(world, "UpOn"), postfix: Hook(nameof(AllowAtSill)));
        harmony.Patch(AccessTools.Method(house, "DoorAimed"), postfix: Hook(nameof(OnlyGroundFloorExit)));
        harmony.Patch(AccessTools.Method(world, "ExitHouse"), prefix: Hook(nameof(RememberDoor)), postfix: Hook(nameof(ReturnToDoor)));
    }

    /// <summary>取得本文件内的补丁。</summary>
    /// <param name="name">方法名。</param>
    private static HarmonyMethod Hook(string name) => new(AccessTools.Method(typeof(WorldfallSectHallInterior), name));

    /// <summary>判断是否为宗门大殿。</summary>
    /// <param name="building">当前建筑。</param>
    private static bool IsHall(Building building) => building != null && building.asset == Buildings.SectHall;

    internal static bool IsEasternHallAsset(string id) => id is EasternHall0AssetId or EasternHall1AssetId or EasternHall2AssetId;

    /// <summary>按实际建筑选取已经加载的内模。</summary>
    /// <param name="building">当前建筑。</param>
    /// <param name="exterior">绘制时使用的外模。交互时直接读已登记的门口。</param>
    private static MeshModel RoomModelFor(Building building, MeshModel exterior = null) =>
        IsHall(building) ? model : building?.asset?.id switch
        {
            BarracksAssetId => barracksModel,
            DockOfficeAssetId => dockOfficeModel,
            EasternHall0AssetId or EasternHall1AssetId or EasternHall2AssetId => EasternHallRoomFor(building, exterior),
            _ => LinkedRoomFor(building, exterior)
        };

    /// <summary>用实际绘制的政厅外观选定同一风格的室内。</summary>
    /// <param name="building">当前政厅。</param>
    /// <param name="exterior">绘制时的外模，交互时读已登记的门口。</param>
    private static MeshModel EasternHallRoomFor(Building building, MeshModel exterior)
    {
        if (exterior == null) return Doors.TryGetValue(building, out Doorway door) ? door.RoomModel : null;
        if (exterior.Info("cultiway_entry_sill") == null) return null;
        return (building.asset.id, exterior.Info("cultiway_style")) switch
        {
            (EasternHall0AssetId, "base") => easternHall0Model,
            (EasternHall0AssetId, "yuan") => yuanHall0Model,
            (EasternHall1AssetId, "base") => easternHall1Model,
            (EasternHall1AssetId, "yuan") => yuanHall1Model,
            (EasternHall2AssetId, "base") => easternHall2Model,
            (EasternHall2AssetId, "yuan") => yuanHall2Model,
            _ => null
        };
    }

    /// <summary>在建筑已放好的那一刻，记录当前真实门口。</summary>
    /// <param name="building">当前建筑。</param>
    /// <param name="body">已放置的外墙和门网格。</param>
    internal static void NoteDoor(Building building, MeshInstance body)
    {
        if (building?.asset == null || body?.Model == null || body.ShadowOnly) return;
        MeshModel roomModel = RoomModelFor(building, body.Model);
        if (roomModel == null)
        {
            Doors.Remove(building);
            return;
        }
        Vec3? local = HallSill(body.Model);
        if (!local.HasValue)
        {
            Doors.Remove(building);
            return;
        }
        Doorway door = Doors.GetValue(building, static _ => new Doorway());
        door.Sill = body.Position + body.Basis.Mul(local.Value);
        Mat3 basis = body.Basis;
        if (body.Model.Info("cultiway_entry_side") == "back")
            basis = new Mat3(basis.C0 * -1f, basis.C1 * -1f, basis.C2);
        door.Outward = new Vector2(-basis.C1.X, -basis.C1.Y).normalized;
        door.Position = body.Position;
        door.Basis = basis;
        door.RoomModel = roomModel;
        if (building.asset.id == DockOfficeAssetId || body.Model.Info("cultiway_porch_parts") != null)
            PlaceDoorwayOutlook(door, body);
        else door.OutlookGeometry = null;
    }

    internal static Vec3? HallSill(MeshModel exteriorModel)
    {
        if (!Sills.TryGetValue(exteriorModel, out Vec3? local))
        {
            local = FindSill(exteriorModel);
            Sills.Add(exteriorModel, local);
        }
        return local;
    }

    /// <summary>取实际门扉最靠前的边和底边，避开同一部件中前伸的廊柱及屋檐。</summary>
    /// <param name="exterior">当前使用的外观网格。</param>
    internal static Vec3? FindSill(MeshModel exterior)
    {
        if (exterior.Info("cultiway_entry_sill") is string sill)
        {
            string[] fields = sill.Split(',');
            return new Vec3(Number(fields[0]), Number(fields[1]), Number(fields[2]));
        }

        int index = exterior.PartIndex("door");
        if (index < 0) return null;
        MeshPart door = exterior.Parts[index];
        foreach (string name in DoorSlots)
        {
            int slot = exterior.SlotIndex(name);
            if (slot < 0) continue;
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            float front = float.PositiveInfinity, bottom = float.PositiveInfinity;
            for (int triangle = 0; triangle < door.TriangleCount; triangle++)
            {
                if (door.Slot[triangle] != slot) continue;
                for (int corner = 0; corner < 3; corner++)
                {
                    int p = door.Tri[triangle * 3 + corner] * 3;
                    left = Math.Min(left, door.Pos[p]);
                    right = Math.Max(right, door.Pos[p]);
                    front = Math.Min(front, door.Pos[p + 1]);
                    bottom = Math.Min(bottom, door.Pos[p + 2]);
                }
            }
            if (left <= right) return new Vec3((left + right) * 0.5f, front, bottom);
        }
        return null;
    }

    /// <summary>允许原生大厅交互识别已经绘制出正门的大殿。</summary>
    /// <param name="b">原生正在检查的建筑。</param>
    /// <param name="__result">原生判定。</param>
    private static void EnableRoom(Building b, ref bool __result)
    {
        if (RoomModelFor(b) != null && Doors.TryGetValue(b, out _)) __result = true;
    }

    /// <summary>让 Worldfall 读取房间网格、地面和模型中的交互点。</summary>
    /// <param name="interiorModel">实际房间网格。</param>
    private static Interior BuildHumanRoom(MeshModel interiorModel)
    {
        Interior room = CabinBuilder.Build(interiorModel, 0);
        room.Race = "human";
        Storeys.SetValue(room, true);
        SetUpRoomInteraction(room, interiorModel);
        return room;
    }

    /// <summary>用自建三层模型构造宗门大殿室内。</summary>
    /// <param name="interiorModel">大殿内模。</param>
    internal static Interior CreateRoom(MeshModel interiorModel)
    {
        Interior room = BuildHumanRoom(interiorModel);
        SetBalconyLightFloor(room);
        SetUpHallLighting(room, interiorModel);
        return room;
    }

    /// <summary>向原生进入流程提供当前建筑的房间和名称。</summary>
    /// <param name="ask">原生房间请求。</param>
    /// <param name="__result">原生准备交给渲染器的房间。</param>
    private static void LoadRoom(object ask, ref Interior __result)
    {
        if (ask == null || roomBuilding.GetValue(ask) is not Building building ||
            RoomModelFor(building) is not MeshModel roomModel) return;
        (Interior Room, string Name) entry = roomModel.Name switch
        {
            DockOfficeModelName => (CreateDockOfficeRoom(roomModel), "码头货运办公室"),
            BarracksModelName => (CreateCourtyardRoom(roomModel), "军营"),
            EasternHall0ModelName or EasternHall1ModelName or EasternHall2ModelName => (CreateCourtyardRoom(roomModel), "政厅"),
            YuanHall0ModelName or YuanHall1ModelName => (CreateCourtyardRoom(roomModel), "蒙古包"),
            YuanHall2ModelName => (CreateCourtyardRoom(roomModel), "政厅"),
            _ when roomModel.Info("cultiway_room_asset") != null =>
                (CreateCourtyardRoom(roomModel), roomModel.Info("cultiway_room_title") ?? building.asset.id),
            _ => (CreateRoom(roomModel), "宗门大殿")
        };
        __result = entry.Room;
        HallRooms.Add(__result, building);
        RefreshRoomColors(__result);
        roomName.SetValue(ask, entry.Name);
    }

    /// <summary>判断房间是否使用东人政厅或蒙古包内模。</summary>
    /// <param name="room">当前原生房间。</param>
    private static bool IsEasternHallRoom(Interior room) => room != null && room.Meshes.Count > 0 &&
        room.Meshes[0].Model?.Name is EasternHall0ModelName or YuanHall0ModelName or EasternHall1ModelName or YuanHall1ModelName or
            EasternHall2ModelName or YuanHall2ModelName;

    /// <summary>准备绘制室内和门口预览时，沿用建筑的屋瓦、木构与墙面颜色。</summary>
    /// <param name="__instance">本次绘制的原生房间。</param>
    private static void RefreshRoomColors(Interior __instance)
    {
        if (!HallRooms.TryGetValue(__instance, out Building building)) return;
        // 原生房间用第一件网格绘制壳体，颜色只写入该次进入所建实例。
        MeshInstance shell = __instance.Meshes[0];
        if (IsBarracksRoom(__instance) || IsDockOfficeRoom(__instance) || IsLinkedRoom(__instance) ||
            shell.Model.Name is EasternHall1ModelName or YuanHall0ModelName or YuanHall1ModelName or EasternHall2ModelName or YuanHall2ModelName)
            WorldfallModelIntegration.ApplyBuildingRoomColors(building, shell);
        else WorldfallModelIntegration.ApplyBuildingColors(building, shell);
    }

    /// <summary>进门交互按正门距离判断，只有站在门外的一侧才能看到入口。</summary>
    /// <param name="b">正在查看的建筑。</param>
    /// <param name="from">角色位置。</param>
    /// <param name="__result">交给原生交互的距离。</param>
    private static void UseDoorDistance(Building b, Vector2 from, ref float __result)
    {
        if (RoomModelFor(b) == null) return;
        __result = float.PositiveInfinity;
        if (!Doors.TryGetValue(b, out Doorway door)) return;
        Vector2 delta = from - new Vector2(door.Sill.X, door.Sill.Y);
        if (Vector2.Dot(delta, door.Outward) >= -0.10f) __result = delta.magnitude;
    }

    /// <summary>把站在门槛和石阶上的角色与站在屋顶上的角色区分开。</summary>
    /// <param name="b">正在查看的建筑。</param>
    /// <param name="____feetNow">原生地面高度。</param>
    /// <param name="____standLift">原生站立抬高量。</param>
    /// <param name="__result">是否站在高处。</param>
    private static void AllowAtSill(Building b, float ____feetNow, float ____standLift, ref bool __result)
    {
        if (RoomModelFor(b) != null && Doors.TryGetValue(b, out Doorway door))
            __result = ____feetNow + ____standLift > door.Sill.Z + 0.35f;
    }

    /// <summary>军营正门由自带的开关门提示处理，大殿沿用一楼出口。</summary>
    /// <param name="__instance">当前原生室内控制器。</param>
    /// <param name="__result">原生准星是否指向门。</param>
    private static void OnlyGroundFloorExit(object __instance, ref bool __result)
    {
        if (!__result) return;
        if ((TryHallInteraction(__instance, out _, out RoomInteraction interaction) && interaction.Gate != null) ||
            (floorHeight() > 0.6f && (IsHall((Building)visitedBuilding.GetValue(__instance)) ||
             IsLinkedRoom((Interior)visitedRoom.GetValue(__instance))))) __result = false;
    }

    /// <summary>原生清空室内状态前，保存本座大殿的外侧门口。</summary>
    /// <param name="___Interior">原生室内控制器。</param>
    /// <param name="____host">当前附身角色。</param>
    /// <param name="__state">给离开动作保留的门口记录。</param>
    private static void RememberDoor(object ___Interior, Actor ____host, out Doorway __state)
    {
        __state = null;
        if (____host != null && ReferenceEquals(visitor.GetValue(___Interior), ____host) &&
            visitedBuilding.GetValue(___Interior) is Building building && RoomModelFor(building) != null)
            Doors.TryGetValue(building, out __state);
    }

    /// <summary>正常离开房间后，把角色放到正门外一点，避开门框。</summary>
    /// <param name="__instance">原生第一人称控制器。</param>
    /// <param name="____host">当前附身角色。</param>
    /// <param name="__state">离开前记录的真实正门。</param>
    private static void ReturnToDoor(FirstPerson.WorldBoxMod __instance, Actor ____host, Doorway __state)
    {
        if (__state == null) return;
        Vector2 position = new Vector2(__state.Sill.X, __state.Sill.Y) + __state.Outward * 0.37f;
        placeBody.Invoke(__instance, [____host, position]);
    }
}
#endif
