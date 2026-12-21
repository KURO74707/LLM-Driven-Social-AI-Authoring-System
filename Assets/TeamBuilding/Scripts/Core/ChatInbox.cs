using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    public sealed class AppMessage
    {
        public string SenderId { get; }
        public string Text { get; }
        /// <summary>Scripted messages come from story beats; the rest are LLM replies or the player's own lines.</summary>
        public bool Scripted { get; }

        public AppMessage(string senderId, string text, bool scripted)
        {
            SenderId = senderId;
            Text = text ?? string.Empty;
            Scripted = scripted;
        }
    }

    /// <summary>A group chat or a DM on the company app.</summary>
    public sealed class ChatThread
    {
        private readonly List<AppMessage> messages = new List<AppMessage>();

        public string Id { get; }
        public string Title { get; }
        public IReadOnlyList<string> MemberIds { get; }
        public bool IsGroup => MemberIds.Count > 2;
        public IReadOnlyList<AppMessage> Messages => messages;
        public int Unread { get; private set; }

        public ChatThread(string id, string title, IEnumerable<string> memberIds)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A chat needs an id.", nameof(id));
            Id = id;
            Title = string.IsNullOrWhiteSpace(title) ? id : title;
            MemberIds = (memberIds ?? Enumerable.Empty<string>()).Distinct().ToList().AsReadOnly();
            if (MemberIds.Count < 2) throw new ArgumentException("A chat needs at least two members.", nameof(memberIds));
        }

        internal void Add(AppMessage message, string playerId)
        {
            messages.Add(message);
            if (message.SenderId != playerId) Unread++;
        }

        public void MarkRead() => Unread = 0;

        /// <summary>Who reads a message in this chat: every member except the sender.</summary>
        public IReadOnlyList<string> Readers(string senderId) => MemberIds.Where(id => id != senderId).ToList();
    }

    /// <summary>
    /// The company app's chats. A message is a <see cref="SocialEventKind.Text"/> event whose witnesses are the
    /// chat's members, so a DM is private wherever people are standing, and a group message is public.
    /// </summary>
    public sealed class ChatInbox
    {
        public const string GroupId = "team";
        private readonly Dictionary<string, ChatThread> threads = new Dictionary<string, ChatThread>(StringComparer.Ordinal);

        public string PlayerId { get; }
        public IEnumerable<ChatThread> Threads => threads.Values;
        public int TotalUnread => threads.Values.Sum(t => t.Unread);
        public event Action<ChatThread, AppMessage> Received;

        public ChatInbox(string playerId, IEnumerable<string> npcIds, string groupTitle = "Team Offsite 2026")
        {
            PlayerId = playerId;
            var npcs = (npcIds ?? Enumerable.Empty<string>()).Where(id => id != playerId).Distinct().ToList();
            threads[GroupId] = new ChatThread(GroupId, groupTitle, new[] { playerId }.Concat(npcs));
            foreach (var npc in npcs) threads[DmId(npc)] = new ChatThread(DmId(npc), npc, new[] { playerId, npc });
        }

        public static string DmId(string npcId) => "dm_" + npcId;

        public ChatThread Get(string threadId) =>
            threads.TryGetValue(threadId ?? string.Empty, out var t) ? t : throw new KeyNotFoundException($"Unknown chat '{threadId}'.");

        public bool TryGet(string threadId, out ChatThread thread) => threads.TryGetValue(threadId ?? string.Empty, out thread);

        /// <summary>Adds a message from anyone (scripted beat, NPC reply or the player).</summary>
        public AppMessage Post(string threadId, string senderId, string text, bool scripted)
        {
            var thread = Get(threadId);
            if (!thread.MemberIds.Contains(senderId)) throw new ArgumentException($"'{senderId}' isn't in chat '{threadId}'.");
            var message = new AppMessage(senderId, text, scripted);
            thread.Add(message, PlayerId);
            Received?.Invoke(thread, message);
            return message;
        }

        /// <summary>
        /// The social event for a message: actor = sender, witnesses = the other members. In a DM the target is the
        /// other person; in the group chat it's <paramref name="addressedId"/> (an @mention) or nobody.
        /// </summary>
        public SocialEvent ToEvent(int sequence, string threadId, string senderId, string text, string addressedId = null)
        {
            var thread = Get(threadId);
            string target = thread.IsGroup ? addressedId : thread.MemberIds.First(id => id != senderId);
            return new SocialEvent(sequence, SocialEventKind.Text, senderId, target, text, thread.Readers(senderId), threadId: threadId);
        }
    }
}
