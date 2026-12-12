using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using NeoModLoader.api.attributes;
using UnityEngine;
using Cultiway.Utils.Extension;

namespace Cultiway.UI.CreatureInfoPages;

public sealed class SkillPage : MonoBehaviour, IWorldBoundCreatureInfoPage
{
    private Actor _actor;
    private UiScrollPane _list;
    private MonoObjPool<ActorSkillRow> _rowPool;

    public static void Setup(CreatureInfoPage page)
    {
        var component = page.gameObject.AddComponent<SkillPage>();
        var root = UiLayout.Create(page.transform, "SkillPageRoot", false, 246f, 208f, 4f);
        component._list = UiScrollPane.CreateVertical(root.transform, "Skills", 246f, 208f);
        component._rowPool = new MonoObjPool<ActorSkillRow>(ActorSkillRow.Prefab, component._list.Content,
            deactive_action: row => row.ClearWorldBinding());
    }

    [Hotfixable]
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var component = page.GetComponent<SkillPage>();
        component._actor = actor;
        component.Refresh();
    }

    private void Refresh()
    {
        _rowPool.Clear();
        ActorExtend actorExtend = _actor.GetExtend();
        foreach (var container in actorExtend.GetLearnedSkillsInOrder())
            _rowPool.GetNext().SetupReadOnly(container, null);
        foreach (ConstructionEntry entry in ConstructionEditing.Access.List(actorExtend))
        {
            ConstructionEntry current = entry;
            _rowPool.GetNext().SetupConstruction(current, () => WindowWanfaConstructionEditor.Open(current.Id, _actor));
        }
        using var grantedSkills = new ListPool<SourceGrantedSkillPresentation>();
        SourceGrantedSkillService.Collect(actorExtend, grantedSkills);
        for (var i = 0; i < grantedSkills.Count; i++)
        {
            SourceGrantedSkillPresentation granted = grantedSkills[i];
            if (granted.SkillContainer.IsNull) continue;
            string detail = string.IsNullOrEmpty(granted.DetailLocaleKey)
                ? string.Empty
                : granted.DetailLocaleKey.Localize();
            _rowPool.GetNext().SetupReadOnly(granted.SkillContainer, detail);
        }
        _list.ResetToTop();
    }

    public void ClearWorldBinding()
    {
        _actor = null;
        _rowPool.Clear();
    }
}
