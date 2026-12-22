using Quartz.Core;
namespace Quartz.Localization;
/// <summary>
/// A text setting whose English default is saved in the player's file. While it is still the default it shows in the menu's
/// language, and the file keeps the English, so a later language change is followed.
/// </summary>
internal static class DefaultText {
    internal static string Shown(string saved, string english, string key) => saved == english ? MainCore.Tr.Get(key, english) : saved;
    internal static string Saved(string typed, string english, string key) => typed == MainCore.Tr.Get(key, english) ? english : typed;
}
