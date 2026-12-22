using Quartz.Async;
using Quartz.Core;
using Quartz.IO;
using Quartz.Localization;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Quartz.Compat.Game;
namespace Quartz.UI.Factory.Page;
internal static class PageProfiles {
    private static RectTransform listContainer;
    private static TextMeshProUGUI statusText;
    private static UIInput nameInput;
    private static string pendingName = "";
    public static void Create(RectTransform parent) {
        pendingName = "";
        RectTransform content = Quartz.UI.Factory.PageFactory.CreateScrollablePage(parent);
        var headerRow = GenerateUI.Row(content.transform);
        var headerText = GenerateUI.AddTextH1(headerRow);
        headerText.gameObject.AddComponent<TextLocalization>().Init("PROFILES", "Profiles");
        var hintRow = GenerateUI.Row(content.transform, 54f);
        var hintText = GenerateUI.AddMutedText(hintRow, 17f, 0.45f, true);
        GenerateUI.WrapGrow(hintText);
        hintText.gameObject.AddComponent<TextLocalization>().Init(
            "PROFILE_HINT",
            "Every setting lives in the active profile. Export a profile before updating the mod manually, then import it back if your UserData gets replaced."
        );
        var addRow = GenerateUI.Row(content.transform);
        nameInput = GenerateUI.Input(
            addRow,
            null,
            null,
            value => pendingName = value,
            "Profile Name",
            MainCore.Spr.Get(UISprite.Users128),
            "profile_name"
        );
        nameInput.Placeholder.gameObject.AddComponent<TextLocalization>().Init("PROFILE_NAME", "Profile Name");
        nameInput.InputField.characterLimit = 32;
        UIButton addBtn = GenerateUI.Button(addRow, AddProfile, "Create Profile", "profile_add");
        {
            var br = addBtn.Rect;
            br.pivot = new(1f, 1f);
            br.anchorMin = new(1f, 1f);
            br.anchorMax = new(1f, 1f);
            br.sizeDelta = new(160f, 50f);
            br.anchoredPosition = Vector2.zero;
        }
        addBtn.Rect.AddToolTip(
            "DESC_PROFILE_ADD",
            "Creates a new profile from your current settings and switches to it."
        );
        var ioRow = GenerateUI.Row(content.transform);
        GenerateUI.ButtonRow(ioRow);
        UIButton importBtn = GenerateUI.Button(ioRow, ImportProfile, "Import", "profile_import");
        GenerateUI.FixWidth(importBtn, 160f);
        importBtn.Rect.AddToolTip(
            "DESC_PROFILE_IMPORT",
            "Loads a .qprofile (or legacy .krprofile) file as a new profile. It won't be selected automatically."
        );
        UIButton folderBtn = GenerateUI.Button(
            ioRow,
            () => {
                try {
                    Directory.CreateDirectory(ProfileManager.ProfilesPath);
                    FileDialog.Reveal(ProfileManager.ProfilesPath);
                } catch(Exception e) {
                    MainCore.Log.Err($"[{nameof(PageProfiles)}] Reveal failed: {e}");
                }
            },
            "Open Folder",
            "profile_open_folder"
        ).SetSecondary();
        GenerateUI.FixWidth(folderBtn, 160f);
        UIButton recalibBtn = GenerateUI.Button(ioRow, RecalibrateDisplay, "Recalibrate Display", "profile_recalibrate").SetSecondary();
        GenerateUI.FixWidth(recalibBtn, 220f);
        recalibBtn.Rect.AddToolTip(
            "DESC_PROFILE_RECALIBRATE",
            "Re-baseline overlay positions to this monitor, keeping them exactly where they are now. " +
            "Positions then scale proportionally if the profile is used on a different-sized display."
        );
        BuildPresetsSection(content.transform);
        var statusRow = GenerateUI.Row(content.transform, 32f);
        statusText = GenerateUI.AddMutedText(statusRow, 18f, 0.45f, true);
        GenerateUI.WrapGrow(statusText);
        statusText.text = "";
        GameObject list = new("Profiles");
        list.transform.SetParent(content.transform, false);
        listContainer = list.AddComponent<RectTransform>();
        GenerateUI.FitVertical(list, 8f);
        RebuildList();
    }
    private static void RecalibrateDisplay() {
        CoreSettings conf = MainCore.Conf;
        OverlayCalibration.EnsureCaptured();
        float fx = conf.CalibWidth > 0f ? Screen.width / conf.CalibWidth : 1f;
        float fy = conf.CalibHeight > 0f ? Screen.height / conf.CalibHeight : 1f;
        Quartz.Overlay.OverlayRescale.ApplyAll(fx, fy);
        conf.CalibWidth = Screen.width;
        conf.CalibHeight = Screen.height;
        MainCore.ConfMgr?.RequestSave();
        if(statusText != null)
            statusText.text = MainCore.Tr.Get("PROFILE_RECALIBRATED", "Recalibrated overlays to this display.");
    }
    private static void BuildPresetsSection(Transform content) {
        List<ProfileManager.PresetInfo> presets = ProfileManager.ListPresets();
        if(presets.Count == 0) return;
        TextMeshProUGUI header = GenerateUI.AddTextH1(GenerateUI.Row(content));
        GenerateUI.Localize(header, "PRESETS", "Presets");
        foreach(ProfileManager.PresetInfo preset in presets) {
            RectTransform row = GenerateUI.Row(content, 50f);
            GenerateUI.ButtonRow(row);
            TextMeshProUGUI label = GenerateUI.AddText(row, noPad: true);
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            GenerateUI.Localize(label, "PRESET_" + preset.Name.ToUpperInvariant(), preset.Name);
            string presetPath = preset.Path;
            UIButton applyBtn = null;
            applyBtn = GenerateUI.Button(
                row,
                () => {
                    applyBtn?.SetBlocked(true);
                    MainThread.Enqueue(() => {
                        if(ProfileManager.ApplyPreset(presetPath) != null) {
                            UICore.Rebuild(true);
                        } else {
                            if(statusText != null)
                                statusText.text = GenerateUI.Tr("PROFILE_STATUS_PRESET_FAILED", "Couldn't apply the preset. Check the log.");
                            RebuildList();
                        }
                    });
                },
                "Apply",
                "preset_apply"
            );
            GenerateUI.FixWidth(applyBtn, 140f);
        }
    }
    private static void AddProfile() {
        string name = ProfileManager.Sanitize(pendingName);
        if(name == null) {
            statusText.text = GenerateUI.Tr("PROFILE_STATUS_NAME_INVALID", "Enter a name first.");
            return;
        }
        if(ProfileManager.Exists(name)) {
            statusText.text = GenerateUI.Tr("PROFILE_STATUS_NAME_TAKEN", "That name is already used.");
            return;
        }
        pendingName = "";
        nameInput.Set("", false);
        statusText.text = "";
        MainThread.Enqueue(() => {
            if(ProfileManager.Create(name)) UICore.Rebuild(true);
            else {
                if(statusText != null)
                    statusText.text = GenerateUI.Tr("PROFILE_STATUS_CREATE_FAILED", "Couldn't create the profile. Check the log.");
                RebuildList();
            }
        });
    }
    private static void ImportProfile() {
        string path;
        try {
            path = FileDialog.PickFile(
                null,
                Info.DisplayName + " Profile",
                [.. ProfileManager.ImportExtensions, "json"],
                GenerateUI.Tr("PROFILE_IMPORT_TITLE", "Import Quartz Profile")
            );
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(PageProfiles)}] PickFile failed: {e}");
            return;
        }
        if(string.IsNullOrEmpty(path)) return;
        string name = ProfileManager.Import(path);
        if(name == null) {
            statusText.text = GenerateUI.Tr("PROFILE_STATUS_IMPORT_FAILED", "Import failed — not a Quartz profile file.");
            return;
        }
        statusText.text = string.Format(GenerateUI.Tr("PROFILE_STATUS_IMPORTED", "Imported as '{0}'. Press Select next to it to use it."), name);
        RebuildList();
    }
    private static void ExportProfile(string name) {
        string path;
        try {
            path = FileDialog.SaveFile(
                null,
                $"{name}.{ProfileManager.EXPORT_EXTENSION}",
                Info.DisplayName + " Profile",
                [ProfileManager.EXPORT_EXTENSION],
                GenerateUI.Tr("PROFILE_EXPORT_TITLE", "Export Quartz Profile")
            );
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(PageProfiles)}] SaveFile failed: {e}");
            return;
        }
        if(string.IsNullOrEmpty(path)) return;
        if(!path.EndsWith($".{ProfileManager.EXPORT_EXTENSION}", StringComparison.OrdinalIgnoreCase)
            && !path.EndsWith($".{ProfileManager.LEGACY_EXTENSION}", StringComparison.OrdinalIgnoreCase)
            && !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) {
            path += $".{ProfileManager.EXPORT_EXTENSION}";
        }
        statusText.text = ProfileManager.Export(name, path)
            ? string.Format(GenerateUI.Tr("PROFILE_STATUS_EXPORTED", "Exported '{0}'."), Path.GetFileName(path))
            : GenerateUI.Tr("PROFILE_STATUS_EXPORT_FAILED", "Couldn't export. Pick a folder you can save to, then try again.");
    }
    private static void SelectProfile(string name, UIButton button) {
        button.SetBlocked(true);
        MainThread.Enqueue(() => {
            if(ProfileManager.Apply(name)) {
                UICore.Rebuild(true);
            } else {
                if(statusText != null)
                    statusText.text = string.Format(GenerateUI.Tr("PROFILE_STATUS_SWITCH_FAILED", "Couldn't switch to '{0}'. You're still on your current profile. Check the log."), name);
                RebuildList();
            }
        });
    }
    private static void RebuildList() {
        if(listContainer == null) return;
        GenerateUI.ClearChildren(listContainer);
        foreach(string name in ProfileManager.List())
            CreateProfileRow(name, name == ProfileManager.Active);
    }
    private static void CreateProfileRow(string name, bool active) {
        var row = GenerateUI.Row(listContainer, 50f);
        GenerateUI.ButtonRow(row);
        var label = GenerateUI.AddText(row, noPad: true);
        label.overflowMode = TextOverflowModes.Ellipsis;
        LayoutElement labelLe = label.gameObject.AddComponent<LayoutElement>();
        labelLe.flexibleWidth = 1f;
        label.text = name;
        if(active) {
            // The active profile is marked by a tinted row, not a text badge.
            Image highlight = row.gameObject.AddComponent<Image>();
            highlight.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P1024);
            highlight.type = Image.Type.Sliced;
            highlight.raycastTarget = false;
            Color tint = UIColors.ObjectActiveBright;
            tint.a = 0.15f;
            highlight.color = tint;
            label.color = UIColors.ObjectActiveBright;
        }
        if(!active) {
            UIButton selectBtn = null;
            selectBtn = GenerateUI.Button(row, () => SelectProfile(name, selectBtn), "Select", "profile_select");
            GenerateUI.FixWidth(selectBtn, 110f);
        }
        UIButton exportBtn = GenerateUI.Button(row, () => ExportProfile(name), "Export", "profile_export").SetSecondary();
        GenerateUI.FixWidth(exportBtn, 110f);
        if(!active) {
            UIButton deleteBtn = GenerateUI.Button(row, null, "Delete", "profile_delete").SetSecondary();
            HoldToConfirm.Attach(deleteBtn, () => {
                bool deleted = ProfileManager.Delete(name);
                statusText.text = string.Format(deleted
                    ? GenerateUI.Tr("PROFILE_STATUS_DELETED", "Deleted '{0}'.")
                    : GenerateUI.Tr("PROFILE_STATUS_DELETE_FAILED", "Couldn't delete '{0}'. Check the log."), name);
                if(deleted) RebuildList();
            });
            deleteBtn.Rect.AddToolTip("DESC_PROFILE_DELETE", "Hold to delete this profile for good. Shift-click deletes it at once.");
            GenerateUI.FixWidth(deleteBtn, 110f);
        }
    }
}
