using System.IO;
using Quartz.Compat.Game;
using Quartz.Core;
using UnityEngine;
using UnityEngine.Networking;
namespace Quartz.Features.MainMenu;
public static partial class MenuTweaks {
    private static string musicPath;
    private static bool musicFailed;
    private static UnityWebRequest musicRequest;
    private static AudioClip musicClip;
    private static AudioSource musicSource;
    private static bool ShouldCustomMenuMusic =>
        Enabled && !Conf.DisableMenuMusic && !string.IsNullOrEmpty(Conf.MenuMusicPath);
    public static void ImportMenuMusic() {
        EnsureConf();
        string picked;
        try {
            picked = FileDialog.PickFile("", "Audio", ["mp3", "wav"], "Select menu music");
        } catch(Exception e) {
            MainCore.Log.Err($"[MainMenu] PickFile failed: {e}");
            return;
        }
        if(string.IsNullOrEmpty(picked)) return;
        ReleaseMenuMusic();
        Conf.MenuMusicPath = picked;
        Save();
    }
    public static void ClearMenuMusic() {
        EnsureConf();
        ReleaseMenuMusic();
        Conf.MenuMusicPath = "";
        Save();
    }
    private static bool TickCustomMenuMusic(scrConductor conductor, bool inMenu) {
        try {
            if(!inMenu || !ShouldCustomMenuMusic) {
                if(musicSource != null && musicSource.isPlaying) musicSource.Stop();
                return false;
            }
            string path = Conf.MenuMusicPath;
            if(path != musicPath) {
                ReleaseMenuMusic();
                musicPath = path;
            }
            if(musicFailed || (musicClip == null && !PollMenuMusicLoad(path))) return false;
            if(musicSource == null) {
                GameObject host = new("QuartzMenuMusic");
                host.transform.SetParent(MainCore.Root.transform, false);
                musicSource = host.AddComponent<AudioSource>();
                musicSource.loop = true;
                musicSource.playOnAwake = false;
                musicSource.clip = musicClip;
            }
            AudioSource song = conductor.song;
            if(song != null) {
                musicSource.volume = song.volume;
                musicSource.outputAudioMixerGroup = song.outputAudioMixerGroup;
            }
            if(!musicSource.isPlaying) musicSource.Play();
            return true;
        } catch(Exception e) {
            MainCore.Log.Wrn($"[MainMenu] Custom menu music failed: {e.Message}");
            musicFailed = true;
            return false;
        }
    }
    private static bool PollMenuMusicLoad(string path) {
        if(musicRequest == null) {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            AudioType type = extension == ".mp3" ? AudioType.MPEG : extension == ".wav" ? AudioType.WAV : AudioType.UNKNOWN;
            if(type == AudioType.UNKNOWN || !File.Exists(path)) {
                MainCore.Log.Wrn($"[MainMenu] Menu music is missing or not MP3/WAV: {path}");
                musicFailed = true;
                return false;
            }
            musicRequest = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, type);
            musicRequest.SendWebRequest();
            return false;
        }
        if(!musicRequest.isDone) return false;
        UnityWebRequest finished = musicRequest;
        musicRequest = null;
        try {
            if(string.IsNullOrEmpty(finished.error)) musicClip = DownloadHandlerAudioClip.GetContent(finished);
            if(musicClip != null && musicClip.length > 0f) return true;
            MainCore.Log.Wrn($"[MainMenu] Could not decode menu music '{path}': {finished.error}");
            musicFailed = true;
            return false;
        } finally {
            finished.Dispose();
        }
    }
    private static void ReleaseMenuMusic() {
        musicRequest?.Dispose();
        musicRequest = null;
        if(musicSource != null) UnityEngine.Object.Destroy(musicSource.gameObject);
        musicSource = null;
        if(musicClip != null) UnityEngine.Object.Destroy(musicClip);
        musicClip = null;
        musicPath = null;
        musicFailed = false;
    }
}
