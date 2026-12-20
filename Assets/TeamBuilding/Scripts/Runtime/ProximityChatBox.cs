using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static CompanyApp;

/// <summary>Local speech only. Phone messages stay in the sender's ChatInbox thread.</summary>
public sealed class ProximityChatBox : MonoBehaviour
{
    private GameSession game;
    private SocialTuning Tuning => game.director.Tuning;
    public ProximityChatLog Log { get; private set; }
    public bool IsOpen => composer && composer.gameObject.activeSelf;
    private string thinking, target;
    private bool cycling;
    public string Thinking => game.director.IsBusy ? thinking : null;

    private RectTransform canvas, composer, viewport;
    private Image background;
    private InputField draft;
    private Text dot, recipient, listeners, counter, bubble;
    private float bubbleUntil, scroll, width;
    private readonly List<(Text label, CanvasGroup fade, ChatLine line)> rows = new();
    private const float Gap = 6, RowHeight = 24;

    public void Build(GameSession session, RectTransform root)
    {
        game = session;
        canvas = root;
        Log = new ProximityChatLog(Tuning);
        Log.Added += _ => scroll = 0;
        game.director.Submitted += e => thinking = e.ActorId == GameSession.Player &&
            (e.Kind == SocialEventKind.Dialogue || e.Kind == SocialEventKind.ShowEvidence) ? e.TargetId : null;
        game.director.Failed += _ => SystemLine("Connection interrupted.");

        var app = game.app;
        viewport = Panel(canvas, 20, -76, 0, 0, new Color(.035f, .09f, .14f, .76f));
        viewport.anchorMin = viewport.anchorMax = viewport.pivot = Vector2.zero;
        viewport.gameObject.AddComponent<RectMask2D>();
        background = viewport.GetComponent<Image>();
        background.enabled = false;

        composer = Panel(canvas, 20, -76, 0, 160, Ink);
        composer.anchorMin = composer.anchorMax = composer.pivot = Vector2.zero;
        recipient = app.Label(composer, "", 12, 0, 256, 36, 18);
        recipient.color = Mint;
        counter = app.Label(composer, "", 0, 0, 160, 36, 16);
        counter.alignment = TextAnchor.MiddleRight;
        counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = counter.rectTransform.pivot = Vector2.one;
        counter.rectTransform.anchoredPosition = new Vector2(-12, -119);
        draft = app.Field(composer, 10, 36, 0);
        draft.onValidateInput = (_, _, c) => char.IsControl(c) ? '\0' : c;
        listeners = app.Label(composer, "", 12, 87, 0, 42, 16);
        app.Label(composer, "Tab  Recipient    Shift+Tab  Phone", 12, 119, 244, 36, 15).color = Mint;
        var help = app.Label(composer, "Enter  Send    Esc  Close", 0, 0, 174, 36, 15);
        help.rectTransform.anchorMin = help.rectTransform.anchorMax = help.rectTransform.pivot = Vector2.one;
        help.rectTransform.anchoredPosition = new Vector2(-12, 0);
        help.alignment = TextAnchor.MiddleRight;
        dot = app.Label(canvas, "•", 0, 0, 24, 24, 22);
        dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = dot.rectTransform.pivot = Vector2.one * .5f;
        dot.alignment = TextAnchor.MiddleCenter;
        dot.gameObject.AddComponent<Shadow>();
        bubble = app.Label(canvas, "", 0, 0, 310, 0, 18);
        bubble.alignment = TextAnchor.LowerCenter;
        bubble.rectTransform.pivot = new Vector2(.5f, 0);
        bubble.gameObject.AddComponent<Outline>();
        bubble.gameObject.SetActive(false);
        composer.gameObject.SetActive(false);
        dot.gameObject.SetActive(false);
    }

    public IReadOnlyList<string> VisibleListeners() =>
        ProximityChat.VisibleListeners(game.senses.Listeners(), game.view.aspect, Tuning);

    private string NameOf(string id) => game.Body(id).definition.displayName;

