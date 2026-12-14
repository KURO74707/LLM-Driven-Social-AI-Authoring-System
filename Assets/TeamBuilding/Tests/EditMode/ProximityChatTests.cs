using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class ProximityChatTests
    {
        private static readonly SocialTuning Tuning = new SocialTuning();
        private const float Wide = 16f / 9f;

        // On screen, in front, clear line of sight.
        private static Listener At(string id, float x, float distance, float y = 0.5f, bool sight = true, float depth = 3) =>
            new Listener(id, x, y, depth, distance, sight);

        [Test]
        public void SpeechIsClearThenMuffledThenGone()
        {
            Assert.That(ProximityChat.Hears(Tuning.HearingRadius, Tuning), Is.EqualTo(Audibility.Clear));
            Assert.That(ProximityChat.Hears(Tuning.HearingRadius + 1, Tuning), Is.EqualTo(Audibility.Muffled));
            Assert.That(ProximityChat.Hears(Tuning.MuffledRadius + 0.1f, Tuning), Is.EqualTo(Audibility.None));
            Assert.That(ProximityChat.Hears(-1, Tuning), Is.EqualTo(Audibility.None));
        }

        [Test]
        public void MuffledLinesKeepEveryThirdWord()
        {
            Assert.That(ProximityChat.Muffle("You promised the audit would wait until Monday, Greg."),
                Is.EqualTo("You … audit … until …"));
            Assert.That(ProximityChat.Muffle("Fine."), Is.EqualTo("Fine …"));
            Assert.That(ProximityChat.Muffle(""), Is.EqualTo("…"));
        }

        [Test]
        public void YouTalkToWhoeverYouAreLookingAt()
        {
            var people = new[] { At("morgan", 0.52f, 3), At("sam", 0.8f, 2) };
            Assert.That(ProximityChat.Addressee(people, Wide, Tuning), Is.EqualTo("morgan"));
        }

        [Test]
        public void LookingAtNobodyTalksToEveryoneNearby()
        {
            var people = new[] { At("morgan", 0.15f, 3), At("sam", 0.85f, 2) };
            Assert.That(ProximityChat.Addressee(people, Wide, Tuning), Is.Null);
            Assert.That(ProximityChat.VisibleListeners(people, Wide, Tuning), Is.EquivalentTo(new[] { "morgan", "sam" }));
        }

        [Test]
        public void HiddenOrDistantPeopleAreNeverNamed()
        {
            var people = new[]
            {
                At("alex", 0.5f, 3, depth: -3),          // behind the player
                At("priya", 0.5f, 3, sight: false),      // behind a rock in the middle of the screen
                At("sam", 0.5f, Tuning.HearingRadius + 2) // visible but too far to hear clearly
            };
            Assert.That(ProximityChat.VisibleListeners(people, Wide, Tuning), Is.Empty);
            Assert.That(ProximityChat.Addressee(people, Wide, Tuning), Is.Null);
        }

        [Test]
        public void TabCyclesEveryoneThenEachVisibleListener()
        {
            var visible = new[] { "morgan", "sam" };
            Assert.That(ProximityChat.NextAddressee(visible, null), Is.EqualTo("morgan"));
            Assert.That(ProximityChat.NextAddressee(visible, "morgan"), Is.EqualTo("sam"));
            Assert.That(ProximityChat.NextAddressee(visible, "sam"), Is.Null);
            Assert.That(ProximityChat.NextAddressee(visible, "alex"), Is.EqualTo("morgan"), "Someone who walked off screen resets the cycle.");
            Assert.That(ProximityChat.NextAddressee(new string[0], null), Is.Null);
        }

        [Test]
        public void LogOnlyKeepsWhatThePlayerHeard()
        {
            var log = new ProximityChatLog(Tuning);
            Assert.That(log.Heard("morgan", "player", "Bold choice, Greg.", 3, 0).Kind, Is.EqualTo(ChatLineKind.Spoken));
            var muffled = log.Heard("alex", "greg", "You promised the audit would wait.", Tuning.HearingRadius + 2, 1);
            Assert.That(muffled.Kind, Is.EqualTo(ChatLineKind.Muffled));
            Assert.That(muffled.Text, Does.Not.Contain("promised"));
            Assert.That(log.Heard("sam", null, "Is anyone listening?", Tuning.MuffledRadius + 5, 2), Is.Null);
            Assert.That(log.Lines.Count, Is.EqualTo(2));
        }

        [Test]
        public void ClosedBoxFadesOldLinesAndShowsOnlyTheNewest()
        {
            var log = new ProximityChatLog(Tuning);
            for (int i = 0; i < Tuning.ChatVisibleLines + 2; i++) log.Add(ChatLineKind.Player, "player", null, "line " + i, i);
            float now = Tuning.ChatVisibleLines + 1;
            var recent = log.Recent(now);
            Assert.That(recent.Count, Is.EqualTo(Tuning.ChatVisibleLines));
            Assert.That(recent.Last().Text, Is.EqualTo("line " + (Tuning.ChatVisibleLines + 1)));

            var first = log.Lines[0];
            Assert.That(log.Alpha(first, Tuning.ChatLineSeconds), Is.EqualTo(1));
            Assert.That(log.Alpha(first, Tuning.ChatLineSeconds + Tuning.ChatFadeSeconds / 2), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(log.Recent(100), Is.Empty, "Everything fades when nobody talks.");
            Assert.That(log.Lines.Count, Is.EqualTo(Tuning.ChatVisibleLines + 2), "The open box still has the history.");
        }

        [Test]
        public void HistoryIsCapped()
        {
            var tuning = new SocialTuning { ChatHistoryLines = 3 };
            var log = new ProximityChatLog(tuning);
            for (int i = 0; i < 5; i++) log.Add(ChatLineKind.System, null, null, i.ToString(), i);
            Assert.That(log.Lines.Select(l => l.Text), Is.EqualTo(new[] { "2", "3", "4" }));
        }
    }
}
