using Quartz.Core;
using Quartz.Overlay;
using Quartz.UI;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Addons;
// Where the player put an addon's overlay: a field of the addon's settings class, marked [Ignore]. X and Y are 1080p
// pixels from the anchor (0-8 from the top left, as OverlayAnchor), y up.
public sealed class OverlayPlacement {
    public int Anchor = (int)OverlayAnchor.BottomRight;
    public bool AnchorClosest = true;
    public float X = -24f, Y = 24f;
    public float Size = 1f;
    public float Rotation;
}
// An addon's own movable overlay (AddonContext.CreateOverlay). The player arranges it with Quartz's own overlays.
internal sealed class AddonOverlay : MonoBehaviour {
    private const int SortingOrder = 32753; // under every overlay of Quartz's own
    private RectTransform root;
    private GraphicRaycaster raycaster;
    private GameObject drag;
    private OverlayPlacement place;
    private Vector2 factor;
    internal static RectTransform Create(string id, string label, OverlayPlacement place, Action save, out GameObject canvas) {
        canvas = UnityUtils.CreateOverlayCanvas("QuartzAddonCanvas " + id, MainCore.Root.transform, SortingOrder, out GraphicRaycaster raycaster);
        GameObject rootObj = new("Overlay");
        rootObj.transform.SetParent(canvas.transform, false);
        RectTransform root = rootObj.AddComponent<RectTransform>();
        AddonOverlay self = canvas.AddComponent<AddonOverlay>();
        self.root = root;
        self.raycaster = raycaster;
        self.place = place;
        self.drag = ReorganizeHandle.CreateDragSurface(
            root, () => MainCore.Tr.Get(Quartz.UI.Generator.GenerateUI.LocaleKeyFromText("ADDON_", label), label), () => { self.Store(); save(); }, ignoreLayout: true);
        ReorganizeHandle.SetAnchorSource(self.drag, () => place.AnchorClosest, a => {
            OverlayAnchors.Rebase(root, () => { place.Anchor = (int)a; self.Place(); });
            self.Store();
            save();
        });
        ReorganizeHandle.SetSizeSource(self.drag, () => place.Size, v => { place.Size = v; self.Place(); }, 0.2f, 4f);
        ReorganizeHandle.SetRotationSource(self.drag, () => place.Rotation, v => { place.Rotation = v; self.Place(); });
        self.Place();
        return root;
    }
    private void Update() {
        bool on = AddonContext.Arranging;
        if(raycaster.enabled != on) raycaster.enabled = on;
        if(drag.activeSelf != on) drag.SetActive(on);
        // Quartz moves the rect itself while the player arranges; otherwise the settings are what counts.
        if(on) Store();
        else if(factor != OverlayCalibration.Factor()) Place();
    }
    private void Place() {
        factor = OverlayCalibration.Factor();
        OverlayAnchors.Pin(root, OverlayAnchors.Parse(place.Anchor));
        root.anchoredPosition = OverlayCalibration.Scale(new Vector2(place.X, place.Y));
        root.localEulerAngles = new Vector3(0f, 0f, place.Rotation);
        float size = Mathf.Clamp(place.Size, 0.2f, 4f);
        root.localScale = new Vector3(size, size, 1f);
    }
    private void Store() {
        Vector2 at = OverlayCalibration.Unscale(root.anchoredPosition);
        place.X = at.x;
        place.Y = at.y;
    }
}
