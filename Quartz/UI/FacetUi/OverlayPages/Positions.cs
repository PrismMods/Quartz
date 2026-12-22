#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Features.Overlay;
using Quartz.UI.Utility;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.OverlayPages;
/// <summary>
/// The classic arrange screen's Saved Positions panel and its Bring Overlays On Screen button. Prism's shared layout editor has
/// no room for a mod's own buttons, so they are on Overlay ▸ General.
/// </summary>
internal static class Positions {
    private static string scope = SavedPositions.All, pending = "", recovered = "";

    internal static void Card(VisualElement p) {
        recovered = "";
        VisualElement card = Controls.Card(p, "SAVEDPOS_HEADING");
        string[] scopes = [SavedPositions.All, .. SavedPositions.Overlays().Select(s => s.Id)];
        if(!scopes.Contains(scope)) scope = SavedPositions.All;
        Controls.Dropdown(card, "SAVEDPOS_SCOPE_LABEL", Bind.To(() => scope, v => scope = v), scopes, Name, o => {
            o.Id = "SAVEDPOS_SCOPE_LABEL";
            o.Undoable = false;
        });
        Control<string> name = Controls.Text(card, "", Bind.To(() => pending, v => pending = v ?? ""), o => {
            o.Id = "SAVEDPOS_NAME";
            o.Placeholder = "SAVEDPOS_NAME";
            o.MaxLength = 40;
            o.Undoable = false;
            o.Live = v => pending = v ?? "";
        });
        if(name?.Input?.parent is { } bar) {
            Button save = ShellRows.Primary(Ui.Btn(bar, "SAVEDPOS_SAVE", () => {
                SavedPositions.Save(pending, scope);
                pending = "";
                (name.Input as TextField)?.SetValueWithoutNotify("");
                QuartzShell.Surface?.Refresh();
            }));
            save.name = "SAVEDPOS_SAVE";
            save.style.marginLeft = Theme.For(save).Sizes.Gap;
            save.style.marginRight = 0f;
            Words.Tip(save, "DESC_SAVEDPOS_SAVE_ALL");
        }
        Controls.Repeat(card, () => SavedPositions.For(scope), s => ShellRows.ItemKey(s, 0), Slot);
        Controls.Action(card, "", "REORGANIZE_RECOVER", () => {
            int moved = Reorganizer.PullAllOnScreen();
            recovered = moved > 0 ? string.Format(QuartzHost.Translate("REORGANIZE_RECOVERED"), moved) : QuartzHost.Translate("REORGANIZE_RECOVERED_NONE");
            QuartzShell.Surface?.Refresh();
        }, o => {
            o.Id = "REORGANIZE_RECOVER";
            o.Tooltip = "DESC_REORGANIZE_RECOVER";
        });
        Controls.Info(card, "", () => recovered, (InfoOptions o) => {
            o.Id = "REORGANIZE_RECOVERED";
            o.VisibleWhen = () => recovered.Length > 0;
        });
    }

    private static string Name(string id) => id == SavedPositions.All ? "SAVEDPOS_ALL"
        : SavedPositions.Overlays().Find(o => o.Id == id)?.Name?.Invoke() ?? id;

    private static void Slot(VisualElement box, SavedPosition slot) {
        Control<string> name = Controls.Text(box, "", Bind.To(() => slot.Name, v => SavedPositions.Rename(slot, v)), o => {
            o.Id = "menu-savedpos-name";
            o.MaxLength = 40;
            o.Undoable = false;
            o.Tooltip = "DESC_SAVEDPOS_RENAME";
        });
        if(name?.Input?.parent is not { } bar) return;
        Button load = ShellRows.Primary(Ui.Btn(bar, "SAVEDPOS_LOAD", () => SavedPositions.Load(slot)));
        load.name = "menu-savedpos-load";
        load.style.marginLeft = Theme.For(load).Sizes.Gap;
        Words.Tip(load, "DESC_SAVEDPOS_LOAD");
        Button delete = ShellRows.Hold(Ui.Btn(bar, "SAVEDPOS_DELETE", null), () => SavedPositions.Delete(slot));
        delete.name = "menu-savedpos-delete";
        delete.style.marginRight = 0f;
        Words.Tip(delete, "DESC_SAVEDPOS_DELETE");
    }
}
#endif
