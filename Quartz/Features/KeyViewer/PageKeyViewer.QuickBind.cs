using Quartz.Core;
using Quartz.Features.KeyViewer.Editor;
using Quartz.Features.KeyViewer.Layout;
using Quartz.UI;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private const float BindViewHeight = 130f;
    private static Action AppendBinder(RectTransform root, Action<KvElement> highlight, Action<string> say) {
        QuickHeader(root, "2. Keys", "kvq_keys_header");
        RectTransform row = GenerateUI.Row(root, QuickRowHeight);
        row.name = "KvQuickBind";
        List<KvElement> queue = null;
        int index = 0;
        UIButton bind = GenerateUI.Button(row, null, "Bind Keys", "kvq_bind");
        bind.Rect.AddToolTip(
            "DESC_KVQ_BIND",
            "Click, then press your keys one by one, left to right and top to bottom, the way they sit in the preview. Esc stops early and keeps what you pressed so far."
        );
        bool single = false;
        RectTransform viewRow = GenerateUI.Row(root, BindViewHeight);
        viewRow.name = "KvQuickBindLayout";
        KvQuickPreview view = KvQuickPreview.Create(viewRow, GutterWidth);
        view.Rect.AddToolTip("DESC_KVQ_BIND_ONE", "Click a key to set just that one, then press the key you want.");
        void Mark(KvElement el) {
            highlight(el);
            view.Highlight = el;
        }
        KeyCaptureRunner capture = row.gameObject.AddComponent<KeyCaptureRunner>();
        capture.IsListening = () => queue != null;
        void Step() {
            if(queue == null) return;
            if(index >= queue.Count) {
                Finish(true);
                return;
            }
            Mark(queue[index]);
            if(single) {
                say(MainCore.Tr.Get("KVQ_BIND_ONE_STEP", "Press the key for the highlighted box. Esc cancels."));
                capture.BeginCapture();
                return;
            }
            say(string.Format(
                MainCore.Tr.Get("KVQ_BIND_STEP", "Press the key for the highlighted box ({0} of {1}). Esc stops."),
                index + 1, queue.Count));
            capture.BeginCapture();
        }
        void Finish(bool done) {
            bool had = queue != null;
            queue = null;
            Mark(null);
            bind.Label.text = MainCore.Tr.Get("KVQ_BIND", "Bind Keys");
            capture.EndCapture();
            if(had && single) say(done
                ? MainCore.Tr.Get("KVQ_BIND_ONE_DONE", "Key set.")
                : MainCore.Tr.Get("KVQ_BIND_ONE_CANCELLED", "Cancelled. The key is unchanged."));
            else if(had) say(done
                ? MainCore.Tr.Get("KVQ_BIND_DONE", "All keys bound.")
                : MainCore.Tr.Get("KVQ_BIND_STOPPED", "Stopped. The keys you pressed so far are kept."));
        }
        capture.OnCaptured = key => {
            if(queue == null || index >= queue.Count) return;
            KvElement target = queue[index];
            index++;
            KvQuickActions.Bind(target, key);
            Step();
        };
        capture.OnCancelled = () => {
            if(Input.GetKeyDown(KeyCode.Escape)) UICore.ConsumeEscape();
            Finish(false);
        };
        bind.OnClick = () => {
            if(queue != null) {
                Finish(false);
                return;
            }
            List<KvElement> order = KvQuickActions.BindOrder();
            if(order.Count == 0) {
                say(MainCore.Tr.Get("KVQ_BIND_EMPTY", "This layout has no keys yet. Pick a layout first."));
                return;
            }
            Start(order, false);
        };
        void Start(List<KvElement> order, bool one) {
            KvQuickActions.BeginBinding();
            single = one;
            queue = order;
            index = 0;
            bind.Label.text = MainCore.Tr.Get("KVQ_BIND_STOP", "Stop Binding");
            Step();
        }
        void BindOne(KvElement el) {
            if(queue != null) Finish(false);
            Start([el], true);
        }
        view.OnKeyClick = BindOne;
        return () => {
            view.Rebuild();
            if(queue == null) return;
            List<KvElement> order = KvQuickActions.BindOrder();
            if(index < queue.Count && order.Contains(queue[index])) {
                Mark(queue[index]);
                return;
            }
            Finish(false);
        };
    }
}
