using System.IO;
using Quartz.Core;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using TMPro;
using UnityEngine;
namespace Quartz.Features.MainMenu;
public static class PageMainMenu {
    public static void Create(RectTransform parent) {
        MenuTweaks.EnsureConf();
        MenuTweaksSettings conf = MenuTweaks.Conf;
        MenuTweaksSettings def = new();
        RectTransform content = Quartz.UI.Factory.PageFactory.CreateScrollablePage(parent);
        var mainMenuSec = GenerateUI.FlatSection(content.transform, "Main Menu");
        GenerateUI.ToggleTip(
            mainMenuSec.Body,
            def.DisableMenuMusic,
            conf.DisableMenuMusic,
            v => { conf.DisableMenuMusic = v; MenuTweaks.Save(); },
            "Disable Menu Music",
            "tw_menumusic",
            "Mutes the theme song on the title and island-select screens. Takes effect immediately; gameplay music is untouched."
        );
        TextMeshProUGUI musicStatus = GenerateUI.AddMutedText(GenerateUI.Row(mainMenuSec.Body, 30f), 17f, 0.45f);
        void RefreshMusicStatus() => musicStatus.text = string.IsNullOrEmpty(conf.MenuMusicPath)
            ? MainCore.Tr.Get("TW_MENUMUSIC_DEFAULT", "Using the game's menu music")
            : Path.GetFileName(conf.MenuMusicPath);
        GenerateUI.Button(
            GenerateUI.Row(mainMenuSec.Body),
            () => { MenuTweaks.ImportMenuMusic(); RefreshMusicStatus(); },
            "Custom Menu Music",
            "tw_menumusic_file"
        ).Rect.AddToolTip(
            "DESC_TW_MENUMUSIC_FILE",
            "Pick an MP3 or WAV to loop on the title and island-select screens. Disable Menu Music silences this too."
        );
        GenerateUI.Button(
            GenerateUI.Row(mainMenuSec.Body),
            () => { MenuTweaks.ClearMenuMusic(); RefreshMusicStatus(); },
            "Use Default Music",
            "tw_menumusic_clear"
        ).SetSecondary();
        RefreshMusicStatus();
        GenerateUI.ToggleTip(
            mainMenuSec.Body,
            def.MenuBpmEnabled,
            conf.MenuBpmEnabled,
            v => { conf.MenuBpmEnabled = v; MenuTweaks.Save(); },
            "Custom Menu BPM",
            "tw_menubpm",
            "Sets the menu rabbit's two speeds to the BPMs below instead of the default 1x / 2x. Re-open the menu to apply."
        );
        UISlider slowBpm = GenerateUI.Slider(
            GenerateUI.Row(mainMenuSec.Body),
            def.MenuSlowBpm, 30f, 600f, conf.MenuSlowBpm,
            Mathf.Round, v => conf.MenuSlowBpm = v,
            v => { conf.MenuSlowBpm = v; MenuTweaks.Save(); },
            "Slow BPM", "tw_menuslowbpm"
        );
        slowBpm.Format = "0 BPM";
        UISlider highBpm = GenerateUI.Slider(
            GenerateUI.Row(mainMenuSec.Body),
            def.MenuHighBpm, 30f, 600f, conf.MenuHighBpm,
            Mathf.Round, v => conf.MenuHighBpm = v,
            v => { conf.MenuHighBpm = v; MenuTweaks.Save(); },
            "High BPM", "tw_menuhighbpm"
        );
        highBpm.Format = "0 BPM";
    }
}
