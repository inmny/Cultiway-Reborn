using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Persistence;

/// <summary>纯数据人物组件声明。键与程序集、运行期索引分离，改名时保留此键。</summary>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class PersonRecordAttribute(string key) : Attribute
{
    public string Key { get; } = key;
}

/// <summary>按人物所在世界经过的秒数递减。仅适用于纯倒计时或按稳定键记录的倒计时表。</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class RemainingSecondsAttribute : Attribute { }

/// <summary>人物的稳定字段目录。复杂玩法继续拥有自己的分段和恢复顺序。</summary>
public static class PersonRecords
{
    // 缺少扩展或版本过高时保留无法解释的原始段，换演员后由新档再次持有。
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ActorData,JObject> retained = new();
    private static readonly List<(string Section, string Field)> timers = new();
    private static readonly Dictionary<string, (int Version, ISaveMigration[] Steps)> formats = new();
    private static readonly Dictionary<Type, string> keys = new();
    private static readonly Dictionary<string, Type> records = new(StringComparer.Ordinal);
    private static readonly SortedDictionary<string, Type> fields = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, MemberInfo> native = new(StringComparer.Ordinal);
    public static IReadOnlyDictionary<string, Type> Fields => fields;
    internal static bool Contains(Type type) => keys.ContainsKey(type);
    internal static bool Known(string key) => key != null && records.ContainsKey(key);
    internal static string Key(Type type) => keys.TryGetValue(type, out var key) ? key : null;

