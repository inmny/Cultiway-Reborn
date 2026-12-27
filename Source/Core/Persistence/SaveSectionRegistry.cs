using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Persistence;

/// <summary>一个玩法独立维护的数据部分，使用稳定编号而非代码类型名称。</summary>
public abstract class SaveSection<TContext>
{
    /// <summary>长期保持稳定的部分编号。</summary>
    public string Id { get; }
    /// <summary>玩家可读的部分名称，本地化由登记方提供。</summary>
    public string Name { get; }
    /// <summary>当前数据版本，与模组发布版本独立。</summary>
    public int Version { get; }
    /// <summary>从正式版本起连续保留的数据转换。</summary>
    public IReadOnlyList<ISaveMigration> Migrations { get; }
    /// <summary>需要先于人物属性计算恢复的定义和物件。</summary>
    public bool BeforeActors { get; set; }

    /// <summary>登记版本和转换；同一部分不维护旧版玩法实现。</summary>
    protected SaveSection(string id, string name, int version, IReadOnlyList<ISaveMigration> migrations)
    {
        Id = id;
        Name = name;
        Version = version;
        Migrations = migrations ?? Array.Empty<ISaveMigration>();
        SaveDataVersioning.Validate(id, version, Migrations);
    }

    /// <summary>采集稳定记录；没有内容时返回空。</summary>
    internal abstract JObject Capture(TContext context);
    /// <summary>完整保存直接向外层写入，部分查询仍可独立取得对象树。</summary>
    internal abstract void Write(JsonWriter writer, TContext context);
    /// <summary>在转换后检查记录，再恢复当前玩法状态。</summary>
    internal abstract void Restore(TContext context, JObject data);
}

/// <summary>为具体玩法绑定强类型数据，不保存委托或运行时上下文。</summary>
public sealed class SaveSection<TContext, TData> : SaveSection<TContext> where TData : class
{
    /// <summary>当前玩法的数据采集。</summary>
    private readonly Func<TContext, TData> capture;
    /// <summary>当前玩法的数据恢复。</summary>
    private readonly Action<TContext, TData> restore;
    /// <summary>在改动对象前检查外部存档数据。</summary>
    private readonly Action<TData> validate;
    /// <summary>每份记录使用独立的序列化器。</summary>
    private readonly JsonSerializerSettings settings;

    /// <summary>登记一个实际使用的数据部分；检查只在读取边界执行。</summary>
    public SaveSection(string id, string name, int version, Func<TContext, TData> capture,
        Action<TContext, TData> restore, Action<TData> validate = null,
        IReadOnlyList<ISaveMigration> migrations = null, JsonSerializerSettings settings = null)
        : base(id, name, version, migrations)
    {
        this.capture = capture;
        this.restore = restore;
        this.validate = validate;
        this.settings = settings ?? StableSaveJson.Settings;
    }

    /// <summary>仅采集明确的数据记录。</summary>
    internal override JObject Capture(TContext context)
    {
        return Encode(capture(context));
    }

    internal override void Write(JsonWriter writer, TContext context)
    {
        TData data = capture(context);
        if (data == null) return;
        validate?.Invoke(data);
        writer.WritePropertyName(Id);
        writer.WriteStartObject();
        writer.WritePropertyName("version");
        writer.WriteValue(Version);
        writer.WritePropertyName("data");
        JsonSerializer.Create(settings).Serialize(writer, data);
        writer.WriteEndObject();
    }

    internal JObject Encode(TData data)
    {
        if (data == null) return null;
        validate?.Invoke(data);
        return JObject.FromObject(data, JsonSerializer.Create(settings));
    }

    /// <summary>反序列化及检查全部完成后才改写游戏对象。</summary>
    internal override void Restore(TContext context, JObject data)
    {
        TData record = data.ToObject<TData>(JsonSerializer.Create(settings));
        if (record == null) throw new InvalidDataException("资料为空");
        validate?.Invoke(record);
        restore(context, record);
    }
}

/// <summary>人物和世界共用的分部分保存读取流程；失败只影响对应部分。</summary>
public sealed class SaveSectionRegistry<TContext>
{
    /// <summary>外层格式只描述组织方式，不随每次发布变化。</summary>
    public const int FormatVersion = 1;
    /// <summary>按稳定编号查找已有部分。</summary>
    private readonly Dictionary<string, SaveSection<TContext>> sections = new(StringComparer.Ordinal);
    /// <summary>明确保留恢复顺序，不依赖不同运行环境中字典的遍历顺序。</summary>
    private readonly List<SaveSection<TContext>> orderedSections = new();

