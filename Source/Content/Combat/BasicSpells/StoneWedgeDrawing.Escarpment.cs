using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class StoneWedgeDrawing
{
    /// <summary>地裂从墙前的石脚往后张开，三层岩脊沿裂线抬起，最前端贴着真实施力点。</summary>
    /// <param name="view">以真实石脚为原点的投影。</param>
    /// <param name="age">从原术起手经过的秒数。</param>
    /// <param name="raised">原楔已经顶出的程度。</param>
    /// <param name="after">结算之后的秒数，未结算为负数。</param>
    /// <param name="struck">是否确认建筑扣血。</param>
    /// <param name="load">已蓄起的程度。</param>
    /// <param name="settle">整体回收进度。</param>
    /// <param name="contact">相对石脚的真实建筑触点。</param>
    private void DrawEscarpment(WedgeView view, float age, float raised, float after, bool struck,
        float load, float settle, Vector2 contact)
    {
        float scale = Min(appearance.At(age - .015f, appearance.Seconds), 5f);
        float extent = (scale - 1f) / 4f;
        if (struck)
            settle = SmoothStep(0f, 1f, InverseLerp(.07f, .53f, after));
        float window = load * (1f - settle) * (after >= 0f && !struck ? raised : 1f);
        if (extent * window <= .02f) return;

        float heel = -Lerp(.35f, 12.2f, extent) * Sqrt(window);
        float spread = Lerp(.24f, 4.1f, extent) * Sqrt(window);
        float front = Min(StoneWedgeCast.Setback, Vector2.Dot(contact, view.Forward)) * raised;
        ground.Poly(Ink, .76f * window, view.At(heel, 0f), view.At(heel * .77f, -spread),
            view.At(-.28f, -spread * .78f), view.At(front, 0f),
            view.At(-.18f, spread * .69f), view.At(heel * .71f, spread * .82f));
        Vector2 split = view.At(heel * .52f, -spread * .18f);
        ground.Bar(view.At(heel, 0f), split, 3f, Cut, window);
        ground.Bar(split, view.At(front, 0f), 3.1f, Rim, window);
        ground.Bar(split, view.At(heel * .71f, spread * .82f), 2.1f, Cut, window);
        ground.Bar(view.At(heel * .31f, -spread * .11f), view.At(heel * .61f, -spread * .76f), 1.9f, Cut, window);
        ground.Bar(view.At(heel * .31f, -spread * .11f), view.At(heel * .48f, spread * .74f), 2.4f, Cut, window);

        // 两翼较晚隆起，中央楔脊把侧向的石面收束到同一个真实触点。
        float lift = struck ? Lerp(1.12f, .76f, InverseLerp(0f, .21f, after)) : 1f;
        DrawRidge(view, heel * .86f, front * .69f, -spread * .48f, spread * .52f,
            Lerp(.18f, 4.45f, extent) * SmoothStep(0f, 1f, InverseLerp(.09f, .60f, raised)),
            window, false);
        DrawRidge(view, heel, front, 0f, spread * .56f,
            Lerp(.22f, 7.4f, extent) * lift * SmoothStep(0f, 1f, InverseLerp(0f, .84f, raised)),
            window, struck);
        DrawRidge(view, heel * .72f, front * .56f, spread * .59f, spread * .36f,
            Lerp(.12f, 3.65f, extent) * SmoothStep(0f, 1f, InverseLerp(.25f, 1f, raised)) * (1f - settle),
            window, false);
        if (struck)
        {
            // 墙脚只在确认扣血时亮起，亮纹沿岩层折回，结束时仍留出消退的暗拍。
            float impact = 1f - SmoothStep(0f, 1f, InverseLerp(.035f, .22f, after));
            Vector2 tip = view.At(front, 0f, StoneWedgeCast.ContactHeight);
            Vector2 seam = view.At(Lerp(heel, front, .58f), spread * .17f,
                Lerp(.12f, 2.1f, extent) * window);
            rock.Bar(tip, seam, 4.5f, Contact, impact * extent);
            rock.Bar(seam, view.At(heel * .69f, spread * .36f, window * extent), 2.5f, Rim, impact * extent);
        }
    }

    /// <summary>把一层岩脊画成开裂的斜顶、厚侧壁和两道断层。</summary>
    /// <param name="view">石脚的投影。</param>
    /// <param name="heel">岩层从地面抬起的后沿。</param>
    /// <param name="front">岩层向建筑伸到的前沿。</param>
    /// <param name="side">岩层横向位置。</param>
    /// <param name="width">岩层最大半宽。</param>
    /// <param name="height">岩脊峰高。</param>
    /// <param name="window">收势时同步缩落和回暗的程度。</param>
    /// <param name="struck">中央楔脊是否在这一拍确认建筑受伤。</param>
    private void DrawRidge(WedgeView view, float heel, float front, float side, float width, float height,
        float window, bool struck)
    {
        height *= window;
        if (height < .04f) return;
        float near = view.Across.y > 0f ? -1f : 1f;
        Vector2 back = view.At(heel, side);
        Vector2 foot = view.At(heel * .51f, side + near * width);
        Vector2 shoulder = view.At(heel * .67f, side - near * width * .43f, height * .42f);
        Vector2 summit = view.At(Lerp(heel, front, .67f), side, height);
        Vector2 ledge = view.At(Lerp(heel, front, .52f), side + near * width * .79f, height * .52f);
        Vector2 tip = view.At(front, side * .46f, StoneWedgeCast.ContactHeight * window);
        Vector2 edge = view.At(front * .80f, side * .55f + near * width * .25f);
        rock.Poly(Ink, window, back, shoulder, summit, tip, edge, foot);
        rock.Poly(Dark, window, back, ledge, summit, tip, edge, foot);
        rock.Poly(Cut, window, back, shoulder, summit, ledge);
        rock.Poly(Light, window, shoulder, summit, tip, ledge);
        rock.Poly(Stone, window, foot, ledge, tip, edge);
        rock.Poly(Cut, window, Vector2.Lerp(foot, ledge, .41f), ledge, Vector2.Lerp(ledge, tip, .66f),
            Vector2.Lerp(edge, tip, .24f), Vector2.Lerp(foot, edge, .56f));
        Vector2 split = Vector2.Lerp(shoulder, summit, .61f);
        Vector2 splitFoot = Vector2.Lerp(foot, edge, .43f);
        rock.Bar(split, ledge, 1.25f, Dark, window);
        rock.Bar(ledge, splitFoot, 1.6f, Ink, window);
        rock.Bar(Vector2.Lerp(shoulder, summit, .30f), Vector2.Lerp(back, ledge, .60f), 1.5f, Stone, window);
        rock.Bar(summit, tip, 2.6f, struck ? Contact : Rim, window);
    }
}
