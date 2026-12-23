#if CHINESENAME
using System;
using System.Collections.Generic;
using System.IO;
using Chinese_Name.Naming;
using Cultiway.Abstract;
using Newtonsoft.Json;
using strings;

namespace Cultiway.Content.Names;

/// <summary>为“中文名”的随物种模式补充人名和地名规则，保留玩家选用的其他预设和已有名称。</summary>
[Dependency(typeof(Actors))]
internal sealed class HumanNameDefaults : ICanInit
{
    /// <summary>东人姓氏词库标识。</summary>
    private const string Surnames = "cultiway:eastern-surname";
    /// <summary>东人名字词库标识。</summary>
    private const string GivenNames = "cultiway:eastern-given";
    /// <summary>已转换的东人姓名词表。</summary>
    private readonly Dictionary<List<string>, Word[]> words = new();

    /// <summary>人名按本人种族取，地名按文化来源取，姓氏继承交给中文名处理。</summary>
    public void Init()
    {
        NamingService service = NamingApi.Current;
        service.RegisterProvider(Surnames, request => EasternWords(request, true));
        service.RegisterProvider(GivenNames, request => EasternWords(request, false));
        var pack = new NamingPack
        {
            Format = NamingPack.CurrentFormat,
            Id = "cultiway:human-names",
            Label = "人类与东人命名",
            Supplemental = true,
            CultureBases = ["chinesename:classic"],
            Rules =
            {
                ["worldbox:person"] =
                [
                    new Rule
                    {
                        Id = "cultiway-human", Priority = 20,
                        When = { ["species"] = SA.human, ["kind"] = "sapient" },
                        Writing = NameWriting.Chinese, ChineseSeparator = "·", OriginalSeparator = " ",
                        Parts =
                        [
                            new Part { Id = "given", Pool = "chinesename:western-given" },
                            new Part { Id = "surname", Pool = "chinesename:western-surname" }
                        ]
                    },
                    new Rule
                    {
                        Id = "cultiway-eastern", Priority = 20,
                        When = { ["species"] = Actors.EasternHuman.id, ["kind"] = "sapient" },
                        Writing = NameWriting.Chinese, ChineseSeparator = "",
                        Parts =
                        [
                            new Part { Id = "surname", Provider = Surnames },
                            new Part { Id = "given", Provider = GivenNames }
                        ]
                    }
                ]
            }
        };
        string path = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "Names", "HumanPlaces.json");
        var places = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(path));
        AddPlaceRule(pack, "city", places["city"]);
        AddPlaceRule(pack, "kingdom", places["kingdom"]);
        service.RegisterDefaultPack(pack);
    }

    /// <summary>建村时可能没有创始人，按文化来源匹配原版人类。保留完整地名供迁居和历史记录引用。</summary>
    /// <param name="pack">随物种启用的命名包。</param>
    /// <param name="type">城市或国家。</param>
    /// <param name="names">原文和对应的中文音译。</param>
    private static void AddPlaceRule(NamingPack pack, string type, Dictionary<string, string> names)
    {
        string pool = "cultiway:human-" + type;
        var weights = new Dictionary<string, double>();
        foreach (var pair in names)
        {
            string id = pool + "-" + pair.Key.ToLowerInvariant();
            pack.Words.Add(new Word { Id = id, Text = pair.Key, Chinese = pair.Value });
            weights.Add(id, 1);
        }
        pack.Pools.Add(pool, weights);
        pack.Rules["worldbox:" + type] =
        [
            new Rule
            {
                Id = "cultiway-human-" + type, Priority = 20,
                When = { ["culture-species"] = SA.human },
                Writing = NameWriting.Chinese,
                Parts = [new Part { Id = "name", Pool = pool }]
            }
        ];
    }

    /// <summary>按文化和性别查表，每张词表仅转换一次。</summary>
    /// <param name="request">中文名提供的人物信息。</param>
    /// <param name="surname">取姓氏时为真，取名字时为假。</param>
    private Word[] EasternWords(NameRequest request, bool surname)
    {
        Culture culture = request.Culture is long id ? World.world?.cultures.get(id) : null;
        string style = EasternHumanNameLibrary.StyleOf(culture);
        if (!EasternHumanNameLibrary.TryGet(style, out NameStyleData data) || data.unit == null)
            return Array.Empty<Word>();

        bool female = request.Inputs.TryGetValue("sex", out object sex) && sex is "female";
        List<string> list = surname ? data.unit.surnames : female ? data.unit.given_female : data.unit.given_male;
        if (list == null) return Array.Empty<Word>();
        if (words.TryGetValue(list, out Word[] cached)) return cached;

        string part = surname ? "surname" : female ? "female" : "male";
        Word[] result = new Word[list.Count];
        for (int i = 0; i < list.Count; i++)
            result[i] = new Word { Id = $"cultiway:{part}-{style}-{i}", Text = list[i], Chinese = list[i] };
        return words[list] = result;
    }
}
#endif