    /// <summary>注册稳定编号，同号重复是开发错误。</summary>
    public void Register(SaveSection<TContext> section)
    {
        if (typeof(TContext) == typeof(ActorExtend) && !sections.ContainsKey(section.Id))
            PersonRecords.DescribeSection(section.GetType().GenericTypeArguments[1], section.Id);
        sections.Add(section.Id, section);
        orderedSections.Add(section);
    }

    /// <summary>只读查询只采集请求的段，避免触发无关玩法的全量存档。</summary>
    internal JObject Project(TContext context, string id) => sections.TryGetValue(id, out var section) ? section.Capture(context) : null;

    /// <summary>写入当前格式及各部分独立版本，不创建没有内容的部分。</summary>
    public string Capture(TContext context, string modVersion)
    {
        return WriteRoot(modVersion, writer =>
        {
            writer.WriteStartObject();
            foreach (var section in orderedSections) section.Write(writer, context);
            writer.WriteEndObject();
        });
    }

    /// <summary>离线人物用同一份注册信息封装已经确定的组件，无须先向活动世界分配实体。</summary>
    internal string PackSection<TData>(string id, TData data, string modVersion) where TData : class
    {
        var section = (SaveSection<TContext, TData>)sections[id];
        var payload = new JObject { [id] = new JObject { ["version"] = section.Version, ["data"] = section.Encode(data) } };
        return Pack(payload, modVersion);
    }

    /// <summary>活动对象和独立档案使用相同的外层格式。</summary>
    internal static string Pack(JObject payload, string modVersion)
    {
        return WriteRoot(modVersion, writer => payload.WriteTo(writer));
    }

    /// <summary>同一份格式用于在线对象、离线记录和原始分段。避免构造整个世界的中间对象树。</summary>
    private static string WriteRoot(string modVersion, Action<JsonWriter> sections)
    {
        using var text = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        using var writer = new JsonTextWriter(text);
        writer.WriteStartObject();
        writer.WritePropertyName("formatVersion");
        writer.WriteValue(FormatVersion);
        writer.WritePropertyName("modVersion");
        writer.WriteValue(modVersion);
        writer.WritePropertyName("sections");
        sections(writer);
        writer.WriteEndObject();
        writer.Flush();
        return text.ToString();
    }

    /// <summary>先解析外层，再独立转换每一部分；输入原文始终保持不变。</summary>
    /// <param name="context">当前操作使用的资料。</param>
    /// <param name="json">当前操作使用的资料。</param>
    /// <param name="report">本次读取的转换与跳过报告。</param>
    /// <param name="owner">资料所属对象的编号。</param>
    /// <param name="select">当前操作使用的资料。</param>
    /// <param name="reportUnknown">当前操作使用的资料。</param>
    public void Restore(TContext context, string json, SaveLoadReport report, string owner,
        Func<SaveSection<TContext>, bool> select = null, bool reportUnknown = true)
    {
        if (string.IsNullOrEmpty(json)) return;
        JObject payload;
        try
        {
            JObject root = JObject.Parse(json);
            if (root["formatVersion"]?.Type != JTokenType.Integer ||
                root.Value<long>("formatVersion") != FormatVersion || root["sections"] is not JObject data)
                throw new InvalidDataException("不支持的存档格式或缺少内容");
            payload = data;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or FormatException or OverflowException)
        {
            if (reportUnknown) report.Skip(owner, "存档格式", error.Message);
            return;
        }

        foreach (JProperty item in payload.Properties())
            if (reportUnknown && !sections.ContainsKey(item.Name)) report.Skip(owner, item.Name, "对应玩法已删除或当前版本尚不支持");

        foreach (SaveSection<TContext> section in orderedSections)
        {
            if (select != null && !select(section)) continue;
            if (!payload.TryGetValue(section.Id, out JToken token)) continue;
            try
            {
                if (token is not JObject part || part["data"] is not JObject data ||
                    part["version"]?.Type != JTokenType.Integer)
                    throw new InvalidDataException("资料缺少版本或内容");
                int version = part.Value<int>("version");
                JObject current = SaveDataVersioning.Upgrade(section.Id, section.Version, section.Migrations, data, version);
                section.Restore(context, current);
                if (version < section.Version) report.Upgraded++;
            }
            catch (Exception error) when (error is JsonException or InvalidDataException or
                                              SaveVersionTooNewException or FormatException or OverflowException ||
                                          error is TargetInvocationException
                                          {
                                              InnerException: ArgumentException or JsonException
                                              or InvalidDataException
                                          })
            {
                // Mono 的 JSON 构造调用会包裹参数错误，只展开明确的数据错误，不吞掉其他程序异常。
                if (error is TargetInvocationException wrapped) error = wrapped.InnerException;
                report.Skip(owner, section.Name, error.Message);
                ModClass.LogWarning($"{owner} 的 {section.Name} 未恢复：{error}");
            }
        }
    }
}
