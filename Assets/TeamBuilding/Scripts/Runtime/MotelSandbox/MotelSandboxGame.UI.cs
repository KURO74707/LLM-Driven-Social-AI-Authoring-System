using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using TeamBuilding.Social.Sandbox;
using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// Sandbox UI (IMGUI for v1): speech bubbles over heads ("..." when you can't hear), the bottom-left chat
    /// log and chat box, the phone, the debug panel (secrets hidden until found), toasts and clue cards.
    /// </summary>
    public sealed partial class MotelSandboxGame
    {
        [Header("UI")]
        [Tooltip("Debug panel (F1).")] public bool showPanel;
        [Min(.5f)] public float uiScale = 1f;

        private sealed class Bubble
        {
            public Transform Who;
            public string Name, Text;
            public Audibility Heard;
            public bool Whisper, Action;
            public float Born, Until;
        }

        private sealed class LogLine { public string Name, Text, Tag; public float Time; }
        private sealed class TextMsg { public bool FromPlayer; public string Text; }
        private sealed class ToastMsg { public string Text; public float Until; public bool Important; }

        private readonly List<Bubble> bubbles = new();
        private readonly List<LogLine> log = new();
        private readonly List<ToastMsg> toasts = new();
        private readonly Dictionary<string, List<TextMsg>> texts = new();
        private readonly Dictionary<string, float> thinking = new();
        private readonly HashSet<string> unread = new();
        private bool typing, phoneOpen;
        private int openedFrame, phoneTab; // phoneTab 0 = Messages, 1 = Notes
        private string draft = "", phoneDraft = "", phoneContact;
        private string clueTitle, clueText;
        private bool clueNew;
        private float clueUntil;
        private Vector2 phoneScroll, notesScroll;

        // ------------------------------------------------------------------ feeding the UI

        private void AddBubble(Transform who, string name, string text, Audibility heard, bool whisper, bool action = false)
        {
            bubbles.RemoveAll(b => b.Who == who && !b.Action);
            float life = Mathf.Clamp(2.5f + text.Length * .06f, who == player.transform ? 5f : 3.5f, 9f);
            bubbles.Add(new Bubble { Who = who, Name = name, Text = text, Heard = heard, Whisper = whisper, Action = action, Born = Time.time, Until = Time.time + life });
        }

        private void AddLog(string name, string text, string tag)
        {
            log.Add(new LogLine { Name = name, Text = text, Tag = tag, Time = Time.time });
            if (log.Count > 30) log.RemoveAt(0);
        }

        private void AddText(string id, bool fromPlayer, string text)
        {
            if (!texts.TryGetValue(id, out var list)) texts[id] = list = new List<TextMsg>();
            list.Add(new TextMsg { FromPlayer = fromPlayer, Text = text });
            if (!fromPlayer && !(phoneOpen && phoneContact == id))
            {
                unread.Add(id);
                Toast($"New text from {MotelCast.NameOf(id)} (Tab)", 3f);
            }
            phoneScroll.y = float.MaxValue;
        }

        private void Toast(string text, float seconds, bool important = false)
        {
            toasts.Add(new ToastMsg { Text = text, Until = Time.time + seconds, Important = important });
            if (toasts.Count > 4) toasts.RemoveAt(0);
        }

        private void ShowClue(string title, string text, bool isNew)
        {
            clueTitle = title;
            clueText = text;
            clueNew = isNew;
            clueUntil = Time.time + 7f;
        }

        private void OpenChat()
        {
            typing = true;
            openedFrame = Time.frameCount;
            bubbles.RemoveAll(b => b.Who == player.transform);
            draft = "";
            player.InputLocked = true;
            SetTalkPartner(Addressee(tuning.TalkRadius));
        }

        private void CloseChat()
        {
            typing = false;
            player.InputLocked = false;
        }

        private void OpenPhone()
        {
            phoneOpen = true;
            openedFrame = Time.frameCount;
            player.InputLocked = true;
            MotelPlayer.SetCursor(false);
            if (phoneContact == null || !State.HasNumber(phoneContact))
                phoneContact = MotelCast.All.Select(c => c.Id).FirstOrDefault(State.HasNumber);
            if (phoneContact != null) unread.Remove(phoneContact);
        }

        private void ClosePhone()
        {
            phoneOpen = false;
            player.InputLocked = false;
            MotelPlayer.SetCursor(true);
        }

        // ------------------------------------------------------------------ drawing

        private GUIStyle sText, sSmall, sName, sBubble, sMuted, sTitle, sField, sButton, sButtonOn, sToast, sTiny;
        private Texture2D tPanel, tCard, tBubble, tBubbleWhisper, tBarBg, tWhite, tField;
        private static readonly Color BubbleColor = new(.85f, .85f, .85f, .97f), WhisperColor = new(.78f, .76f, .86f, .95f);

        private static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>A small rounded-corner texture for 9-slice bubbles (border = radius).</summary>
        private static Texture2D Rounded(Color c, int radius)
        {
            int n = radius * 2 + 4;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + .5f, radius, n - radius), cy = Mathf.Clamp(y + .5f, radius, n - radius);
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                t.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(radius + .5f - d)));
            }
            t.Apply();
            return t;
        }

        private void Styles()
        {
            if (sText != null) return;
            tPanel = Tex(new Color(.07f, .07f, .09f, .88f));
            tCard = Tex(new Color(1, 1, 1, .05f));
            tBubble = Rounded(BubbleColor, 12);
            tBubbleWhisper = Rounded(WhisperColor, 12);
            tBarBg = Tex(new Color(1, 1, 1, .12f));
            tWhite = Tex(Color.white);
            tField = Tex(new Color(1, 1, 1, .08f));
            var cream = new Color(.95f, .92f, .85f);
            sText = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, richText = true, normal = { textColor = cream } };
            sSmall = new GUIStyle(sText) { fontSize = 18 };
            sTiny = new GUIStyle(sText) { fontSize = 15, normal = { textColor = new Color(1, 1, 1, .55f) } };
            sMuted = new GUIStyle(sSmall) { normal = { textColor = new Color(1, 1, 1, .5f) } };
            sName = new GUIStyle(sText) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = false };
            sTitle = new GUIStyle(sText) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = false };
            sBubble = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(16, 16, 10, 10), border = new RectOffset(13, 13, 13, 13), normal = { textColor = new Color(.12f, .11f, .12f), background = tBubble } };
            sField = new GUIStyle(GUI.skin.textField) { fontSize = 20, padding = new RectOffset(10, 10, 8, 8), normal = { background = tField, textColor = cream }, focused = { background = tField, textColor = cream } };
            sButton = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 8, 6, 6), normal = { background = tCard, textColor = cream }, hover = { background = tBarBg, textColor = Color.white } };
            sButtonOn = new GUIStyle(sButton) { normal = { background = tBarBg, textColor = Color.white } };
            sToast = new GUIStyle(sText) { fontSize = 20, wordWrap = false, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(14, 14, 8, 8), normal = { background = tPanel, textColor = cream } };
        }

        private void OnGUI()
        {
            if (!player || !player.view) return;
            Styles();
            var scale = uiScale * Mathf.Max(.75f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;

            if (!typing && !phoneOpen && Event.current.type == EventType.Layout && GUI.GetNameOfFocusedControl() != "") GUI.FocusControl(null);
            DrawBubbles(scale);
            DrawObjective();
            DrawLog(h);
            DrawPrompt(w, h);
            if (showPanel && !phoneOpen) DrawPanel(w);
            DrawToasts(w);
            DrawClue(w, h);
            if (phoneOpen) DrawPhone(w, h);
            if (typing) DrawChat(h);
        }

        private void DrawObjective()
        {
            if (string.IsNullOrEmpty(Objective) || phoneOpen) return;
            var c = new GUIContent(Objective);
            float tw = Mathf.Min(560, sText.CalcSize(c).x + 4);
            float th = sText.CalcHeight(c, tw);
            GUI.DrawTexture(new Rect(18, 18, tw + 32, th + 46), tPanel);
            GUI.Label(new Rect(34, 26, 300, 20), "GOAL", sTiny);
            GUI.Label(new Rect(34, 48, tw, th), Objective, sText);
        }

        private Color NpcColor(string id)
        {
            var c = MotelCast.Get(id);
            return c != null && ColorUtility.TryParseHtmlString(c.ColorHex, out var col) ? col : new Color(.7f, .7f, .7f);
        }

        private void DrawBubbles(float scale)
        {
            var cam = player.view;
            bubbles.RemoveAll(b => !b.Who || Time.time > b.Until);
            var shown = new List<(Transform who, string name, string text, bool whisper, bool action, float alpha)>();
            foreach (var b in bubbles)
            {
                string t = b.Action ? b.Text
                    : b.Heard == Audibility.Clear ? b.Text
                    : b.Heard == Audibility.Muffled ? ProximityChat.Muffle(b.Text) : "...";
                float a = Mathf.Clamp01((b.Until - Time.time) / .6f) * Mathf.Clamp01((Time.time - b.Born) / .15f);
                shown.Add((b.Who, b.Name, t, b.Whisper, b.Action, a));
            }
            foreach (var kv in thinking)
            {
                var n = Npc(kv.Key);
                if (!n || bubbles.Any(b => b.Who == n.transform && !b.Action && b.Born > kv.Value)) continue;
                shown.Add((n.transform, MotelCast.NameOf(kv.Key), new string('.', 1 + (int)(Time.time * 3f) % 3), false, false, 1f));
            }

            if (typing) shown.Add((player.transform, "You", string.IsNullOrEmpty(draft) ? "..." : draft, false, false, .75f));
            foreach (var s in shown)
            {
                bool mine = s.who == player.transform;
                float width = s.text.Length <= 4 ? 76 : Mathf.Min(mine ? 440 : 360, 56 + s.text.Length * 10f);
                var style = sBubble;
                style.normal.background = s.whisper ? tBubbleWhisper : tBubble;
                style.fontStyle = s.action || s.whisper ? FontStyle.Italic : FontStyle.Normal;
                float bh = style.CalcHeight(new GUIContent(s.text), width);
                float sw = Screen.width / scale, sh = Screen.height / scale;
                Rect rect;
                float dist;
                if (mine)
                {
                    // Your own line sits beside your character, lower right (over-the-shoulder view), tail toward you.
                    var anchorWorld = player.transform.position + Vector3.up * 1.35f + player.transform.right * .55f;
                    var ap = cam.WorldToScreenPoint(anchorWorld);
                    float ax = ap.z > 0 ? ap.x / scale : sw * .5f, ay = ap.z > 0 ? (Screen.height - ap.y) / scale : sh * .7f;
                    rect = new Rect(ax + 24, ay - bh, width, bh);
                    rect.x = Mathf.Clamp(rect.x, 10, sw - width - 10);
                    rect.y = Mathf.Clamp(rect.y, 10, sh - bh - 130);
                    dist = 0;
                }
                else
                {
                    var head = s.who.position + Vector3.up * 2.25f;
                    var sp = cam.WorldToScreenPoint(head);
                    if (sp.z <= 0) continue;
                    dist = Vector3.Distance(cam.transform.position, head);
                    rect = new Rect(sp.x / scale - width / 2, (Screen.height - sp.y) / scale - bh - 14, width, bh);
                }
                var old = GUI.color;
                var bubbleColor = s.whisper ? WhisperColor : BubbleColor;
                GUI.color = new Color(1, 1, 1, s.alpha * (mine ? 1f : Mathf.Clamp01(1.6f - dist / 30f)));
                Tail(new Vector2(mine ? rect.x + 22 : rect.center.x, rect.yMax - 2), bubbleColor);
                GUI.Label(rect, s.text, style);
                GUI.color = old;
            }
        }

        /// <summary>The little pointer under a bubble: a rotated square half-hidden behind the bubble.</summary>
        private void Tail(Vector2 at, Color c)
        {
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            GUIUtility.RotateAroundPivot(45f, oldMatrix.MultiplyPoint(at)); // pivot in screen space: the GUI matrix is scaled
            GUI.color = new Color(c.r, c.g, c.b, c.a * oldColor.a);
            GUI.DrawTexture(new Rect(at.x - 8, at.y - 8, 16, 16), tWhite);
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }

        private void DrawLog(float h)
        {
            var recent = log.Where(l => Time.time - l.Time < 25f).TakeLast(6).ToList();
            if (recent.Count == 0 && !typing) return;
            float lw = 640, y = h - 24 - (typing ? 92 : 0);
            var heights = recent.Select(l => sSmall.CalcHeight(new GUIContent(LogText(l)), lw - 24)).ToList();
            float total = heights.Sum() + 16;
            if (recent.Count > 0) GUI.DrawTexture(new Rect(18, y - total, lw, total), tPanel);
            float cy = y - total + 8;
            for (int i = 0; i < recent.Count; i++)
            {
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01((25f - (Time.time - recent[i].Time)) / 4f));
                GUI.Label(new Rect(30, cy, lw - 24, heights[i] + 2), LogText(recent[i]), sSmall);
                GUI.color = old;
                cy += heights[i];
            }
        }

        private string LogText(LogLine l)
        {
            var id = MotelCast.All.FirstOrDefault(c => c.Name == l.Name)?.Id;
            string col = id != null ? ColorUtility.ToHtmlStringRGB(NpcColor(id)) : "D8D8D8";
            string tag = l.Tag != null ? $" <i><color=#FFFFFF88>({l.Tag})</color></i>" : "";
            return $"<b><color=#{col}>{l.Name}</color></b>{tag}: {l.Text}";
        }

        private void DrawChat(float h)
        {
            var to = Addressee(tuning.TalkRadius);
            var whisperTo = Addressee(tuning.WhisperRadius);
            string label = to ? $"To {MotelCast.NameOf(to.npcId)}, everyone within {tuning.TalkRadius:0} m hears" : "Out loud, nobody is facing you";
            if (whisperTo) label += $"   ·   Shift+Enter whispers to {MotelCast.NameOf(whisperTo.npcId)}";
            GUI.DrawTexture(new Rect(18, h - 104, 760, 90), tPanel);
            GUI.Label(new Rect(30, h - 100, 740, 22), label + "   ·   Enter send   ·   Esc close", sTiny);
            GUI.SetNextControlName("say");
            draft = GUI.TextField(new Rect(28, h - 72, 740, 46), draft, tuning.MaxLineChars, sField);
            GUI.FocusControl("say");
        }

        private void DrawPrompt(float w, float h)
        {
            if (typing || phoneOpen) return;
            string prompt = null;
            var f = Focused();
            if (f) prompt = $"E  {MotelCast.Clue(f.clueId)?.Title ?? f.prompt}";
            if (crate && !State.CrateInPit && Vector3.Distance(player.transform.position, crate.PushSpot(1)) <= 1.6f)
                prompt = (prompt != null ? prompt + "      " : "") + "Hold E  Push the crate";
            if (prompt == null) return;
            var size = sToast.CalcSize(new GUIContent(prompt));
            GUI.Label(new Rect(w / 2 - size.x / 2, h - 160, size.x, size.y), prompt, sToast);
        }

        private void DrawToasts(float w)
        {
            toasts.RemoveAll(t => Time.time > t.Until);
            float y = 18;
            foreach (var t in toasts)
            {
                var style = sToast;
                var size = style.CalcSize(new GUIContent(t.Text));
                var old = GUI.color;
                GUI.color = t.Important ? new Color(1f, .85f, .55f, 1) : Color.white;
                GUI.Label(new Rect(w / 2 - size.x / 2, y, size.x, size.y), t.Text, style);
                GUI.color = old;
                y += size.y + 6;
            }
        }

        private void DrawClue(float w, float h)
        {
            if (clueTitle == null || Time.time > clueUntil) return;
            float cw = 560;
            float th = sText.CalcHeight(new GUIContent(clueText), cw - 40);
            var r = new Rect(w / 2 - cw / 2, h * .28f, cw, th + 100);
            GUI.DrawTexture(r, tPanel);
            GUI.Label(new Rect(r.x + 20, r.y + 14, cw - 40, 30), clueTitle + (clueNew ? "  <color=#E8B860>new clue</color>" : ""), sTitle);
            GUI.Label(new Rect(r.x + 20, r.y + 52, cw - 40, th), clueText, sText);
            GUI.Label(new Rect(r.x + 20, r.y + 60 + th, cw - 40, 22), "Saved to Notes (Tab)", sTiny);
        }

        // ------------------------------------------------------------------ phone

        private void DrawPhone(float w, float h)
        {
            float pw = 480, ph = Mathf.Min(760, h - 60);
            var r = new Rect(w - pw - 30, h - ph - 30, pw, ph);
            GUI.DrawTexture(r, tPanel);
            GUI.Label(new Rect(r.x + 20, r.y + 14, 200, 30), "Phone", sTitle);
            GUI.Label(new Rect(r.x + pw - 160, r.y + 20, 150, 22), "Tab / Esc close", sTiny);

            // Tabs: Messages | Notes.
            float tw = (pw - 40 - 8) / 2f;
            int unreadCount = unread.Count;
            if (GUI.Button(new Rect(r.x + 20, r.y + 54, tw, 38), "  Messages" + (unreadCount > 0 ? $"  ({unreadCount})" : ""), phoneTab == 0 ? sButtonOn : sButton)) phoneTab = 0;
            if (GUI.Button(new Rect(r.x + 28 + tw, r.y + 54, tw, 38), "  Notes", phoneTab == 1 ? sButtonOn : sButton)) phoneTab = 1;

            var body = new Rect(r.x + 20, r.y + 104, pw - 40, ph - 124);
            if (phoneTab == 0) DrawMessages(body);
            else DrawNotes(body);
        }

        private void DrawMessages(Rect body)
        {
            float cx = body.x, cy = body.y;
            foreach (var c in MotelCast.All)
            {
                bool has = State.HasNumber(c.Id);
                var cr = new Rect(cx, cy, (body.width - 18) / 4f, 38);
                string label = has ? c.Name + (unread.Contains(c.Id) ? " •" : "") : "???";
                GUI.enabled = has;
                if (GUI.Button(cr, label, phoneContact == c.Id ? sButtonOn : sButton)) { phoneContact = c.Id; unread.Remove(c.Id); }
                GUI.enabled = true;
                cx += cr.width + 6;
            }

            var area = new Rect(body.x, body.y + 48, body.width, body.height - 48 - 62);
            GUI.DrawTexture(area, tCard);
            if (phoneContact == null)
            {
                GUI.Label(new Rect(area.x + 14, area.y + 14, area.width - 28, 90), "No numbers yet. People give theirs when they trust you, or you find them.", sMuted);
                return;
            }
            var msgs = texts.TryGetValue(phoneContact, out var l) ? l : new List<TextMsg>();
            float inner = area.width - 30;
            float mw = inner * .8f;
            float total = msgs.Sum(m => sSmall.CalcHeight(new GUIContent(m.Text), mw - 20) + 22) + 30;
            phoneScroll = GUI.BeginScrollView(area, phoneScroll, new Rect(0, 0, inner, Mathf.Max(total, area.height - 4)));
            float y = 10;
            if (msgs.Count == 0) GUI.Label(new Rect(10, y, inner - 20, 60), $"Text {MotelCast.NameOf(phoneContact)}. Nobody nearby will hear it.", sMuted);
            foreach (var m in msgs)
            {
                float mh = sSmall.CalcHeight(new GUIContent(m.Text), mw - 20) + 12;
                var mr = new Rect(m.FromPlayer ? inner - mw : 6, y, mw, mh);
                GUI.DrawTexture(mr, m.FromPlayer ? tBarBg : tCard);
                GUI.Label(new Rect(mr.x + 10, mr.y + 6, mw - 20, mh), m.Text, sSmall);
                y += mh + 10;
            }
            if (thinking.ContainsKey(phoneContact)) GUI.Label(new Rect(8, y, 80, 24), new string('.', 1 + (int)(Time.time * 3f) % 3), sSmall);
            GUI.EndScrollView();

            GUI.SetNextControlName("phone");
            phoneDraft = GUI.TextField(new Rect(body.x, body.yMax - 50, body.width, 48), phoneDraft, tuning.MaxLineChars, sField);
            GUI.FocusControl("phone");
        }

        private void DrawNotes(Rect body)
        {
            var entries = new List<(string title, string text, bool gold)>();
            if (!string.IsNullOrEmpty(Objective)) entries.Add(("Goal", Objective, true));
            foreach (var id in State.FoundSecrets)
            {
                var sd = MotelCast.Secret(id);
                if (sd != null) entries.Add((sd.Title, $"Learned from {MotelCast.NameOf(sd.Owner)}.", true));
            }
            foreach (var c in MotelCast.Clues.Where(c => State.FoundClues.Contains(c.Id)))
                entries.Add((c.Title, c.Text, false));

            float inner = body.width - 30;
            float total = entries.Sum(e => sSmall.CalcHeight(new GUIContent(e.text), inner - 24) + 52) + 10;
            notesScroll = GUI.BeginScrollView(body, notesScroll, new Rect(0, 0, inner, Mathf.Max(total, body.height - 4)));
            float y = 4;
            foreach (var e in entries)
            {
                float th = sSmall.CalcHeight(new GUIContent(e.text), inner - 24);
                GUI.DrawTexture(new Rect(0, y, inner, th + 44), tCard);
                var old = GUI.color;
                if (e.gold) GUI.color = new Color(1f, .85f, .55f);
                GUI.Label(new Rect(12, y + 6, inner - 24, 26), e.title, sName);
                GUI.color = old;
                GUI.Label(new Rect(12, y + 34, inner - 24, th + 4), e.text, sSmall);
                y += th + 52;
            }
            if (State.FoundClues.Count == 0 && State.FoundSecrets.Count == 0)
                GUI.Label(new Rect(12, y + 4, inner - 24, 60), "Nothing yet. Press E to look at things; what people admit lands here too.", sMuted);
            GUI.EndScrollView();
        }

        // ------------------------------------------------------------------ debug panel

        private void DrawPanel(float w)
        {
            float pw = 380, x = w - pw - 18, y = 18;
            var cards = MotelCast.All.ToList();
            float ph = 150 + cards.Count * 150 + 40 + 24 * 5;
            GUI.DrawTexture(new Rect(x, y, pw, ph), tPanel);
            float cx = x + 14, cy = y + 12, iw = pw - 28;

            // Evening + model status.
            GUI.Label(new Rect(cx, cy, iw, 28), "Debug  (F1)", sTitle);
            var llmColor = !useLLM ? new Color(.6f, .6f, .6f) : LlmOnline ? new Color(.45f, .8f, .5f) : new Color(.9f, .45f, .35f);
            Dot(new Rect(cx + iw - 82, cy + 6, 8, 8), llmColor);
            GUI.Label(new Rect(cx + iw - 70, cy + 1, 80, 22), useLLM ? (LlmOnline ? "LLM on" : "LLM off") : "offline", sTiny);
            cy += 32;
            Bar(new Rect(cx, cy, iw, 6), evening ? evening.progress : 0, new Color(.95f, .62f, .32f));
            cy += 14;
            string crateText = State.CrateOpen ? "Crate open" : State.CrateInPit ? "Crate in the pit" : $"Crate  {Pushers} pushing" + (Saboteurs > 0 ? $", {Saboteurs} kicking" : "");
            GUI.Label(new Rect(cx, cy, iw, 24), crateText + (State.Poured ? "   ·   poured" : ""), sSmall);
            cy += 28;
            Bar(new Rect(cx, cy, iw, 6), State.CrateProgress, new Color(.75f, .6f, .4f));
            cy += 18;

            foreach (var c in cards)
            {
                var m = State.Mind(c.Id);
                var npc = Npc(c.Id);
                GUI.DrawTexture(new Rect(cx - 4, cy, iw + 8, 142), tCard);
                Dot(new Rect(cx + 4, cy + 12, 12, 12), NpcColor(c.Id));
                GUI.Label(new Rect(cx + 24, cy + 4, 160, 24), c.Name, sName);
                if (m.PlayerHasNumber) GUI.Label(new Rect(cx + iw - 70, cy + 6, 70, 20), "number", sTiny);
                GUI.Label(new Rect(cx + 24, cy + 28, iw - 24, 22), npc ? npc.Doing : "", sTiny);
                float by = cy + 58;
                Meter(cx, by, iw, "Trust", m.Trust, new Color(.45f, .65f, .95f), null);
                Meter(cx, by + 20, iw, "Help", m.Will, new Color(.5f, .8f, .5f), null);
                var angry = m.MostAngryAt;
                Meter(cx, by + 40, iw, "Anger", m.MaxAnger, new Color(.92f, .42f, .35f), m.MaxAnger >= 5 ? MotelCast.NameOf(angry) : null);
                float sx = cx + 4;
                foreach (var sdef in MotelCast.SecretsOf(c.Id))
                {
                    bool found = State.FoundSecrets.Contains(sdef.Id);
                    string label = found ? sdef.Title : "? ? ?";
                    var size = sTiny.CalcSize(new GUIContent(label));
                    var chip = new Rect(sx, cy + 116, size.x + 12, 22);
                    if (chip.xMax > cx + iw) break;
                    GUI.DrawTexture(chip, found ? tBarBg : tCard);
                    var old = GUI.color;
                    GUI.color = found ? new Color(1f, .85f, .55f) : new Color(1, 1, 1, .6f);
                    GUI.Label(new Rect(chip.x + 6, chip.y + 1, size.x + 4, 21), label, sTiny);
                    GUI.color = old;
                    sx = chip.xMax + 5;
                }
                cy += 150;
            }

            GUI.Label(new Rect(cx, cy, iw, 24), $"Clues {State.FoundClues.Count}/{MotelCast.Clues.Count}   ·   Secrets {State.FoundSecrets.Count}/{MotelCast.Secrets.Count}", sSmall);
            cy += 28;
            foreach (var ev in State.Events.TakeLast(5).Reverse())
            {
                GUI.Label(new Rect(cx, cy, iw, 22), ev.Text, sTiny);
                cy += 24;
            }
        }

        private void Meter(float x, float y, float w, string label, float value, Color c, string note)
        {
            GUI.Label(new Rect(x + 4, y - 6, 64, 20), label, sTiny);
            Bar(new Rect(x + 66, y + 2, w - 66 - (note != null ? 80 : 4), 7), value / 100f, c);
            if (note != null) GUI.Label(new Rect(x + w - 76, y - 6, 80, 20), "at " + note, sTiny);
        }

        private void Bar(Rect r, float t, Color c)
        {
            GUI.DrawTexture(r, tBarBg);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), tWhite);
            GUI.color = old;
        }

        private void Dot(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, tWhite);
            GUI.color = old;
        }
    }
}