    // Called by PlayerController after updating the shoulder view, before processing world input.
    public void HandleInput(InputActionMap map)
    {
        bool opening = !IsOpen;
        var keyboard = Keyboard.current;
        bool tab = map["App"].WasPressedThisFrame();
        if (map["Cancel"].WasPressedThisFrame()) { Close(); return; }
        if (tab && keyboard.shiftKey.isPressed) { game.app.Toggle(); return; }
        if (opening)
        {
            composer.gameObject.SetActive(true);
            dot.gameObject.SetActive(true);
            draft.Select();
            draft.ActivateInputField();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        var people = game.senses.Listeners();
        var visible = ProximityChat.VisibleListeners(people, game.view.aspect, Tuning);
        string previous = target;
        if (target != null && !visible.Contains(target)) cycling = false;
        if (!cycling) target = ProximityChat.Addressee(people, game.view.aspect, Tuning);
        if (tab)
        {
            target = ProximityChat.NextAddressee(visible, target);
            cycling = true; // Everyone nearby is also an explicit choice.
        }
        if (target != null && target != previous) game.Body(target).Address();
        recipient.text = "To " + (target == null ? "everyone nearby" : NameOf(target)) + "  ▸";
        listeners.text = visible.Count == 0 ? "Nobody you can see is close enough to hear you."
            : "Heard by  " + string.Join(", ", visible.Select(NameOf));

        float wheel = Mouse.current?.scroll.y.ReadValue() ?? 0;
        if (wheel != 0) scroll += Mathf.Sign(wheel) * RowHeight;
        if (!opening && keyboard.enterKey.wasPressedThisFrame) Send();
    }

    public void Close()
    {
        if (!IsOpen) return;
        draft.DeactivateInputField();
        composer.gameObject.SetActive(false);
        dot.gameObject.SetActive(false);
        target = null;
        cycling = false;
        scroll = 0;
    }

    private void Send()
    {
        var words = draft.text.Trim();
        int max = Tuning.MaxWordsPerLine;
        if (!DayOneRules.CanSend(words, max, game.Budget.IsExhausted, false))
        {
            if (game.Budget.IsExhausted) SystemLine("No lines left today.");
            else if (words.Length > 0) SystemLine($"Too many words ({PlayerLine.CountWords(words)}/{max}).");
            return;
        }
        if (game.events.Full) { SystemLine("Queue full. Try again shortly."); return; }
        if (game.Intro && !game.Intro.CanSpend(null, target))
        {
            SystemLine("Lines reserved for the tutorial.");
            return;
        }
        if (!game.Budget.TrySpend()) return;
        if (!game.Intro && PerceptionService.Distance(game.player.transform, game.job.transform) <= game.Rules.JobStartRange)
            game.job.Begin();
        game.events.Post(SocialEventKind.Dialogue, GameSession.Player, target, words);
        PlayerSpoke(target, words);
        if (game.Intro)
        {
            if (game.Intro.AskingAgain(target)) SystemLine(DayZeroContent.AskAnother);
            game.Intro.Sent(null, target);
        }
        draft.text = "";
        Close();
    }

    public void PlayerSpoke(string to, string text)
    {
        if (to != null) game.Body(to).Address();
        Log.Add(ChatLineKind.Player, GameSession.Player, to, text, Time.time);
        bubble.text = text;
        bubble.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bubble.preferredHeight + Gap);
        bubbleUntil = Time.time + game.Rules.SpeechSeconds;
    }

    public ChatLine Heard(NpcBody speaker, string to, string text)
    {
        if (thinking == speaker.Id) thinking = null;
        return Log.Heard(speaker.Id, to, text, PerceptionService.Distance(game.player.transform, speaker.transform), Time.time);
    }

    public void Say(NpcBody speaker, string text)
    {
        var heard = Heard(speaker, null, text);
        if (heard != null) speaker.Speak(heard.Text);
    }

    public void Narrate(string text) => Log.Add(ChatLineKind.Narration, null, null, text, Time.time);
    private void SystemLine(string text) => Log.Add(ChatLineKind.System, null, null, text, Time.time);

    private void LateUpdate()
    {
        if (!game.Running)
        {
            Close();
            viewport.gameObject.SetActive(false);
            bubble.gameObject.SetActive(false);
            return;
        }
        float w = Mathf.Max(420, canvas.rect.width * .34f);
        if (width != w)
        {
            width = w;
            composer.sizeDelta = new Vector2(width, composer.sizeDelta.y);
            draft.GetComponent<RectTransform>().sizeDelta = new Vector2(width - 20, 50);
            draft.textComponent.rectTransform.sizeDelta = new Vector2(width - 40, 50);
            listeners.rectTransform.sizeDelta = new Vector2(width - 24, 42);
        }
        if (IsOpen)
        {
            if (!draft.isFocused) draft.ActivateInputField();
            int count = PlayerLine.CountWords(draft.text);
            counter.text = $"{count}/{Tuning.MaxWordsPerLine}    Lines left {game.Budget.Remaining}";
            counter.color = count > Tuning.MaxWordsPerLine ? Color.red : Paper;
        }
        RenderHistory();
        bubble.gameObject.SetActive(Time.time < bubbleUntil);
        if (bubble.gameObject.activeSelf)
        {
            var head = game.player.transform.position + Vector3.up * game.player.motor.height;
            var point = game.view.WorldToViewportPoint(head);
            bubble.rectTransform.anchorMin = bubble.rectTransform.anchorMax = new Vector2(point.x, point.y);
        }
    }