    internal static void Initialize()
    {
        foreach (var member in typeof(ActorData).GetMembers(BindingFlags.Instance | BindingFlags.Public))
        {
            var type = member switch
            {
                FieldInfo f => f.FieldType,
                PropertyInfo p when p.CanWrite && p.GetIndexParameters().Length == 0 &&
                    p.DeclaringType.GetField("<" + p.Name + ">k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic) != null => p.PropertyType,
                _ => null
            };
            if (type == null || !(Scalar(type) || type == typeof(List<string>) || type == typeof(List<long>))) continue;
            native.Add(member.Name, member);
            fields.Add("actor." + member.Name, type);
        }
        foreach (var type in typeof(PersonRecords).Assembly.GetTypes().Where(t => t.IsValueType && typeof(IComponent).IsAssignableFrom(t)).OrderBy(t => t.FullName))
        {
            var marker = type.GetCustomAttribute<PersonRecordAttribute>();
            if (marker == null && type.Namespace != "Cultiway.Content.PersonData") continue;
            Register(type, marker?.Key ?? type.Name);
        }
    }

    /// <summary>第三方模组在加载存档前登记纯数据类型。遇到资源对象或循环时给出具体字段。</summary>
    public static void Register(Type type, string key, int version = 1, params ISaveMigration[] steps)
    {
        if (fields.Values.Contains(type) || !type.IsValueType || !typeof(IComponent).IsAssignableFrom(type) || type.ContainsGenericParameters ||
            string.IsNullOrWhiteSpace(key) || key.Contains('.') || records.ContainsKey(key) || keys.ContainsKey(type))
            throw new ArgumentException($"人物组件类型或键无效、重复 {key} {type}");
        SaveDataVersioning.Validate(key, version, steps);
        var paths = new Dictionary<string, Type>();
        Inspect(type, "person." + key, paths, new HashSet<Type>());
        Publish(paths);
        formats.Add(key, (version, steps.ToArray()));
        keys.Add(type, key);
        records.Add(key, type);
    }

    private static bool Scalar(Type type) => type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
        type.IsPrimitive && type != typeof(IntPtr) && type != typeof(UIntPtr);

    private static void Inspect(Type type, string path, Dictionary<string, Type> paths, HashSet<Type> stack)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        paths.Add(path, type);
        if (Scalar(type)) return;
        if (stack.Count > 12 || !stack.Add(type) || type == typeof(Entity) || type.IsPointer)
            throw new ArgumentException($"人物字段存在循环或运行时引用 {path}");
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
        if (type.IsArray && type.GetArrayRank() == 1 || definition == typeof(List<>) || definition == typeof(HashSet<>) ||
            definition == typeof(Dictionary<,>) && type.GenericTypeArguments[0] == typeof(string))
        {
            paths.Add(path + ".count", typeof(int));
            Inspect(type.GetElementType() ?? type.GenericTypeArguments.Last(), path + "[]", paths, stack);
        }
        else
        {
            if (!type.IsValueType) throw new ArgumentException($"人物字段需要稳定引用 {path}");
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.IsNotSerialized || field.IsDefined(typeof(JsonIgnoreAttribute)) || field.IsDefined(typeof(Friflo.Json.Fliox.IgnoreAttribute))) continue;
                if (!field.IsPublic || field.IsInitOnly) throw new ArgumentException($"人物字段需要显式构造 {path}.{field.Name}");
                Inspect(field.FieldType, path + "." + (field.GetCustomAttribute<JsonPropertyAttribute>()?.PropertyName ?? field.Name), paths, stack);
            }
        }
        stack.Remove(type);
    }

    internal static void DescribeSection(Type type, string key)
    {
        if (type == typeof(JObject) || key == "position" || fields.ContainsKey(key)) return;
        Describe(type, key);
        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            if (field.IsDefined(typeof(RemainingSecondsAttribute))) timers.Add((key,field.Name));
    }

    internal static JObject Advance(JObject sections, double seconds)
    {
        if (sections == null || seconds <= 0) return sections;
        JObject result = null;
        foreach (var timer in timers)
        {
            if (sections[timer.Section]?["data"]?[timer.Field] == null) continue;
            result ??= (JObject)sections.DeepClone();
            var token = result[timer.Section]["data"][timer.Field];
            if (token is JObject table)
            {
                foreach (var pair in table.Properties()) pair.Value = Math.Max(0, (double)pair.Value - seconds);
            }
            else if (token.Type is JTokenType.Float or JTokenType.Integer) token.Replace(Math.Max(0, (double)token - seconds));
        }
        return result ?? sections;
    }

    private static void Describe(Type type, string path)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        // 活动对象的完整草稿、委托和引用树不公开为人物属性。
        if (path.Contains(".") && !type.IsValueType && !type.IsArray && type != typeof(string) && !type.IsGenericType) return;
        fields.Add(path, type);
        if (type.IsArray)
        {
            fields.Add(path + ".count", typeof(int));
            Describe(type.GetElementType(), path + "[]");
        }
        else if (!Scalar(type) && path.Split('.').Length < 8 && !type.IsGenericType && !typeof(Delegate).IsAssignableFrom(type))
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (!field.IsDefined(typeof(JsonIgnoreAttribute)) && !field.IsDefined(typeof(Friflo.Json.Fliox.IgnoreAttribute)))
                    Describe(field.FieldType, path + "." + field.Name);
        }
    }

    private static void Publish(Dictionary<string, Type> paths)
    {
        foreach (var key in paths.Keys) if (fields.ContainsKey(key)) throw new ArgumentException("人物字段重复 " + key);
        foreach (var pair in paths) fields.Add(pair.Key, pair.Value);
    }

    internal static object Native(ActorData data, string name)
    {
        if (!native.TryGetValue(name, out var member)) return null;
        return member is FieldInfo field ? field.GetValue(data) : ((PropertyInfo)member).GetValue(data);
    }

    /// <summary>可直接写入的普通整数列。自定义构造、版本迁移和嵌套结构仍由完整组件处理。</summary>
    internal static bool IntegerColumn(string field)
    {
        if (!field.StartsWith("person.", StringComparison.Ordinal) || !fields.TryGetValue(field, out var kind) || kind != typeof(int)) return false;
        var names = field.Split('.');
        return names.Length == 3 && records.TryGetValue(names[1], out var type) && formats[names[1]].Version == 1 &&
            type.GetFields(BindingFlags.Instance | BindingFlags.Public).Any(f => f.FieldType == typeof(int) &&
                (f.GetCustomAttribute<JsonPropertyAttribute>()?.PropertyName ?? f.Name) == names[2]);
    }

    internal static JObject Write(IComponent value)
    {
        var result = JObject.FromObject(value, JsonSerializer.Create(StableSaveJson.Settings));
        foreach (var token in result.Descendants().OfType<JValue>())
            if (token.Type == JTokenType.Float && (double.IsInfinity((double)token) || double.IsNaN((double)token)))
                throw new InvalidDataException("人物字段数值无效 " + token.Path);
        var format = formats[keys[value.GetType()]];
        if (format.Version > 1) result["$version"] = format.Version;
        return result;
    }

    internal static JObject Upgrade(string key, JObject value)
    {
        if (!formats.TryGetValue(key, out var format)) return value;
        int version = value.Value<int?>("$version") ?? 1;
        if (format.Version == version) return value;
        var upgraded = SaveDataVersioning.Upgrade(key, format.Version, format.Steps, value, version);
        upgraded["$version"] = format.Version;
        return upgraded;
    }

    internal static JObject Capture(ActorExtend actor)
    {
        JObject result = retained.TryGetValue(actor.Base.data, out var raw) ? (JObject)raw.DeepClone() : null;
        foreach (Type type in actor.E.GetComponentTypes())
            if (keys.TryGetValue(type, out string key))
                (result ??= new JObject())[key] = Write((IComponent)actor.E.GetComponent(type));
        return result;
    }

    internal static void Restore(ActorExtend actor, JObject data)
    {
        foreach (var pair in data)
        {
            try
            {
                if (!records.TryGetValue(pair.Key, out var type) || pair.Value is not JObject value)
                    throw new InvalidDataException("人物组件未登记或内容无效");
                var component = (IComponent)Upgrade(pair.Key, value).ToObject(type, JsonSerializer.Create(StableSaveJson.Settings));
                Write(component);
                actor.E.AddNonGeneric(component);
            }
            catch (Exception error) when (error is InvalidDataException or JsonException or FormatException or OverflowException or SaveVersionTooNewException)
            {
                retained.GetOrCreateValue(actor.Base.data)[pair.Key] = pair.Value.DeepClone();
                ModClass.I.WorldSaves.LastReport.Skip("人物 " + actor.Base.id, pair.Key, error.Message);
            }
        }
    }
}
