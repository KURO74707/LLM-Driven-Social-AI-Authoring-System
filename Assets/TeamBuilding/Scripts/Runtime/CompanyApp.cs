using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Events;

public sealed partial class CompanyApp : MonoBehaviour
{
    public GameSession game;
    public NotificationScheduleAsset notices;
    public bool IsOpen => phone.gameObject.activeSelf;
    private RectTransform screen, card, phone, hud, composer, evidence, alerts, keys;
    private Text description;
    private Text heading, prompt, timer, count, budget, notifications, toast, ending, hint;
    private RectTransform progress;
    private InputField nameField, line;
    private Button start, send, recipient, select;
    private Button[] tabs;
    private int page, index, ping;
    private string target;
    private float hideAt;
    private readonly List<string> pings = new();
    private readonly Queue<string> queuedToasts = new();
    private Font font;
    internal static readonly Color Ink = Hex("3D3E2B"), Mint = Hex("A2B562"), Slate = Hex("595A3D"), Paper = Hex("CAD6AA"), Rust = Hex("9A5A3C");
    private static Color Hex(string code) { ColorUtility.TryParseHtmlString("#" + code, out var c); return c; }

    internal static RectTransform Box(Transform parent, string title, float x, float y, float w, float h)
    {
        var r = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    internal static RectTransform Panel(Transform parent, float x, float y, float w, float h, Color color)
    {
        var r = Box(parent, "Panel", x, y, w, h);
        r.gameObject.AddComponent<Image>().color = color;
        if (h > 8 && color != Color.white)
        {
            var edge = r.gameObject.AddComponent<Outline>();
            edge.effectColor = color == Ink ? Slate : Ink;
            edge.effectDistance = Vector2.one;
        }
        return r;
    }

    internal Text Label(Transform parent, string value, float x, float y, float w, float h, int size = 20)
    {
        var t = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<Text>();
        t.font = font;
        t.text = value;
        t.fontSize = size;
        t.color = Paper;
        t.alignment = TextAnchor.MiddleLeft;
        t.raycastTarget = false;
        t.supportRichText = false;
        return t;
    }

    private Button Button(Transform parent, string value, int x, int y, int w, UnityAction click)
    {
        var r = Panel(parent, x, y, w, 46, Color.white);
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = r.GetComponent<Image>();
        var colors = b.colors;
        colors.fadeDuration = 0;
        colors.normalColor = Mint;
        colors.highlightedColor = Paper;
        colors.selectedColor = Mint;
        colors.pressedColor = Hex("AEBA8B");
        colors.disabledColor = Hex("AEBA8B");
        b.colors = colors;
        var t = Label(r, value, 5, 0, w - 10, 46, 18);
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Ink;
        b.onClick.AddListener(click);
        return b;
    }

    internal InputField Field(Transform parent, int x, int y, float w)
    {
        var r = Panel(parent, x, y, w, 50, Paper);
        var t = Label(r, "", 10, 0, w - 20, 50);
        t.color = Ink;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var f = r.gameObject.AddComponent<InputField>();
        f.targetGraphic = r.GetComponent<Image>();
        f.textComponent = t;
        return f;
    }

    public Text CreateCaption()
    {
        var box = Panel(screen.parent, 0, 0, 100, 30, Ink);
        box.SetAsFirstSibling();
        box.anchorMin = box.anchorMax = box.pivot = Vector2.zero;
        box.GetComponent<Image>().raycastTarget = false;
        var text = Label(box, "", 0, 0, 0, 0, 18);
        text.alignment = TextAnchor.MiddleCenter;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(9, 4);
        text.rectTransform.offsetMax = new Vector2(-9, -4);
        return text;
    }

    private void Start()
    {
        font = Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI", "Segoe UI Emoji", "Arial"}, 22);
        new GameObject("App input", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var canvas = new GameObject("Offsite", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        screen = Box(canvas.transform, "Offsite", 0, 0, 1280, 800);
        screen.anchorMin = screen.anchorMax = screen.pivot = Vector2.one * .5f;

        card = Panel(screen, 330, 132, 620, 536, Ink);
        Label(card, game.Intro ? "OFFSITE    /    DAY  00" : "OFFSITE    /    DAY  01", 44, 32, 490, 40).color = Mint;
        heading = Label(card, "Team Building", 42, 80, 540, 75, 54);
        heading.fontStyle = FontStyle.Bold;
        hint = Label(card, "What's your name?", 44, 201, 500, 40, 25);
        nameField = Field(card, 44, 258, 532);
        nameField.text = "Riley";
        start = Button(card, "Start day", 44, 348, 532, () => game.Begin(nameField.text));
        ending = Label(card, "", 44, 168, 540, 340, 23);
        ending.alignment = TextAnchor.UpperLeft;

        hud = Panel(screen, 20, 20, 404, 112, Ink);
        timer = Label(hud, "", 18, 5, 376, 69, 19);
        progress = Panel(Panel(hud, 18, 83, 368, 8, Slate), 0, 0, 0, 8, Mint);
        prompt = Label(Panel(screen, 330, 658, 620, 50, Ink), "", 0, 0, 620, 50, 24);
        prompt.alignment = TextAnchor.MiddleCenter;
        Prompt("");
        var banner = Panel(hud, 0, 120, 404, 90, Rust);
        toast = Label(banner, "", 16, 0, 372, 90, 19);
        keys = Panel(canvas.transform, 20, -20, 410, 46, Ink);
        keys.anchorMin = keys.anchorMax = keys.pivot = Vector2.zero;
        Label(keys, "WASD Move    Enter Talk    Tab Phone    F1 Graph", 12, 0, 386, 46, 16);
        keys.gameObject.SetActive(false);
        hud.gameObject.SetActive(false);
        if (game.player.spots.Length > 0) BuildQuota();
        game.Chat.Build(game, canvas.GetComponent<RectTransform>());
        BuildPhone();
        BuildChats();
        if (game.Intro) BuildArrival();
        game.inventory.Added += c => Notify(c.Id == Evidence.CutRope && quotaRun
            ? "This rope didn't snap. It's been cut halfway through."
            : c.RevealsPlayerSecret ? notices.secret : "Collected  /  " + c.DisplayName);
        CursorMode(true);
        DayHandoff.Receive(game);
    }

    private void BuildPhone()
    {
        phone = Panel(screen, 728, 26, 526, 748, Ink);
        Label(phone, "OFFSITE    /    TEAM CHANNEL", 22, 9, 465, 54, 19).color = Mint;
        tabs = new[] { Button(phone,"Chats",22,68,game.Intro ? 318 : 154,()=>Page(0)),
            Button(phone,"Evidence",186,68,154,()=>Page(1)),
            Button(phone,"Alerts",350,68,154,()=>Page(2)) };
        tabs[1].gameObject.SetActive(!game.Intro);
        evidence = Box(phone, "Evidence", 22, 128, 482, 385);
        select = Button(evidence, "", 0, 24, 482, () => index = index + 1 < game.inventory.Clues.Count ? index + 1 : 0);
        description = Label(evidence, "", 0, 85, 482, 250, 22);
        description.alignment = TextAnchor.UpperLeft;
        alerts = Box(phone, "Notifications", 22, 144, 482, 540);
        alerts.gameObject.AddComponent<RectMask2D>();
        var alertScroll = alerts.gameObject.AddComponent<ScrollRect>();
        alertScroll.viewport = alerts;
        alertScroll.horizontal = false;
        alertScroll.movementType = ScrollRect.MovementType.Clamped;
        notifications = Label(alerts, "", 0, 0, 482, 540);
        notifications.raycastTarget = true;
        alertScroll.content = notifications.rectTransform;
        notifications.alignment = TextAnchor.UpperLeft;
        composer = Box(phone, "Compose", 22, 525, 482, 210);
        recipient = Button(composer, "", 0, 0, 352, Cycle);
        count = Label(composer, "", 380, 0, 100, 46);
        line = Field(composer, 0, 57, 482);
        budget = Label(composer, "", 0, 115, 330, 90, 18);
        send = Button(composer, "Send", 344, 125, 138, Send);
        Label(phone, "TAB  Close", 392, 16, 120, 40, 17);
        phone.gameObject.SetActive(false);
    }

    private void Page(int n)
    {
        if (page != n) line.text = "";
        page = n;
        ShowChats();
        for (int i = 0; i < tabs.Length; i++)
        {
            var colors = tabs[i].colors;
            colors.normalColor = i == n ? Mint : Slate;
            colors.selectedColor = colors.normalColor;
            colors.highlightedColor = i == n ? Paper : Ink;
            colors.pressedColor = colors.highlightedColor;
            tabs[i].colors = colors;
            tabs[i].GetComponentInChildren<Text>().color = i == n ? Ink : Paper;
        }
        evidence.gameObject.SetActive(n == 1);
        alerts.gameObject.SetActive(n == 2);
        Refresh();
    }

    private void Cycle()
    {
        if (page == 0) mentions.gameObject.SetActive(!mentions.gameObject.activeSelf);
        else target = ProximityChat.NextAddressee(game.Chat.VisibleListeners(), target);
        Refresh();
    }

    private bool Valid() => !game.events.Full && DayOneRules.CanSend(line.text,
        game.director.Tuning.MaxWordsPerLine, game.Budget.IsExhausted, page == 1);

    private void Refresh()
    {
        bool show = page == 1;
        var clues = game.inventory.Clues;
        if (show)
        {
            select.interactable = clues.Count > 0;
            select.GetComponentInChildren<Text>().text = clues.Count == 0 ? "No evidence collected" : clues[index].DisplayName + "    /    Next >";
            description.text = clues.Count == 0 ? "Search the lookout and Greg's bag by the crate."
                : clues[index].Description.Replace("[Player]", game.PlayerName) + "\n\nAdd a line below or show silently.";
        }
        bool texting = page == 0 && thread != null;
        composer.gameObject.SetActive(texting || show && clues.Count > 0);
        if (!composer.gameObject.activeSelf) return;
        var nearby = texting ? null : game.Chat.VisibleListeners();
        if (!texting && !nearby.Contains(target)) target = null;
        recipient.interactable = !texting || thread.IsGroup;
        recipient.GetComponentInChildren<Text>().text = texting
            ? thread.IsGroup ? "@  " + (mention == null ? "Everyone" : NameOf(mention)) + "   v" : "Private   /   " + Title(thread)
            : "Show to  /  " + (target == null ? "Everyone nearby" : NameOf(target)) + "   >";
        int max = game.director.Tuning.MaxWordsPerLine, words = PlayerLine.CountWords(line.text);
        count.text = $"{words}/{max}";
        count.color = words > max ? Rust : Paper;
        bool reserved = game.Intro && texting && !game.Intro.CanSpend(thread.Id, mention);
        budget.text = $"Lines left today: {game.Budget.Remaining}\n" + (game.Budget.IsExhausted ?
            "No lines left today." : reserved ? "Lines reserved for the tutorial." : game.events.Full ? "Queue full" :
            game.director.IsBusy ? "Waiting for a reply..." : texting ? Title(thread) : $"{nearby.Count} visible nearby");
        send.GetComponentInChildren<Text>().text = show ? "Show" : "Send";
        send.interactable = Valid() && !reserved && (texting || nearby.Count > 0);
    }

    private void Send()
    {
        Refresh();
        if (!game.Running || !composer.gameObject.activeSelf || !send.interactable) return;
        var words = line.text.Trim();
        if (words.Length > 0 && !game.Budget.TrySpend()) return;
        if (page == 0)
        {
            SendText(words);
            return;
        }
        var clue = game.inventory.Clues[index];
        game.events.Post(SocialEventKind.ShowEvidence, GameSession.Player, target, words, clue);
        game.Chat.PlayerSpoke(target, $"[{clue.DisplayName}] {words}".TrimEnd());
        line.text = "";
        Toggle();
    }

    public void Prompt(string value)
    {
        prompt.text = value;
        prompt.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(value));
    }
    public void Notify(string value, bool defer = false)
    {
        pings.Add(value);
        notifications.text = string.Join("\n\n", pings);
        notifications.rectTransform.sizeDelta = new Vector2(482, Mathf.Max(540, notifications.preferredHeight + 8));
        if (defer && Time.time < hideAt) queuedToasts.Enqueue(value);
        else ShowToast(value);
    }

    private void ShowToast(string value)
    {
        toast.transform.parent.gameObject.SetActive(true);
        toast.text = value;
        hideAt = Time.time + game.Rules.SpeechSeconds;
    }

    private void Update()
    {
        if (!game.Running) { start.interactable = DayOneRules.ValidName(nameField.text); return; }
        if (game.Intro) UpdateArrival();
        if (Time.time >= hideAt && queuedToasts.Count > 0) ShowToast(queuedToasts.Dequeue());
        // The first scheduled reminder is due at zero. Let Greg's pinned toast finish first.
        if (!game.Intro && Time.time > hideAt && ping < notices.schedule.Length && notices.schedule[ping].seconds <= game.Seconds)
            Notify(notices.schedule[ping++].message);
        if (Time.time > hideAt) toast.transform.parent.gameObject.SetActive(false);
        if (IsOpen) Refresh();
        if (game.Intro) return;
        var job = game.job;
        int time = Mathf.CeilToInt(game.Left);
        timer.text = $"HIGH TIDE   {time/60:00}:{time%60:00}      CRATE   {job.State.Progress:P0}\n" +
            (job.Active ? $"Haul to camp   •   {job.State.RequiredBodies} pushers needed" : "Find the crate on the south shore");
        progress.sizeDelta = new Vector2(368 * job.State.Progress, 8);
    }

    private static void CursorMode(bool ui)
    {
        Cursor.lockState = ui ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = ui;
    }

    public void Toggle()
    {
        game.Chat.Close();
        phone.gameObject.SetActive(!IsOpen);
        CursorMode(IsOpen || game.Intro && game.Intro.Choosing);
        if (game.Intro) turnsPanel.gameObject.SetActive(game.Intro.Choosing && !IsOpen);
        if (quotaPanel) quotaPanel.gameObject.SetActive(!IsOpen);
        if (IsOpen)
        {
            if (game.Intro) game.Intro.Opened();
            Page(page);
        }
    }

    public void Opening()
    {
        card.gameObject.SetActive(false);
        hud.gameObject.SetActive(true);
        keys.gameObject.SetActive(true);
        CursorMode(false);
        Page(0);
        if (!game.Intro)
        {
            Notify("PINNED   /   Greg    " + notices.opening.Replace("[Name]", game.PlayerName));
            if (quotaRun)
            {
                // Day 1 starts after Greg's death. Skip the old welcome/hydration ping.
                while (ping < notices.schedule.Length && notices.schedule[ping].seconds == 0) ping++;
                var q = quotaRun.Quota;
                Notify($"Today's KPIs: Water {q.Water} · Food {q.Food} · Firewood {q.Firewood} · Materials {q.Materials} (rope at the lookout)");
            }
        }
    }

    public void HideForEvening() => screen.parent.gameObject.SetActive(false);

    public void End()
    {
        if (IsOpen) Toggle();
        CursorMode(true);
        if (quotaRun)
        {
            HideForEvening();
            return;
        }
        hud.gameObject.SetActive(false);
        keys.gameObject.SetActive(false);
        Prompt("");
        card.gameObject.SetActive(true);
        nameField.gameObject.SetActive(false);
        hint.gameObject.SetActive(false);
        start.gameObject.SetActive(false);
        heading.text = game.job.State.IsComplete ? game.day.saved : game.day.lost;
        UpdateSummary();
        // The final leadership report can still be waiting behind a line.
        game.director.Evaluated += (_, _) => UpdateSummary();
    }

    private void UpdateSummary()
    {
        ending.text = $"Clues found  /  {game.inventory.Clues.Count}\n" +
            string.Join(", ", game.inventory.Clues.Select(c => c.DisplayName)) + "\n\n" +
            string.Join("\n\n", game.bodies.Select(n => n.definition.displayName + " " +
                game.day.BodyLanguage(game.director.Graph.TowardPlayer(n.Id))));
    }
}