    private void RenderHistory()
    {
        if (!IsOpen && !viewport.gameObject.activeSelf &&
            (Log.Lines.Count == 0 || Log.Alpha(Log.Lines[^1], Time.time) <= 0)) return;
        var lines = IsOpen ? Log.Lines : Log.Recent(Time.time);
        viewport.gameObject.SetActive(IsOpen || lines.Count > 0);
        if (!viewport.gameObject.activeSelf) return;
        // The grey box has bright sand directly behind the transcript and gather captions.
        background.enabled = IsOpen || game.player.spots.Length > 0;
        float height = Mathf.Max(1, Tuning.ChatVisibleLines) * (RowHeight + Gap);
        viewport.anchoredPosition = composer.anchoredPosition + Vector2.up * (IsOpen ? composer.sizeDelta.y : 0);
        float used = Gap;
        for (int i = 0; i < lines.Count; i++)
        {
            if (i == rows.Count)
            {
                var row = game.app.Label(viewport, "", 10, 0, 0, 0, 18);
                row.alignment = TextAnchor.LowerLeft;
                row.rectTransform.anchorMin = row.rectTransform.anchorMax = row.rectTransform.pivot = Vector2.zero;
                row.gameObject.AddComponent<Shadow>().effectColor = Color.black;
                rows.Add((row, row.gameObject.AddComponent<CanvasGroup>(), null));
            }
            var (label, fade, previous) = rows[i];
            var line = lines[lines.Count - 1 - i];
            label.gameObject.SetActive(true);
            if (label.rectTransform.sizeDelta.x != width - 20 || previous != line)
            {
                Format(label, line);
                rows[i] = (label, fade, line);
            }
            fade.alpha = IsOpen ? 1 : Log.Alpha(line, Time.time);
            used += label.rectTransform.sizeDelta.y + Gap;
        }
        for (int i = lines.Count; i < rows.Count; i++) rows[i].label.gameObject.SetActive(false);
        if (!IsOpen) height = Mathf.Min(used, canvas.rect.height - 310);
        viewport.sizeDelta = new Vector2(width, height);
        scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, used - height));
        float y = Gap - scroll;
        for (int i = 0; i < lines.Count; i++)
        {
            var rect = rows[i].label.rectTransform;
            rect.anchoredPosition = new Vector2(10, y);
            y += rect.sizeDelta.y + Gap;
        }
    }

    private void Format(Text label, ChatLine line)
    {
        label.supportRichText = true;
        label.fontStyle = FontStyle.Normal;
        label.fontSize = 18;
        label.color = Paper;
        string text = line.Text.Replace("<", "‹");
        switch (line.Kind)
        {
            case ChatLineKind.Muffled:
                label.fontStyle = FontStyle.Italic;
                label.color = new Color(.75f, .8f, .83f);
                text = "(muffled)  " + NameOf(line.SpeakerId) + "  " + text;
                break;
            case ChatLineKind.Narration:
                label.fontStyle = FontStyle.Italic;
                break;
            case ChatLineKind.System:
                label.fontSize = 16;
                label.color = new Color(.75f, .8f, .83f);
                break;
            default:
                bool player = line.Kind == ChatLineKind.Player;
                var color = player ? Mint : game.Body(line.SpeakerId).label.color;
                string who = player ? "You" : NameOf(line.SpeakerId);
                if (player && line.AddresseeId != null) who += " → " + NameOf(line.AddresseeId);
                text = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}><b>{who}</b></color>  " + text;
                break;
        }
        label.text = text;
        label.rectTransform.sizeDelta = new Vector2(width - 20, 0);
        label.rectTransform.sizeDelta = new Vector2(width - 20, label.preferredHeight + 2);
    }
}
