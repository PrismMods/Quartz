using Quartz.Core;
using Quartz.UI.Generator;
using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.UI.Credits;
// Runs the credits page: each section plays once per game launch, when its page is first turned to.
internal sealed class CreditsStage : MonoBehaviour {
    // Building the page makes one long frame; the timeline must not skip through it.
    private const float MaxStep = 1f / 30f;
    private static readonly HashSet<int> seen = [];
    private readonly List<CreditsSection> sections = [];
    private RectTransform content, viewport;
    private UIScrollController scroll;
    private CreditsPager pager;
    private Vector2 lastSize;
    internal static bool Seen => seen.Contains(0);
    private string language;
    internal static void Create(RectTransform content, UIScrollController scroll) {
        CreditsStage stage = content.gameObject.AddComponent<CreditsStage>();
        stage.content = content;
        stage.viewport = scroll.viewport;
        stage.scroll = scroll;
        stage.Build();
    }
    private static bool Current => UICore.CurrentMenuState == CreditsIntro.State;
    private void OnDisable() {
        foreach(CreditsSection section in sections) section.Left();
    }
    private void Build() {
        language = MainCore.Tr.Language;
        lastSize = Vector2.zero;
        sections.Clear();
        GenerateUI.ClearChildren(content);
        sections.AddRange(new CreditsSection[] {
            new CreditsHero(), new CreditsLead(), new CreditsTeam(), new CreditsMarquee(), new CreditsWorks(), new CreditsDonors(), new CreditsFinale()
        });
        foreach(CreditsSection section in sections) section.Build(content);
        pager?.Dispose();
        pager = new CreditsPager(content, scroll, sections.Count);
    }
    private void Update() {
        if(language != MainCore.Tr.Language) Build();
        Vector2 size = viewport.rect.size;
        if(size.x < 10f || size.y < 10f) return;
        // While the page is changing size only what is in view follows; the rest once it has settled.
        bool settled = size == lastSize;
        lastSize = size;
        pager.Ready = !CreditsIntro.Busy && sections[0].Time >= sections[0].Length;
        pager.Tick();
        if(!Current) {
            foreach(CreditsSection section in sections) section.Leaving();
            return;
        }
        if(CreditsIntro.Playing) CreditsIntro.Hold();
        // The rail comes back together with the dots.
        if(!pager.Ready && (CreditsIntro.Busy || sections[0].Time >= 0f)) CreditsTitle.Clear();
        float top = pager.Position, bottom = top + size.y;
        float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        for(int i = 0; i < sections.Count; i++) {
            CreditsSection section = sections[i];
            section.Top = i * size.y;
            section.SetHeight(size.y);
            bool inView = section.Top < bottom && section.Top + size.y > top;
            bool moved = false;
            if(section.Fitted != size && (settled || inView)) {
                section.Fit(size);
                moved = true;
            }
            if(section.Fitted == Vector2.zero) continue;
            if(section.Time < 0f) {
                if(seen.Contains(i)) {
                    section.Time = section.Length;
                    moved = true;
                } else if(!CreditsIntro.Playing && section.Top <= top + (size.y * 0.5f)) {
                    seen.Add(i);
                    section.Time = 0f;
                    moved = true;
                }
            } else if(section.Time < section.Length) {
                section.Time = Mathf.Min(section.Length, section.Time + dt);
                moved = true;
            }
            if(moved) section.Pose(Mathf.Max(0f, section.Time));
            // Sections out of view do not move, so they cost nothing.
            if(moved || inView) section.Idle();
        }
    }
}
