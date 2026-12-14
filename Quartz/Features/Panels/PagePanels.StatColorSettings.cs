using Quartz.Overlay;
using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using UnityEngine;
namespace Quartz.Features.Panels;
internal static partial class PagePanels {
    private static void BuildLabelInput(
        Transform parent, string key, string fallback, string value, string defaultStatId, Action<string> set
    ) {
        GenerateUI.AddLocalizedMutedText(GenerateUI.Row(parent, 32f), key, fallback);
        UIInput input = GenerateUI.Input(
            GenerateUI.Row(parent), "", value,
            v => set(v ?? ""),
            PanelsOverlay.FindStat(defaultStatId) is { } stat ? PanelsOverlay.LocalizedStatLabel(stat) : defaultStatId,
            null, null, 0f
        );
        input.InputField.characterLimit = 32;
        input.Rect.AddToolTip(
            "DESC_PANEL_CUSTOM_LABEL",
            "Text shown before this stat's value. Leave empty to use the default name."
        );
    }
    private static void BuildStatColorSettings(
        Transform parent, StatEntry entry, Action save, Action rebuild, string idp, Action refreshRow
    ) {
        StatColor color = entry.EnsureColor();
        bool hasRatio = StatColor.HasRatio(entry.Id);
        if(entry.Id == "image") BuildImageSettings(parent, entry, save, idp, refreshRow);
        if(entry.Id == "musicmaptime") {
            BuildLabelInput(parent, "PANEL_MUSIC_LABEL", "Music Label", entry.Label, "musictime",
                v => { entry.Label = v; save(); });
            BuildLabelInput(parent, "PANEL_MAP_LABEL", "Map Label", entry.MapLabel, "maptime",
                v => { entry.MapLabel = v; save(); });
        } else if(entry.Id is not ("text" or "image")) {
            BuildLabelInput(parent, "PANEL_CUSTOM_LABEL", "Label", entry.Label, entry.Id,
                v => { entry.Label = v; save(); });
        }
        if(entry.Id == "fps") {
            GenerateUI.SnapSlider(
                parent, "FPS Update Interval", "overlay_fps_smooth",
                0f, 0f, 2f, MainCore.Conf.FpsRefreshInterval, "0.00 s", 0.05f,
                v => MainCore.Conf.FpsRefreshInterval = v,
                null,
                () => MainCore.ConfMgr.RequestSave()
            ).Rect.AddToolTip(
                "DESC_OVERLAY_FPS_SMOOTH",
                "How long the FPS counter holds each value before updating. "
                + "0 = every frame; higher makes the number tick more slowly and steadily.");
        }
        GenerateUI.Toggle(
            GenerateUI.Row(parent),
            false,
            color.Enabled,
            v => { color.Enabled = v; save(); },
            "Custom Color",
            idp + "_statcolor_on"
        ).Rect.AddToolTip(
            "DESC_PANEL_STATCOLOR_ON",
            "Tints this stat's value by blending the colors below across the stat's own 0–100% range."
        );
        if(StatColor.IsBpm(entry.Id)) {
            UISlider maxBpm = GenerateUI.Slider(
                GenerateUI.Row(parent),
                8000f, 1f, 9999f, color.MaxBpm,
                v => Mathf.Clamp(Mathf.Round(v), 1f, 9999f), null, null,
                "Color Max BPM", idp + "_statcolor_maxbpm"
            );
            maxBpm.Format = "0 BPM";
            maxBpm.OnChanged = v => color.MaxBpm = v;
            maxBpm.OnComplete = v => { color.MaxBpm = v; save(); };
            maxBpm.Rect.AddToolTip(
                "DESC_PANEL_STATCOLOR_MAXBPM",
                "BPM that maps to the 100% end of the gradient."
            );
        }
        for(int i = 0; i < color.Points.Count; i++) {
            ColorPoint point = color.Points[i];
            if(hasRatio) {
                RectTransform posRow = GenerateUI.Row(parent);
                UISlider pos = GenerateUI.Slider(
                    posRow,
                    100f, 0f, 100f, point.Pos * 100f,
                    v => Mathf.Clamp(Mathf.Round(v * 2f) * 0.5f, 0f, 100f), null, null,
                    "Position", idp + "_statcolor_pos"
                );
                pos.Format = "0.#' %'";
                pos.OnChanged = v => point.Pos = v * 0.01f;
                pos.OnComplete = v => {
                    point.Pos = v * 0.01f;
                    color.SortPoints();
                    save();
                };
                if(color.Points.Count > 1) {
                    GenerateUI.MiniButton(posRow, "X", "DELETE_SHORT", -8f, 44f, () => {
                        color.Points.Remove(point);
                        save();
                        rebuild();
                    });
                }
            }
            GenerateUI.ColorPicker(
                GenerateUI.Row(parent),
                Color.white,
                point.GetColor(),
                c => point.SetColor(c),
                c => { point.SetColor(c); save(); },
                "Color",
                idp + "_statcolor_color"
            );
            if(!hasRatio && color.Points.Count > 1) {
                GenerateUI.MiniButton(GenerateUI.Row(parent, 40f), "X", "DELETE_SHORT", -8f, 44f, () => {
                    color.Points.Remove(point);
                    save();
                    rebuild();
                });
            }
        }
        if(hasRatio && color.Points.Count < 8) {
            GenerateUI.Button(
                GenerateUI.Row(parent),
                () => {
                    float pos = color.Points.Count > 0 ? 0.5f : 1f;
                    color.Points.Add(new ColorPoint(pos, color.Evaluate(pos)));
                    color.SortPoints();
                    save();
                    rebuild();
                },
                "+ Add Color",
                idp + "_statcolor_add"
            ).SetSecondary();
        }
        if(hasRatio) {
            GenerateUI.Toggle(
                GenerateUI.Row(parent),
                false,
                color.UsePerfect,
                v => { color.UsePerfect = v; save(); },
                "Perfect Color (100%)",
                idp + "_statcolor_perfect"
            ).Rect.AddToolTip(
                "DESC_PANEL_STATCOLOR_PERFECT",
                "Overrides the gradient with this color while the stat sits at exactly 100% — v1's gold accuracy."
            );
            GenerateUI.ColorPicker(
                GenerateUI.Row(parent),
                new Color(1f, 0.854902f, 0f, 1f),
                color.Perfect.GetColor(),
                c => color.Perfect.SetColor(c),
                c => { color.Perfect.SetColor(c); save(); },
                "Perfect Color",
                idp + "_statcolor_perfectcolor"
            );
        }
    }
    private static void BuildImageSettings(
        Transform parent, StatEntry entry, Action save, string idp, Action refreshRow
    ) {
        GenerateUI.Button(
            GenerateUI.Row(parent),
            () => {
                string picked = PickPanelImage();
                if(string.IsNullOrEmpty(picked)) return;
                entry.Image = picked;
                save();
                refreshRow();
            },
            "Choose Image",
            idp + "_image_choose"
        ).Rect.AddToolTip(
            "DESC_PANEL_IMAGE_CHOOSE",
            "Pick a PNG or JPG. A bare file name is looked up in the PanelImages folder, "
            + "so a config stays portable when the image lives there."
        );
        GenerateUI.Button(
            GenerateUI.Row(parent),
            () => FileDialog.Reveal(PanelsOverlay.EnsureImagesDir()),
            "Open Images Folder",
            idp + "_image_folder"
        ).SetSecondary();
        GenerateUI.SnapSlider(
            parent, "Image Size", idp + "_image_size",
            1f, PanelsOverlay.MinImageScale, PanelsOverlay.MaxImageScale, entry.ImageScale,
            "0.00 x", 0.05f,
            v => { entry.ImageScale = v; PanelsOverlay.MarkImagesDirty(); }, null, save
        ).Rect.AddToolTip(
            "DESC_PANEL_IMAGE_SIZE",
            "Image height as a multiple of this panel's font size."
        );
    }
    private static string PickPanelImage() {
        try {
            return FileDialog.PickFile(
                PanelsOverlay.EnsureImagesDir(), "Image", ["png", "jpg", "jpeg"],
                "Select panel image"
            );
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(PagePanels)}] panel image PickFile failed: {e}");
            return null;
        }
    }
}
