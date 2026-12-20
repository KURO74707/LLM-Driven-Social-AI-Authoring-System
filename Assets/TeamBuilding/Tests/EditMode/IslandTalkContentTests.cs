using System;
using System.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class IslandTalkContentTests
    {
        private static int Words(string s) => (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;

        [Test]
        public void ConversationsAreValidAndUnique()
        {
            var cast = TeamBuildingCast.CoreCast().ToDictionary(n => n.Id);
            var all = IslandTalkContent.All();
            Assert.That(all.Select(c => c.Id).Distinct().Count(), Is.EqualTo(all.Count), "unique ids");
            foreach (var c in all)
            {
                Assert.That(c.SpeakerIds.Count, Is.GreaterThanOrEqualTo(2), c.Id);
                Assert.That(c.SpeakerIds.All(cast.ContainsKey), c.Id);
                Assert.That(c.Lines.Count, Is.InRange(3, 6), c.Id);
                foreach (var l in c.Lines)
                {
                    Assert.That(Words(l.Text), Is.LessThanOrEqualTo(15), l.Text);
                    if (l.CoverText != null) Assert.That(Words(l.CoverText), Is.LessThanOrEqualTo(15), l.CoverText);
                    if (l.FactId == null) continue;
                    Assert.That(cast[l.SpeakerId].Facts.Any(f => f.Id == l.FactId), $"{l.FactId} is one of {l.SpeakerId}'s facts");
                    Assert.That(l.CoverText, Is.Not.Null, $"{c.Id}: a fact line needs a cover line");
                }
            }
            Assert.That(IslandTalkContent.Conversations(1).Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(IslandTalkContent.Conversations(2).Count, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void PhoneBeatsHaveUniqueIdsAlongsideTheDayTwoBeats()
        {
            Assert.DoesNotThrow(() => new BeatScheduler(IslandTalkContent.PhoneBeats(1)));
            Assert.DoesNotThrow(() => new BeatScheduler(DayTwoContent.MorningBeats().Concat(IslandTalkContent.PhoneBeats(2))));
            var npcs = TeamBuildingCast.CoreCast().Select(n => n.Id).ToList();
            foreach (var b in IslandTalkContent.PhoneBeats(1).Concat(IslandTalkContent.PhoneBeats(2)))
            {
                if (b.Channel == BeatChannel.Notification) continue;
                Assert.That(npcs, Does.Contain(b.SpeakerId), b.Id);
                Assert.That(Words(b.Text), Is.LessThanOrEqualTo(15), b.Text);
            }
        }

        [Test]
        public void EveryNpcHasAReactionForEveryTrigger()
        {
            var reactions = IslandTalkContent.Reactions();
            foreach (ReactionTrigger t in Enum.GetValues(typeof(ReactionTrigger)))
                foreach (var npc in TeamBuildingCast.CoreCast())
                    Assert.That(reactions.All.Count(m => m.Trigger == t && m.NpcId == npc.Id), Is.EqualTo(1), $"{t} {npc.Id}");
        }

        [Test]
        public void AReactionFiresOncePerNpcPerDay()
        {
            var reactions = IslandTalkContent.Reactions();
            Assert.That(reactions.TryFire(ReactionTrigger.SuspicionRaised, "morgan", 1, out var m), Is.True);
            Assert.That(ReactiveMessages.Fill(m.Text, "Riley", "Sam"), Is.EqualTo("Cozy chats with Sam. Planning my retirement party?"));
            Assert.That(reactions.TryFire(ReactionTrigger.SuspicionRaised, "morgan", 1, out _), Is.False);
            Assert.That(reactions.TryFire(ReactionTrigger.SuspicionRaised, "sam", 1, out _), Is.True);
            Assert.That(reactions.TryFire(ReactionTrigger.SuspicionRaised, "morgan", 2, out _), Is.True);
            Assert.That(reactions.TryFire(ReactionTrigger.SuspicionRaised, "jordan", 1, out _), Is.False);
        }
    }
}
