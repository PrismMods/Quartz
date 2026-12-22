#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
internal static partial class ClassicRows {
    /// <summary>Facet's dropdown, with the classic row of dashes under its name: one per choice, the picked one longer and lit.</summary>
    internal static Control<int> Dropdown(VisualElement parent, string label, Bind<int> bind, Action<DropdownOptions> configure = null) {
        IList<string> items = null;
        Control<int> c = null;
        c = Controls.Dropdown(parent, label, bind, o => {
            configure?.Invoke(o);
            items = o.Items;
        });
        Dashes(c.Root, () => items?.Count ?? 0, () => c.Value);
        return c;
    }

    /// <inheritdoc cref="Dropdown(VisualElement, string, Bind{int}, Action{DropdownOptions})"/>
    internal static Control<T> Dropdown<T>(VisualElement parent, string label, Bind<T> bind, IList<T> values, Func<T, string> text,
        Action<DropdownOptions<T>> configure = null) {
        Control<T> c = Controls.Dropdown(parent, label, bind, values, text, configure);
        Dashes(c.Root, () => values.Count, () => values.IndexOf(c.Value));
        return c;
    }

    private static void Dashes(VisualElement row, Func<int> count, Func<int> index) {
        Sizes sz = Theme.For(row).Sizes;
        var line = new VisualElement { name = "dashes", pickingMode = PickingMode.Ignore };
        line.style.position = Position.Absolute;
        line.style.left = sz.Pad;   // Drop moves it under the name once the row has its block shape
        line.style.right = sz.Pad * 2f;
        line.style.bottom = 6f;
        line.style.height = 3f;
        line.style.flexDirection = FlexDirection.Row;
        line.style.overflow = Overflow.Hidden;
        row.Add(line);
        row.style.paddingBottom = 7f;   // the name sits over the dashes
        int shown = -1, at = -2;
        void Update() {
            int n = Math.Min(count(), MaxDashes), now = index();
            if(n == shown && now == at) return;
            (shown, at) = (n, now);
            line.Clear();
            for(int i = 0; i < n; i++) {
                var dash = new VisualElement { pickingMode = PickingMode.Ignore };
                dash.style.width = i == now ? 14f : 8f;
                dash.style.height = 3f;
                dash.style.marginRight = 3f;
                dash.style.flexShrink = 0f;
                Ui.SetRadius(dash, 1.5f);
                Paint.Bg(dash, i == now ? Role.Accent : Role.Off);
                if(i != now) dash.style.opacity = 0.7f;
                line.Add(dash);
            }
        }
        Update();
        Ui.Every(row, 200, Update);
    }
}
#endif
