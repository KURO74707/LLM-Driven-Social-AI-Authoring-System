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
    private RectTransform screen, card, phone, hud, composer, chat, evidence, alerts;
    private Text description;
    private Text heading, prompt, timer, count, budget, feed, notifications, pinned, toast, ending, hint;
    private RectTransform progress;
    private InputField nameField, line;
    private Button start, send, recipient, select;
    private Button[] tabs;
    private ScrollRect scroll;
    private int page, index, ping;
    private string target;
    private float hideAt;
    private readonly List<string> messages = new();
    private readonly List<string> pings = new();
    private Font font;
    private static readonly Color Ink = Hex("102432"), Mint = Hex("68F0CA"), Slate = Hex("254359"), Paper = Hex("F3F7EE");
    private static Color Hex(string code) { ColorUtility.TryParseHtmlString("#" + code, out var c); return c; }

    private static RectTransform Box(Transform parent, string title, float x, float y, float w, float h)
    {
        var r = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    private static RectTransform Panel(Transform parent, float x, float y, float w, float h, Color color)
    {
        var r = Box(parent, "Panel", x, y, w, h);
        r.gameObject.AddComponent<Image>().color = color;
        return r;
    }

    private Text Label(Transform parent, string value, float x, float y, float w, float h, int size = 20)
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
        colors.normalColor = Mint;
        colors.highlightedColor = Paper;
        colors.selectedColor = Mint;
        colors.disabledColor = Hex("7894A0");
        b.colors = colors;
        var t = Label(r, value, 5, 0, w - 10, 46, 18);
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Ink;
        b.onClick.AddListener(click);
        return b;
    }

    private InputField Field(Transform parent, int x, int y, int w)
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
        prompt = Label(screen, "", 330, 658, 620, 50, 24);
        prompt.alignment = TextAnchor.MiddleCenter;
        prompt.gameObject.AddComponent<Shadow>();
        var banner = Panel(hud, 0, 120, 404, 90, Slate);
        toast = Label(banner, "", 16, 0, 372, 90, 19);
        var keys = Panel(hud, 0, 714, 404, 46, Ink);
        Label(keys, "WASD  Move     TAB  Phone     F1  Graph", 16, 0, 380, 46, 18);
        hud.gameObject.SetActive(false);
        BuildPhone();
        BuildChats();
        if (game.Intro) BuildArrival();
        game.inventory.Added += c => Notify(c.RevealsPlayerSecret ? notices.secret : "Collected  /  " + c.DisplayName);
        game.director.Failed += _ => Notify("Connection interrupted. No response.");
        CursorMode(true);
        DayHandoff.Receive(game);
    }

    private void BuildPhone()
    {
        phone = Panel(screen, 728, 26, 526, 748, Ink);
        Label(phone, "OFFSITE    /    TEAM CHANNEL", 22, 9, 465, 54, 19).color = Mint;
        tabs = new[] { Button(phone,"Talk",22,68,103,()=>Page(0)),
            Button(phone,"Evidence",261,68,115,()=>Page(1)),
            Button(phone,"Alerts",386,68,118,()=>Page(2)),
            Button(phone,"Chats",135,68,116,()=>Page(3)) };
        tabs[1].gameObject.SetActive(!game.Intro);
        if (game.Intro)
        {
            var chats = tabs[3].GetComponent<RectTransform>();
            chats.sizeDelta = new Vector2(241, 46);
            tabs[3].GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(231, 46);
        }
        chat = Box(phone, "Chat", 22, 128, 482, 385);
        pinned = Label(chat, "", 0, 0, 482, 92);
        pinned.color = Hex("FFD690");
        var mask = Panel(chat, 0, 100, 482, 285, Slate);
        mask.gameObject.AddComponent<RectMask2D>();
        scroll = mask.gameObject.AddComponent<ScrollRect>();
        feed = Label(mask, "", 0, 0, 482, 285, 19);
        feed.alignment = TextAnchor.UpperLeft;
        feed.supportRichText = true;
        scroll.viewport = mask;
        scroll.content = feed.rectTransform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        evidence = Box(phone, "Evidence", 22, 128, 482, 385);
        select = Button(evidence, "", 0, 24, 482, () => index = index + 1 < game.inventory.Clues.Count ? index + 1 : 0);
        description = Label(evidence, "", 0, 85, 482, 250, 22);
        description.alignment = TextAnchor.UpperLeft;
        alerts = Box(phone, "Notifications", 22, 144, 482, 540);
        notifications = Label(alerts, "", 0, 0, 482, 540);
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
        for (int i = 0; i < tabs.Length; i++) tabs[i].targetGraphic.color = i == n ? Color.white : Hex("ACC2CA");
        chat.gameObject.SetActive(n == 0);
        if (n == 0) ScrollToLatest();
        evidence.gameObject.SetActive(n == 1);
        alerts.gameObject.SetActive(n == 2);
        Refresh();
    }

    private List<string> Nearby()
    {
        var actor = game.player.transform;
        return game.senses.WitnessesOf(SocialEventKind.Dialogue, actor, GameSession.Player)
            .Where(id => page != 1 || game.senses.Watched(game.Actor(id))).ToList();
    }

    private void Cycle()
    {
        if (page == 3)
        {
            mentions.gameObject.SetActive(!mentions.gameObject.activeSelf);
            return;
        }
        var list = Nearby();
        target = list.ElementAtOrDefault(list.IndexOf(target) + 1);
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
        bool texting = page == 3 && thread != null;
        composer.gameObject.SetActive(page == 0 || texting || show && clues.Count > 0);
        if (!composer.gameObject.activeSelf) return;
        var nearby = texting ? null : Nearby();
        if (!texting && !nearby.Contains(target)) target = null;
        recipient.interactable = !texting || thread.IsGroup;
        recipient.GetComponentInChildren<Text>().text = texting
            ? thread.IsGroup ? "@  " + (mention == null ? "Everyone" : NameOf(mention)) + "   v" : "Private   /   " + Title(thread)
            : (show ? "Show to  /  " : "To  /  ") + (target == null ? "Everyone nearby" : NameOf(target)) + "   >";
        int max = game.director.Tuning.MaxWordsPerLine, words = PlayerLine.CountWords(line.text);
        count.text = $"{words}/{max}";
        count.color = words > max ? Color.red : Paper;
        bool reserved = game.Intro && !game.Intro.CanSpend(texting ? thread.Id : null, target);
        bool repeat = game.Intro && !texting && game.Intro.AskingAgain(target);
        budget.text = $"Lines left today: {game.Budget.Remaining}\n" + (repeat ? DayZeroContent.AskAnother : game.Budget.IsExhausted ?
            "No lines left today." : reserved ? "Lines reserved for the tutorial." : game.events.Full ? "Queue full" :
            game.director.IsBusy ? "Waiting for a reply..." : texting ? Title(thread) : $"{nearby.Count} nearby");
        send.GetComponentInChildren<Text>().text = show ? "Show" : texting ? "Send" : "Say";
        send.interactable = Valid() && !reserved && (texting || nearby.Count > 0);
    }

    private void Send()
    {
        Refresh();
        if (!game.Running || !send.interactable) return;
        var words = line.text.Trim();
        var clue = page == 1 ? game.inventory.Clues[index] : null;
        if (words.Length > 0)
        {
            if (!game.Budget.TrySpend()) return;
            if (page == 3)
            {
                SendText(words);
                return;
            }
            if (!game.Intro && PerceptionService.Distance(game.player.transform, game.job.transform) <= game.Rules.JobStartRange)
                game.job.Begin();
        }
        game.events.Post(clue == null ? SocialEventKind.Dialogue : SocialEventKind.ShowEvidence,
            GameSession.Player, target, words, clue);
        if (game.Intro) game.Intro.Sent(null, target);
        Append(game.PlayerName + (target == null ? "" : " to " + game.Body(target).definition.displayName),
            (clue == null ? "" : "[" + clue.DisplayName + "] ") + words, Mint);
        line.text = "";
        Page(0);
    }

    private void Append(string who, string words, Color color)
    {
        messages.Add($"<color=#{ColorUtility.ToHtmlStringRGB(color)}><b>{who}</b></color>   " + (words ?? "").Replace("<", "‹"));
        feed.text = string.Join("\n\n", messages);
        if (chat.gameObject.activeInHierarchy) ScrollToLatest();
    }

    private void ScrollToLatest()
    {
        feed.rectTransform.sizeDelta = new Vector2(482, Mathf.Max(285, feed.preferredHeight + 10));
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0;
    }

    public void Reply(NpcReply reply)
    {
        Append(reply.DisplayName, reply.Response.dialogue, game.Body(reply.NpcId).label.color);
        if (game.Intro && game.Intro.Choosing) DinnerReply(reply);
    }
    public void Prompt(string value) => prompt.text = value;
    public void Notify(string value)
    {
        pings.Add(value);
        notifications.text = string.Join("\n\n", pings);
        toast.transform.parent.gameObject.SetActive(true);
        toast.text = value;
        hideAt = Time.time + game.Rules.SpeechSeconds;
    }

    private void Update()
    {
        if (!game.Running) { start.interactable = DayOneRules.ValidName(nameField.text); return; }
        if (game.Intro) UpdateArrival();
        while (!game.Intro && ping < notices.schedule.Length && notices.schedule[ping].seconds <= game.Seconds)
            Notify(notices.schedule[ping++].message);
        if (Time.time > hideAt) toast.transform.parent.gameObject.SetActive(false);
        if (IsOpen) Refresh();
        if (game.Intro) return;
        var job = game.job;
        int time = Mathf.CeilToInt(game.Left);
        timer.text = $"HIGH TIDE   {time/60:00}:{time%60:00}      CRATE   {job.State.Progress:P0}\n" +
            (job.Active ? $"Effort   {job.Effort:0.#} / {job.State.RequiredBodies}     •     Haul to camp" : "Find the crate on the south shore");
        progress.sizeDelta = new Vector2(368 * job.State.Progress, 8);
    }

    private static void CursorMode(bool ui)
    {
        Cursor.lockState = ui ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = ui;
    }

    public void Toggle()
    {
        phone.gameObject.SetActive(!IsOpen);
        CursorMode(IsOpen || game.Intro && game.Intro.Choosing);
        if (game.Intro) turnsPanel.gameObject.SetActive(game.Intro.Choosing && !IsOpen);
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
        if (game.Intro)
        {
            pinned.text = DayZeroContent.AppIntro;
            CursorMode(false);
            Page(3);
            return;
        }
        pinned.text = "PINNED   /   Greg\n" + notices.opening.Replace("[Name]", game.PlayerName);
        Toggle();
    }

    public void End()
    {
        if (IsOpen) Toggle();
        CursorMode(true);
        hud.gameObject.SetActive(false);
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
