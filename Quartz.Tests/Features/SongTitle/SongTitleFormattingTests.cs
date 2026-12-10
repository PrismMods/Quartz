using Quartz.Features.SongTitle;
using static Asserts;
static class SongTitleFormattingTests {
    public static void TestNegativeSizeTagsClampToZero() {
        const string plumN = "<size=0><color=#00000000>Plum</color></size><size=-1000> - </size><b><size=0><color=#00000000>N</color></size></b>";
        const string want = "<size=0><color=#00000000>Plum</color></size><size=0> - </size><b><size=0><color=#00000000>N</color></size></b>";
        Assert(SongTitleFormatting.Render(plumN, strip: false) == want,
            "Plum - N negative size tag clamps to zero so TMP does not invert the separator");
        Assert(SongTitleFormatting.Render("<SIZE=-50>x</SIZE>", strip: false) == "<size=0>x</SIZE>",
            "uppercase negative pixel size clamps to zero");
        Assert(SongTitleFormatting.Render("<size=\"-1000\">x</size>", strip: false) == "<size=0>x</size>",
            "quoted negative size clamps to zero");
        Assert(SongTitleFormatting.Render("<size=-200%>x</size>", strip: false) == "<size=0>x</size>",
            "negative percentage size clamps to zero");
        Assert(SongTitleFormatting.Render("<size=-5em>x</size>", strip: false) == "<size=0>x</size>",
            "negative em size clamps to zero");
        Assert(SongTitleFormatting.Render("<size=-10px>x</size>", strip: false) == "<size=0>x</size>",
            "negative px size clamps to zero");
    }

    public static void TestNormalAndHugePositiveSizeTags() {
        Assert(SongTitleFormatting.Render("<size=0>a</size><size=24>b</size><size=+10>c</size><size=150%>d</size><size=1.5em>e</size>", strip: false)
            == "<size=0>a</size><size=24>b</size><size=+10>c</size><size=150%>d</size><size=1.5em>e</size>",
            "normal non-negative size tags stay untouched");
        Assert(SongTitleFormatting.Render("<size=9999>big</size>", strip: false) == "<size=400>big</size>",
            "runaway pixel size clamps to 400");
        Assert(SongTitleFormatting.Render("<size=+9999>big</size>", strip: false) == "<size=+400>big</size>",
            "runaway relative positive pixel size clamps to +400");
        Assert(SongTitleFormatting.Render("<size=5000%>big</size>", strip: false) == "<size=1000%>big</size>",
            "runaway percentage size clamps to 1000%");
        Assert(SongTitleFormatting.Render("<size=50em>big</size>", strip: false) == "<size=10em>big</size>",
            "runaway em size clamps to 10em");
        Assert(SongTitleFormatting.Render("<size=abc>bad</size>", strip: false) == "<size=abc>bad</size>",
            "non-numeric size tag stays untouched");
    }

    public static void TestColorNormalizationAndStrippingStayIntact() {
        Assert(SongTitleFormatting.Render("<color=#F4FA588>title</color>", strip: false) == "<color=#F4FA58>title</color>",
            "7-digit hex color truncates to 6-digit");
        Assert(SongTitleFormatting.Render("<color=#12>title</color>", strip: false) == "title</color>",
            "too-short hex color tag is dropped");
        const string plumN = "<size=0><color=#00000000>Plum</color></size><size=-1000> - </size><b><size=0><color=#00000000>N</color></size></b>";
        Assert(SongTitleFormatting.Render(plumN, strip: true) == "Plum - N",
            "strip mode removes tags and preserves plain artist and title");
    }
}
