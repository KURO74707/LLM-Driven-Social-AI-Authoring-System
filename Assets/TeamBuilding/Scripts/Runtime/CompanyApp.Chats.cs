using System.Collections.Generic;
using System.Linq;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CompanyApp
{
    private RectTransform threads, conversation, mentions;
    private ChatThread thread;
    private string mention;
    private Text unread, back, transcript;
    private ScrollRect chatScroll;
    private readonly Dictionary<ChatThread, Text> titles = new();

    private string NameOf(string id) => id == GameSession.Player ? game.PlayerName : game.Body(id).definition.displayName;
    private string Title(ChatThread t) => t.IsGroup ? t.Title : NameOf(t.MemberIds.First(id => id != GameSession.Player));

    private void BuildChats()
    {
        unread = Label(Panel(keys, 420, 0, 175, 46, Slate), "", 12, 0, 155, 46, 18);
        unread.color = Mint;
        threads = Box(phone, "Threads", 22, 144, 482, 540);
        int y = 0;
        foreach (var item in game.Inbox.Threads.OrderByDescending(t => t.IsGroup))
        {
            var button = Button(threads, "", 0, y, 482, () => OpenThread(item));
            var title = button.GetComponentInChildren<Text>();
            title.alignment = TextAnchor.MiddleLeft;
            titles.Add(item, title);
            y += 58;
        }
        conversation = Box(phone, "Messages", 22, 132, 482, 385);
        back = Button(conversation, "", 0, 0, 482, () => Page(0)).GetComponentInChildren<Text>();
        var mask = Panel(conversation, 0, 58, 482, 322, Slate);
        mask.gameObject.AddComponent<RectMask2D>();
        chatScroll = mask.gameObject.AddComponent<ScrollRect>();
        transcript = Label(mask, "", 10, 0, 462, 322, 19);
        transcript.alignment = TextAnchor.UpperLeft;
        chatScroll.viewport = mask;
        chatScroll.content = transcript.rectTransform;
        chatScroll.horizontal = false;
        chatScroll.movementType = ScrollRect.MovementType.Clamped;

        mentions = Box(phone, "Mention", 22, 525 - (game.bodies.Length + 1) * 48, 352, 0);
        y = 0;
        foreach (var id in game.bodies.Select(b => b.Id).Prepend(null))
        {
            Button(mentions, id == null ? "Everyone" : NameOf(id), 0, y, 352, () =>
            {
                mention = id;
                mentions.gameObject.SetActive(false);
                Refresh();
            });
            y += 48;
        }
        game.Inbox.Received += Received;
        Badges();
    }

    private void Badges()
    {
        int total = game.Inbox.TotalUnread;
        unread.text = total > 0 ? $"TAB   •   {total} unread" : "TAB   /   Offsite";
        tabs[0].GetComponentInChildren<Text>(true).text = total > 0 ? $"Chats ({total})" : "Chats";
        foreach (var pair in titles)
        {
            var t = pair.Key;
            pair.Value.text = "   " + (t.IsGroup ? "#   " : "DM   /   ") + Title(t) + (t.Unread > 0 ? $"     ({t.Unread})" : "");
        }
    }

    private void ShowChats()
    {
        thread = null;
        threads.gameObject.SetActive(page == 0);
        conversation.gameObject.SetActive(false);
        mentions.gameObject.SetActive(false);
    }

    private void OpenThread(ChatThread item)
    {
        line.text = "";
        thread = item;
        mention = null;
        threads.gameObject.SetActive(false);
        conversation.gameObject.SetActive(true);
        back.text = "<  Chats     /     " + Title(item);
        RenderThread();
        Refresh();
    }

    private void Received(ChatThread item, AppMessage message)
    {
        if (IsOpen && item == thread) RenderThread();
        else Badges();
        if (message.SenderId != GameSession.Player && (!IsOpen || message.Scripted))
            Notify(NameOf(message.SenderId) + (item.IsGroup ? "  /  Team   " : "  /  DM   ") + message.Text,
                defer: quotaRun && message.Scripted);
    }

    private void RenderThread()
    {
        thread.MarkRead();
        if (game.Intro) game.Intro.Read(thread.Id);
        Badges();
        transcript.text = string.Join("\n\n", thread.Messages.Select(m => NameOf(m.SenderId) + "   " + m.Text));
        transcript.rectTransform.sizeDelta = new Vector2(462, Mathf.Max(322, transcript.preferredHeight + 12));
        Canvas.ForceUpdateCanvases();
        chatScroll.verticalNormalizedPosition = 0;
    }

    private void SendText(string words)
    {
        game.Inbox.Post(thread.Id, GameSession.Player, words, false);
        var e = game.Inbox.ToEvent(game.director.NextSequence(), thread.Id, GameSession.Player, words, mention);
        game.events.PostText(e);
        if (game.Intro) game.Intro.Sent(thread.Id, mention);
        line.text = "";
        mention = null;
        mentions.gameObject.SetActive(false);
    }
}
