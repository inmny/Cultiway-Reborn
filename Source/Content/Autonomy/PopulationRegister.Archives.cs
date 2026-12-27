using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    private static readonly Dictionary<Type, string> progression = typeof(Persistence.CultivationSaveData).GetFields()
        .Where(f => Nullable.GetUnderlyingType(f.FieldType) != null)
        .ToDictionary(f => Nullable.GetUnderlyingType(f.FieldType), f => f.Name);

    private static bool? OwnsSystem(Cohort row, Type type)
    {
        if (type == null) return null;
        var saved = row.Contents();
        if (type == typeof(Components.Yao)) return saved?["yao"] != null;
        return progression.TryGetValue(type, out string key) ? saved?["cultivation"]?["data"]?[key] != null : null;
    }

    private sealed partial class Cohort
    {
        // 旧档和出生模板共享的只读底稿。个人差异在分页中独立覆盖。
        public string Sections;
        public double? ArchivedAt;
        /// <summary>独立档案迁居时累计两界日历差。底稿不改，查看不消耗进度。</summary>
        public double CalendarShift;
        /// <summary>离场时已经学成并能使用的重塑资格，授业候选不可借用。</summary>
        public bool CanReform;

        /// <summary>只对被本次伤亡选中的独立档案尝试。写回同一份原档，不推进其他计时。</summary>
        internal bool TryReform()
        {
            if (!CanReform || Identity == null || People != 1 ||
                Contents()?["cultivation"]?["data"]?["Reserve"] is not JObject stored) return false;
            var balance = stored.ToObject<Components.PracticeReserve>();
            balance.Day += CalendarShift;
            balance = balance.At(Core.WorldCalendar.DayAt(LocalTime));
            if (!balance.TryRestore()) return false;
            var copy = (JObject)Contents().DeepClone();
            copy["cultivation"]["data"]["Reserve"] = JObject.FromObject(balance);
            var data = Original();
            data.set(WorldSaveCoordinator.ActorDataKey, SaveSectionRegistry<Core.ActorExtend>.Pack(copy,
                ModClass.I.GetDeclaration().Version));
            Identity = JsonConvert.SerializeObject(data, Compact);
            CalendarShift = 0;
            Wounds = 65;
            return true;
        }
        [JsonIgnore] internal Core.SubWorlds.Runtime.SubWorldClock Clock;
        internal double LocalTime => Clock?.LocalTime ?? World.world.getCurWorldTime();
        /// <summary>只有已开工且能完全数值化的一段任务才带离现场。</summary>
        public Core.ActorAI.ActivityProgress Progress;
        internal JObject CurrentSections()
        {
            var data = Contents();
            if (ArchivedAt.HasValue) data = PersonRecords.Advance(data, LocalTime - ArchivedAt.Value);
            if (data?["cultivation"]?["data"]?["Reserve"] is JObject reserve)
            {
                var balance = reserve.ToObject<Components.PracticeReserve>();
                balance.Day += CalendarShift;
                if (ReferenceEquals(data, Parsed)) data = (JObject)data.DeepClone();
                data["cultivation"]["data"]["Reserve"] = JObject.FromObject(balance.At(Core.WorldCalendar.DayAt(LocalTime)));
            }
            return Progress == null ? data : Progress.Project(data, Core.WorldCalendar.Today);
        }

        /// <summary>把当前空间已过的时间带到下一处，保留暂停和不同流速造成的差异。</summary>
        internal void MoveClock(Core.SubWorlds.Runtime.SubWorldClock next)
        {
            double delta = (next?.LocalTime ?? World.world.getCurWorldTime()) - LocalTime;
            if (ArchivedAt.HasValue)
            {
                ArchivedAt += delta;
                if (Contents()?["cultivation"]?["data"]?["Reserve"] is JObject)
                    CalendarShift += Core.WorldCalendar.DayAt(LocalTime + delta) - Core.WorldCalendar.DayAt(LocalTime);
            }
            if (Timers != null)
                foreach (string key in new System.Collections.Generic.List<string>(Timers.Keys)) Timers[key] += delta;
            if (PoisonTicks > 0) PoisonDue += delta;
            if (SlowedUntil > 0) SlowedUntil = Math.Max(0, SlowedUntil + delta);
            if (Identity != null) Persistence.WorldObjectSaveService.MoveClock(IdAt(0), delta);
            Clock = next;
        }
        [JsonIgnore] internal bool Invalid;
        [JsonIgnore] internal string ParsedSource;
        [JsonIgnore] internal JObject Parsed;

        internal JObject Contents()
        {
            string source = Identity ?? Sections;
            if (source == null) return null;
            if (ParsedSource == source) return Parsed;
            string text = Sections;
            if (Identity != null) Original().get(WorldSaveCoordinator.ActorDataKey, out text, "");
            Invalid = false;
            try
            {
                Parsed = string.IsNullOrEmpty(text) ? null : JObject.Parse(text)["sections"] as JObject;
                if (Parsed?["person"]?["data"] is JObject records)
                {
                    foreach (var field in records.Properties().ToArray())
                        if (field.Value is JObject value) field.Value = PersonRecords.Upgrade(field.Name, value);
                }
            }
            catch (Exception error) when (error is JsonException or System.IO.InvalidDataException or SaveVersionTooNewException or FormatException or OverflowException)
            {
                Invalid = true;
                Parsed = null;
                ModClass.I.WorldSaves.LastReport.Skip("名册 " + Units[0].First, "人物组件", error.Message);
            }
            ParsedSource = source;
            return Parsed;
        }

        [JsonIgnore] private string originalSource;
        [JsonIgnore] private ActorData original;
        internal ActorData Original()
        {
            if (Identity == null) return null;
            if (originalSource != Identity)
            {
                original = JsonConvert.DeserializeObject<ActorData>(Identity, JsonHelper.read_settings);
                originalSource = Identity;
            }
            return original;
        }
    }
}
