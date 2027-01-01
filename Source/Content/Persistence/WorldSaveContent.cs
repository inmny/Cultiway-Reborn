using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>登记实际支持的长期资料，各玩法只维护自己的版本和转换。</summary>
internal static class WorldSaveContent
{
    private sealed class Sources { public Core.Knowledge.KnowledgeRevision[] Records; }

    /// <summary>内容资产初始化后登记；基础先于修炼，修炼先于具体妖兽身体。</summary>
    internal static void Initialize()
    {
        WorldObjectSaveService.Initialize();
        NativeStatusTimers.Initialize();
        ModClass.I.WorldSaves.WorldRestored += Autonomy.PopulationRegister.RebuildLinks;
        ModClass.I.WorldSaves.WorldRestored += YaoNirvanaService.RestoreStillness;
        ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, WorldObjectSaveData>("objects", "物件与知识", 6,
                WorldObjectSaveService.Capture, WorldObjectSaveService.Prepare,
                migrations: new ISaveMigration[]
                {
                    new WorldObjectsV1ToV2(), new WorldObjectsV2ToV3(), new WorldObjectsV3ToV4(),
                    new WorldObjectsV4ToV5(), new WorldObjectsV5ToV6()
                }, settings: SnapshotRows<WorldObjectRecord>.Bind(StableSaveJson.Settings, true))
            { BeforeActors = true });
        WorldEnvironmentSaveService.Initialize();
        HistoryFacts.Initialize();
        Organizations.Registry.Install(ModClass.I.WorldSaves);
        Events.ProductionLifecycle.RegisterCompleted(Knowledge.ResearchService.Produced);
        ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, Sources>(
            "knowledge.revisions", "知识源流", 1, _ => new Sources { Records = Core.Knowledge.KnowledgeRegistry.Capture() }, (_, records) =>
            {
                foreach (var entry in records.Records)
                    if (!Core.Knowledge.KnowledgeRegistry.Restore(entry))
                        ModClass.I.WorldSaves.LastReport.Skip("knowledge.revisions", "知识源流", "重复定稿或来源无效");
            }));
        var actors = ModClass.I.WorldSaves.Actors;
        actors.Register(new SaveSection<ActorExtend, Core.Combat.PersonalProtection>("combat_protection", "随身护持", 1,
            Core.Combat.PersonalProtection.Capture, (actor, data) => actor.Protection = data));
        actors.Register(new SaveSection<ActorExtend, Core.Combat.CombatBalance>("combat_balance", "韧性与控制", 1,
            actor => actor.Balance, (actor, data) => actor.Balance = data));
        actors.Register(new SaveSection<ActorExtend, CharacterSaveData>("character", "人物基础", 1,
            CharacterSaveService.CaptureCharacter, CharacterSaveService.RestoreCharacter,
            CharacterSaveService.ValidateCharacter));
        actors.Register(new SaveSection<ActorExtend, CultivationSaveData>("cultivation", "修炼成长", 1,
            CharacterSaveService.CaptureCultivation, CharacterSaveService.RestoreCultivation,
            CharacterSaveService.ValidateCultivation));
        actors.Register(new SaveSection<ActorExtend, JObject>("yao", "妖兽成长", 1,
            actor => YaoPersistence.Capture(actor) is string json ? JObject.Parse(json) : null,
            (actor, data) => YaoPersistence.Restore(actor, data.ToString(Formatting.None))));
        actors.Register(new SaveSection<ActorExtend, ComponentSaveValue<Crafting.ElixirCourse>>("medicine", "丹药缓释", 3,
            actor => actor.E.TryGetComponent(out Crafting.ElixirCourse dose)
                ? new ComponentSaveValue<Crafting.ElixirCourse> { Value = dose } : null,
            (actor, state) =>
            {
                var course = state.Value;
                if (course.Tracks == null || course.Tracks.Count is < 1 or > Crafting.ElixirCourse.Limit)
                    throw new System.IO.InvalidDataException("服药记录数量无效");
                foreach (var dose in course.Tracks)
                {
                    if (dose == null || double.IsNaN(dose.Acceleration) || System.Math.Abs(dose.Acceleration) > 3700 ||
                        !(System.Math.Abs(dose.WorkedAt) < double.MaxValue))
                        throw new System.IO.InvalidDataException("炼化记录无效");
                    if (string.IsNullOrEmpty(dose.Formula) || !Crafting.DosePlan.ValidBindings(
                            Libraries.Manager.ElixirLibrary.get(dose.Formula), dose.Parts))
                        throw new System.IO.InvalidDataException("未完成的药效引用无效");
                    if (dose.Progress == null || dose.Parts.Length != dose.Progress.Length ||
                        dose.Impurity is not (>= 0 and <= 1) ||
                        !(System.Math.Abs(dose.NextAt) < double.MaxValue && System.Math.Abs(dose.Since) < double.MaxValue))
                        throw new System.IO.InvalidDataException("药力记录损坏");
                    for (int i = 0; i < dose.Parts.Length; i++)
                        if (dose.Progress[i].Done < 0 ||
                            dose.Progress[i].Done > dose.Parts[i].Count)
                            throw new System.IO.InvalidDataException("药力进度无效");
                }
                course.Store(actor);
                Crafting.ElixirCourseSystem.Rebind(actor);
            }, migrations: new ISaveMigration[] { new MedicineV1ToV2(), new MedicineV2ToV3() }));
        PersonRecords.Initialize();
        actors.Register(new SaveSection<ActorExtend, JObject>("person", "人物扩展", 1,
            PersonRecords.Capture, PersonRecords.Restore));
        ActorPositionSaveService.Initialize();
    }
}
