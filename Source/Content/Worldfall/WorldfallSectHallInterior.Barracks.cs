#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using FirstPerson.Core;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    /// <summary>当前制作了对应内模的东人军营。</summary>
    internal const string BarracksAssetId = "barracks_Cultiway.EasternHuman";
    /// <summary>可从模型包独立读取的军营室内。</summary>
    private const string BarracksModelName = "building_cultiway_" + BarracksAssetId + "_interior";
    /// <summary>军营内模。</summary>
    private static MeshModel barracksModel;
    /// <summary>第一人称控制器持有的当前室内场景。</summary>
    private static FieldInfo barracksHouse;
    /// <summary>院墙外用来显示真实地图画面的面片，只参加绘制。</summary>
    private static readonly ConditionalWeakTable<Interior, MeshInstance> courtyardOutlooks = new();
    /// <summary>各院子共用的外景网格。</summary>
    private static MeshModel courtyardOutlookMesh;

    /// <summary>使用模型的院墙作为边界，并登记各房间的家具。</summary>
    /// <param name="interiorModel">已经从资源包加载的院落内模。</param>
    private static Interior CreateCourtyardRoom(MeshModel interiorModel)
    {
        Interior room = BuildHumanRoom(interiorModel);
        if (interiorModel.Info("cultiway_water_surface_part") != null)
        {
            // 室内的背景地面低于河床，门槛和踏面继续由建筑模型提供。
            float background = interiorModel.Min.Z / RoomModelScale - 0.05f;
            for (int i = 0; i < room.Floor.Ground.Length; i++)
                room.Floor.Ground[i] = room.Floor.Heights[i] = background;
        }
        room.Floor.OutsideHeight = room.Floor.Ground[0];
        if (interiorModel.Name == YuanHall2ModelName || IsLinkedRoom(room)) SetBalconyLightFloor(room);
        SetUpCourtyardLighting(room);
        AddCourtyardBeds(room, interiorModel.Info("cultiway_beds"));
        return room;
    }

    /// <summary>为有真实门窗的地面房间接入天色与外景。</summary>
    /// <param name="world">原生第一人称控制器。</param><param name="harmony">现有模型补丁组。</param>
    private static void InstallGroundRoomView(Type world, Harmony harmony)
    {
        barracksHouse = AccessTools.Field(world, "Interior");
        harmony.Patch(AccessTools.Method(world, "RenderInterior"), transpiler: Hook(nameof(RenderBarracksView)));
        Type gpu = world.Assembly.GetType("FirstPerson.Gpu.GpuRenderer");
        harmony.Patch(AccessTools.Method(gpu, "Render"), prefix: Hook(nameof(AddCourtyardOutlook)),
            transpiler: Hook(nameof(RenderCourtyardGround)), finalizer: Hook(nameof(RemoveCourtyardOutlook)));
    }

    /// <summary>接入室内天光，并在拍摄外景前放入前廊或栈桥。</summary>
    /// <param name="instructions">原生室内绘制指令。</param>
    private static IEnumerable<CodeInstruction> RenderBarracksView(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo native = AccessTools.Method(typeof(Atmosphere), nameof(Atmosphere.Indoor));
        MethodInfo backdrop = AccessTools.Method(typeof(FirstPerson.WorldBoxMod), "GpuBackdrop");
        FieldInfo renderer = AccessTools.Field(typeof(FirstPerson.WorldBoxMod), "Renderer");
        FieldInfo windowView = AccessTools.Field(AccessTools.Field(typeof(FirstPerson.WorldBoxMod), "Settings").FieldType,
            "WindowView");
        List<CodeInstruction> code = new(instructions);
        int air = code.FindIndex(instruction => instruction.Calls(native));
        int capture = code.FindIndex(instruction => instruction.Calls(backdrop));
        int window = code.FindIndex(instruction => instruction.opcode == OpCodes.Ldfld &&
            Equals(instruction.operand, windowView));
        if (window < 0 || capture <= window || air <= capture)
            throw new InvalidOperationException("找不到 Worldfall 室内背景和外景设置。");
        code[air].operand = AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(BarracksAir));
        code.Insert(air, new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[air]));
        // 原生绘制器收齐室外画面后，再把当前建筑的门外部件补进去。
        code.InsertRange(capture,
        [
            new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[capture]), new(OpCodes.Ldfld, barracksHouse),
            new(OpCodes.Ldarg_0), new(OpCodes.Ldfld, renderer),
            new(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(DrawDoorwayOutlook)))
        ]);
        code.InsertRange(window + 1,
        [
            new(OpCodes.Ldarg_0), new(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(BarracksWindowView)))
        ]);
        return code;
    }

    /// <summary>为军营正门接入原生透景，沿用其他房间的外景设置。</summary>
    /// <param name="configured">原有外景设置。</param><param name="world">当前第一人称控制器。</param>
    private static int BarracksWindowView(int configured, FirstPerson.WorldBoxMod world)
    {
        Interior room = (Interior)visitedRoom.GetValue(barracksHouse.GetValue(world));
        return UsesOpenAirOutlook(room) || room != null && RoomInteractions.TryGetValue(room, out RoomInteraction interaction) &&
               interaction.GateView.HasValue ? 1 : configured;
    }

    /// <summary>让院落和外廊靠真实地板与墙面遮挡外景，跳过原生房间铺到室外的地面。</summary>
    /// <param name="instructions">原生画面的绘制指令。</param><param name="generator">负责设置跳转点。</param>
    /// <param name="__originalMethod">同一场景中绘制外景和内模的方法。</param>
    private static IEnumerable<CodeInstruction> RenderCourtyardGround(IEnumerable<CodeInstruction> instructions,
        ILGenerator generator, MethodBase __originalMethod)
    {
        Type gpu = __originalMethod.DeclaringType;
        MethodInfo terrain = AccessTools.PropertyGetter(gpu, "_terrain");
        MethodInfo draw = AccessTools.Method(terrain.ReturnType, "Draw");
        List<CodeInstruction> code = new(instructions);
        int terrainDraw = code.FindIndex(item => item.Calls(draw));
        int terrainLoad = terrainDraw >= 0 ? code.FindLastIndex(terrainDraw, item => item.Calls(terrain)) - 1 : -1;
        if (terrainLoad < 0 || code[terrainLoad].opcode != OpCodes.Ldarg_0)
            throw new InvalidOperationException("找不到 Worldfall 绘制房间地面的指令。");
        Label afterTerrain = generator.DefineLabel();
        code[terrainDraw + 1].labels.Add(afterTerrain);
        code.InsertRange(terrainLoad,
        [
            new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[terrainLoad]),
            new(OpCodes.Ldfld, AccessTools.Field(gpu, "RoomShape")),
            new(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(UsesOpenAirOutlook))),
            new(OpCodes.Brtrue, afterTerrain)
        ]);
        return code;
    }

    /// <summary>这几座内模的院心通天，门窗以外也看得到院外景色。</summary>
    /// <param name="room">当前绘制的房间。</param>
    private static bool HasOpenCourtyard(Interior room) => room != null && room.Meshes.Count > 0 &&
        (room.Meshes[0].Model?.Name is BarracksModelName or EasternHall0ModelName or EasternHall1ModelName or EasternHall2ModelName ||
         room.Meshes[0].Model?.Info("cultiway_open_courtyard") == "1");

    /// <summary>内模带有能在室内场景中绕行的外廊。</summary>
    /// <param name="room">正在显示的房间。</param>
    private static bool HasOpenGalleries(Interior room) => room != null && room.Meshes.Count > 0 &&
        room.Meshes[0].Model?.Info("cultiway_open_galleries") == "1";

    /// <summary>判断房间是否用建筑网格遮挡四周的外景。</summary>
    /// <param name="room">正在显示的房间。</param>
    private static bool UsesOpenAirOutlook(Interior room) => HasOpenCourtyard(room) || HasOpenGalleries(room);

    /// <summary>将原生取景材质放在墙廊之后，让开敞处显示同一张世界画面。</summary>
    /// <param name="cfg">当前帧的绘制列表。</param><param name="___RoomShape">正在画的室内。</param>
    /// <param name="___Backdrop">游戏刚取得的真实外景。</param><param name="__state">本帧借用的网格。</param>
    private static void AddCourtyardOutlook(FrameRenderer cfg, Interior ___RoomShape, Texture ___Backdrop,
        out MeshInstance __state)
    {
        __state = null;
        if (___Backdrop == null || !UsesOpenAirOutlook(___RoomShape)) return;
        __state = courtyardOutlooks.GetValue(___RoomShape, CreateCourtyardOutlook);
        cfg.Meshes.Add(__state);
    }

    /// <summary>交还绘制列表，让外景面片只在这次绘制室内时出现。</summary>
    /// <param name="cfg">当前帧的绘制列表。</param><param name="__state">本帧借用的网格。</param>
    private static void RemoveCourtyardOutlook(FrameRenderer cfg, MeshInstance __state)
    {
        if (__state != null) cfg.Meshes.Remove(__state);
    }

    /// <summary>从院墙后方显示外景，不生成可踩踏的地面或碰撞。</summary>
    /// <param name="room">正在显示的院子。</param>
    private static MeshInstance CreateCourtyardOutlook(Interior room)
    {
        if (courtyardOutlookMesh == null)
        {
            MeshBuilder box = new("cultiway_courtyard_outlook");
            int outlook = box.Slot("balcony_outlook", 12, 0xffffffffu);
            box.Part("outlook", -1, default);
            const float reach = 12f;
            Vec3 leftFront = new(-reach, -reach, -reach), rightFront = new(reach, -reach, -reach);
            Vec3 leftBack = new(-reach, reach, -reach), rightBack = new(reach, reach, -reach);
            Vec3 up = new(0f, 0f, reach * 2f);
            // 朝院里的一面才显示外景，和从院里看原生门洞的面向一致。
            box.Face(outlook, [leftFront, leftFront + up, rightFront + up, rightFront]);
            box.Face(outlook, [rightFront, rightFront + up, rightBack + up, rightBack]);
            box.Face(outlook, [rightBack, rightBack + up, leftBack + up, leftBack]);
            box.Face(outlook, [leftBack, leftBack + up, leftFront + up, leftFront]);
            box.Face(outlook, [leftFront, rightFront, rightBack, leftBack]);
            box.Face(outlook, [leftFront + up, leftBack + up, rightBack + up, rightFront + up]);
            courtyardOutlookMesh = box.Build();
            // 沿用原生门洞的取景材质标记。
            courtyardOutlookMesh.SlotFlags[outlook] = 5;
        }
        Vec3 center = room.Meshes[0].Position;
        MeshInstance shell = new() { Model = courtyardOutlookMesh, Palette = courtyardOutlookMesh.SlotColor,
            Static = true, KeepSmall = true, NoShadow = true, Tag = -1 };
        shell.Place(center.X, center.Y, center.Z, -Mathf.PI * 0.5f, 1f, 1f, 1f);
        shell.EnsurePose();
        return shell;
    }

    /// <summary>让院里和房内使用同一份光照，并让开口显示当前世界的天色。</summary>
    /// <param name="top">原生室内顶色。</param><param name="bottom">原生天际底色。</param>
    /// <param name="outside">当前世界的天空和光照。</param><param name="world">当前第一人称控制器。</param>
    private static Atmosphere BarracksAir(uint top, uint bottom, Atmosphere outside, FirstPerson.WorldBoxMod world) =>
        RoomAir((Interior)visitedRoom.GetValue(barracksHouse.GetValue(world)), top, bottom, outside);

    /// <summary>按当前昼夜为军营补光。亮度与观察位置无关。</summary>
    /// <param name="room">正在绘制的室内。</param><param name="top">原生室内顶色。</param>
    /// <param name="bottom">原生天际底色。</param><param name="outside">当前世界的光照。</param>
    private static Atmosphere RoomAir(Interior room, uint top, uint bottom, Atmosphere outside)
    {
        if (!UsesGroundRoomLighting(room)) return Atmosphere.Indoor(top, bottom, outside);

        Atmosphere air = Atmosphere.Indoor(outside.Zenith, outside.Horizon, outside);
        air.SunHorizon = outside.SunHorizon;
        air.HazeDensity = 0f;
        float fill = IsYuanHall1Room(room)
            ? Mathf.Lerp(0.75f, 0.63f, outside.Night)
            : Mathf.Lerp(0.64f, 0.50f, outside.Night);
        air.AmbR = fill;
        air.AmbG = fill * 0.98f;
        air.AmbB = fill * 0.96f;
        return air;
    }

    /// <summary>按室内所用的模型识别军营。</summary>
    /// <param name="room">需要识别的房间。</param>
    private static bool IsBarracksRoom(Interior room) => room != null && room.Meshes.Count > 0 &&
        room.Meshes[0].Model?.Name == BarracksModelName;

    /// <summary>军营和东人政厅沿用同一套院内通行与家具交互。</summary>
    /// <param name="room">需要识别的房间。</param>
    private static bool IsCourtyardRoom(Interior room) => IsBarracksRoom(room) || IsEasternHallRoom(room) || IsLinkedRoom(room);

    /// <summary>读取建模时量出的净门洞，用于外景取样和视线检查。</summary>
    /// <param name="shell">已放在原生房间内的军营模型。</param>
    private static LightWindow? ReadRoomGate(MeshInstance shell)
    {
        string record = shell.Model.Info("cultiway_gate_outlook");
        if (record == null) return null;

        float[] opening = Array.ConvertAll(record.Split(','), Number);
        return new LightWindow
        {
            Center = shell.Position + new Vec3(opening[0], opening[1], (opening[2] + opening[3]) * 0.5f) * (1f / RoomModelScale),
            Inward = new Vec3(0f, 1f, 0f), Right = new Vec3(1f, 0f, 0f),
            HalfWidth = opening[4] / RoomModelScale, HalfHeight = (opening[3] - opening[2]) / (2f * RoomModelScale)
        };
    }

    /// <summary>把院内视点换算到真实正门所在的世界位置，保留视角和门前地势。</summary>
    /// <param name="inside">室内视点。</param><param name="gate">内模正门的开口。</param>
    /// <param name="door">同一座军营的外模正门位置。</param><param name="roomWidth">内模对应的占地宽度。</param>
    private static ViewState BarracksOutsideView(ViewState inside, LightWindow gate, Doorway door, float roomWidth)
    {
        Vec3 sill = gate.Center - new Vec3(0f, 0f, gate.HalfHeight);
        Vec3 delta = (new Vec3(inside.X, inside.Y, inside.Z) - sill) * (1f / roomWidth);
        Vec3 back = door.Basis.C1;
        Vec3 right = new Vec3(back.Y, -back.X, 0f).Normalized();
        float width = Mathf.Sqrt(Vec3.Dot(door.Basis.C0, door.Basis.C0));
        Vec3 at = door.Sill + right * (delta.X * width) + back * delta.Y + door.Basis.C2 * delta.Z;
        inside.X = at.X;
        inside.Y = at.Y;
        inside.Z = at.Z;
        inside.Yaw += Mathf.Atan2(back.Y, back.X) - Mathf.PI * 0.5f;
        return inside;
    }
}
#endif
