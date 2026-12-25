using Cultiway.Abstract;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>原版书型只管封面和读完事件。历史编号继续可读，综合卷的分类来自目录。</summary>
public class BookTypes : ExtendLibrary<BookTypeAsset, BookTypes>
{
    public static BookTypeAsset Cultibook { get; private set; }
    public static BookTypeAsset Elixirbook { get; private set; }
    public static BookTypeAsset Skillbook { get; private set; }
    public static BookTypeAsset Compendium { get; private set; }
    protected override bool AutoRegisterAssets() => true;

    protected override void OnInit()
    {
        foreach (var type in new[] { Cultibook, Elixirbook, Skillbook, Compendium })
        {
            type.requirement_check = (_, _) => false;
            type.name_template = WorldboxGame.NameGenerators.Cultibook.id;
            type.path_icons = "cultibook/";
            var options = type.GetExtend<BookTypeAssetExtend>();
            options.custom_cover_name = "cultibook";
            options.instance_read_action = (actor, book, _) => Scholarship.Study(actor, book);
        }
        foreach (var topic in Scholarship.Topics)
            if (topic.Binding() != Compendium) topic.Binding().GetExtend<BookTypeAssetExtend>().subject = topic.Key;
    }
}
