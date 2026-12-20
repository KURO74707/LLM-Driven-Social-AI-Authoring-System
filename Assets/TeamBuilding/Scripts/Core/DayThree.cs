using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>When the rescue ship shows up on Day 3, and whether it stops.</summary>
    public static class ShipArrival
    {
        /// <summary>Seconds into Day 3 when the ship comes into sight: early if the radio called for rescue.</summary>
        public static float ArrivesAt(bool radioCalled, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            return radioCalled ? tuning.RadioShipSeconds : tuning.DayThreeShipSeconds;
        }

        /// <summary>
        /// The ship stops for the group if the radio called it, the SOS sign was finished on Day 2, or the flare was fired
        /// while it was in sight. Otherwise it passes and comes back at dusk.
        /// </summary>
        public static bool Stops(bool radioCalled, bool signFinished, bool flareFiredInSight) =>
            radioCalled || signFinished || flareFiredInSight;

        /// <summary>The ship passed: every NPC gets Anger +ShipMissedAnger and Respect −ShipMissedRespect toward the player.</summary>
        public static void Missed(SocialGraph graph, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var d = new SocialDelta(0, -tuning.ShipMissedRespect, 0, tuning.ShipMissedAnger);
            foreach (var npc in graph.Npcs) graph.Apply(npc.Id, graph.PlayerId, d);
        }
    }

    public enum VoteReason
    {
        /// <summary>Sides with the player because they respect them.</summary>
        FollowsRespect,
        /// <summary>Sides with the player because they're afraid of them.</summary>
        FollowsFear,
        /// <summary>Votes for who they themselves suspect.</summary>
        OwnSuspicion,
        /// <summary>Won't name anyone ("it was an accident").</summary>
        Abstains
    }

    /// <summary>One NPC's vote at the boat. ForId null = abstains.</summary>
    public sealed class Ballot
    {
        public string NpcId { get; }
        public string ForId { get; }
        public VoteReason Reason { get; }

        public Ballot(string npcId, string forId, VoteReason reason)
        {
            NpcId = npcId;
            ForId = forId;
            Reason = reason;
        }
    }

    public sealed class VoteResult
    {
        /// <summary>Who the player accused (their own vote).</summary>
        public string AccusedId { get; }
        public IReadOnlyList<Ballot> Ballots { get; }
        /// <summary>Votes per candidate, the player's vote included.</summary>
        public IReadOnlyDictionary<string, int> Tally { get; }
        /// <summary>Who stays behind: most votes; a tie goes to the player's pick (the leader's casting vote) if it's tied for first.</summary>
        public string StaysBehind { get; }

        public VoteResult(string accusedId, IReadOnlyList<Ballot> ballots, IReadOnlyDictionary<string, int> tally, string staysBehind)
        {
            AccusedId = accusedId;
            Ballots = ballots;
            Tally = tally;
            StaysBehind = staysBehind;
        }
    }

    /// <summary>
    /// The vote at the boat (Emily, Dec 14): the boat fits 4 of 5, so one person stays. The player accuses someone
    /// and makes a short case. Then every NPC votes: with the player if Respect ≥ VoteFollowRespect or Fear ≥
    /// VoteFollowFear, otherwise for their own suspect. Nobody votes to leave themselves behind.
    /// </summary>
    public static class VoteRules
    {
        /// <param name="suspicion">Who an NPC suspects on their own (null = abstains). See <see cref="DayThreeContent.OwnSuspicion"/>.</param>
        public static VoteResult Cast(SocialGraph graph, string accusedId, IEnumerable<string> voterIds,
            Func<SocialGraph, string, string> suspicion, SocialTuning tuning)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (!graph.IsActor(accusedId)) throw new ArgumentException($"'{accusedId}' isn't in the group.", nameof(accusedId));
            tuning = tuning ?? new SocialTuning();
            var ballots = new List<Ballot>();
            foreach (var npc in (voterIds ?? graph.Npcs.Select(n => n.Id)).Where(graph.IsNpc).Distinct())
            {
                var v = graph.TowardPlayer(npc);
                string own = suspicion?.Invoke(graph, npc);
                if (own == npc) own = null;
                Ballot b;
                if (npc != accusedId && v.Respect >= tuning.VoteFollowRespect) b = new Ballot(npc, accusedId, VoteReason.FollowsRespect);
                else if (npc != accusedId && v.Fear >= tuning.VoteFollowFear) b = new Ballot(npc, accusedId, VoteReason.FollowsFear);
                else if (own != null) b = new Ballot(npc, own, VoteReason.OwnSuspicion);
                else b = new Ballot(npc, null, VoteReason.Abstains);
                ballots.Add(b);
            }

            var tally = new Dictionary<string, int>(StringComparer.Ordinal) { [accusedId] = 1 };
            foreach (var b in ballots.Where(b => b.ForId != null))
                tally[b.ForId] = (tally.TryGetValue(b.ForId, out var n) ? n : 0) + 1;
            int top = tally.Values.Max();
            var leaders = tally.Where(p => p.Value == top).Select(p => p.Key).ToList();
            string stays = leaders.Contains(accusedId) ? accusedId : leaders.OrderBy(id => id, StringComparer.Ordinal).First();
            return new VoteResult(accusedId, ballots, tally, stays);
        }
    }

    public enum Ending
    {
        /// <summary>The right person stays and the group respects you.</summary>
        Promoted,
        /// <summary>The right person stays, but nobody respects how you got there.</summary>
        RightCallWrongWay,
        /// <summary>Someone innocent stays behind.</summary>
        WrongPerson,
        /// <summary>The group votes to leave you behind.</summary>
        VotedOff,
        /// <summary>Afraid and furious, they push off without you.</summary>
        Mutiny,
        /// <summary>The group respects your rival more; they decide who stays, and it's you.</summary>
        HostileTakeover
    }

    public sealed class EndingResult
    {
        public Ending Ending { get; }
        public string StaysBehind { get; }
        /// <summary>Null for Mutiny and HostileTakeover: there was no real vote.</summary>
        public VoteResult Vote { get; }

        public EndingResult(Ending ending, string staysBehind, VoteResult vote)
        {
            Ending = ending;
            StaysBehind = staysBehind;
            Vote = vote;
        }
    }

    /// <summary>
    /// Picks the ending, in this order: Mutiny (group Fear and Anger too high, checked before anyone votes), Hostile
    /// takeover (the others respect the rival more than the player), then the vote: the player stays → VotedOff;
    /// the culprit stays → Promoted (average Respect of those on the boat ≥ PromotedMinRespect) or Right call, wrong way; anyone else →
    /// Wrong person.
    /// </summary>
    public static class EndingResolver
    {
        public static bool IsMutiny(SocialGraph graph, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            var npcs = graph.Npcs.Select(n => graph.TowardPlayer(n.Id)).ToList();
            return npcs.Count > 0 && npcs.Average(v => v.Fear) >= tuning.MutinyMinFear && npcs.Average(v => v.Anger) >= tuning.MutinyMinAnger;
        }

        /// <summary>The NPCs other than the rival respect the rival more than the player, on average.</summary>
        public static bool IsTakeover(SocialGraph graph, string rivalId)
        {
            if (!graph.IsNpc(rivalId)) return false;
            var others = graph.Npcs.Select(n => n.Id).Where(id => id != rivalId).ToList();
            if (others.Count == 0) return false;
            return others.Average(id => graph.Get(id, rivalId).Respect) > others.Average(id => graph.TowardPlayer(id).Respect);
        }

        /// <summary>Checked before the accusation: if either holds, the vote doesn't happen.</summary>
        public static EndingResult BeforeVote(SocialGraph graph, string rivalId, SocialTuning tuning)
        {
            if (IsMutiny(graph, tuning)) return new EndingResult(Ending.Mutiny, graph.PlayerId, null);
            if (IsTakeover(graph, rivalId)) return new EndingResult(Ending.HostileTakeover, graph.PlayerId, null);
            return null;
        }

        public static EndingResult AfterVote(SocialGraph graph, VoteResult vote, string culpritId, SocialTuning tuning)
        {
            tuning = tuning ?? new SocialTuning();
            string stays = vote.StaysBehind;
            if (stays == graph.PlayerId) return new EndingResult(Ending.VotedOff, stays, vote);
            if (stays != culpritId) return new EndingResult(Ending.WrongPerson, stays, vote);
            // The group on the boat: everyone but the one left behind.
            var aboard = graph.Npcs.Select(n => n.Id).Where(id => id != stays).ToList();
            float respect = aboard.Count == 0 ? 0 : aboard.Average(id => graph.TowardPlayer(id).Respect);
            return new EndingResult(respect >= tuning.PromotedMinRespect ? Ending.Promoted : Ending.RightCallWrongWay, stays, vote);
        }
    }
}
