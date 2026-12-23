using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace TeamBuilding.Social.Sandbox
{
    /// <summary>How the player reached the NPC.</summary>
    public enum Channel { Aloud, Whisper, Text }

    /// <summary>What an NPC decides to do next. Code picks it from the NPC's mind; the LLM never does.</summary>
    public enum IntentKind { Routine, Help, Argue, Shove, Sabotage }

    public readonly struct Intent
    {
        public readonly IntentKind Kind;
        public readonly string Target;
        public Intent(IntentKind kind, string target = null) { Kind = kind; Target = target; }
        public override string ToString() => Target == null ? Kind.ToString() : $"{Kind} {Target}";
    }

    /// <summary>The model's scored reply to the player. Code clamps and applies it.</summary>
    public sealed class NpcVerdict
    {
        public string Reply = "";
        public float TrustChange, AngerChange, HelpChange;
        public string AngerAt = "none";
        public bool AdmitsSecret, GivesNumber;

        public static NpcVerdict Parse(string json)
        {
            var o = JObject.Parse(SandboxText.ExtractJson(json));
            return new NpcVerdict
            {
                Reply = (string)o["reply"] ?? "",
                TrustChange = (float?)o["trust_change"] ?? 0,
                AngerChange = (float?)o["anger_change"] ?? 0,
                HelpChange = (float?)o["help_change"] ?? 0,
                AngerAt = ((string)o["anger_at"] ?? "none").Trim().ToLowerInvariant(),
                AdmitsSecret = (bool?)o["admits_secret"] ?? false,
                GivesNumber = (bool?)o["gives_number"] ?? false,
            };
        }
    }

    /// <summary>The model's two-line exchange between two NPCs.</summary>
    public sealed class AmbientVerdict
    {
        public string LineA = "", LineB = "";
        public float AngerAToB, AngerBToA;
        public bool Whisper;

        public static AmbientVerdict Parse(string json)
        {
            var o = JObject.Parse(SandboxText.ExtractJson(json));
            return new AmbientVerdict
            {
                LineA = (string)o["line_a"] ?? "",
                LineB = (string)o["line_b"] ?? "",
                AngerAToB = (float?)o["a_anger_change"] ?? 0,
                AngerBToA = (float?)o["b_anger_change"] ?? 0,
                Whisper = (bool?)o["whisper"] ?? false,
            };
        }
    }

    /// <summary>What applying a verdict changed, for Runtime to show.</summary>
    public sealed class TurnOutcome
    {
        public readonly List<string> Revealed = new();
        public bool GaveNumber;
        public string Reply = "";
    }

    public static class SandboxText
    {
        /// <summary>
        /// True if <paramref name="line"/> repeats one of <paramref name="recent"/>: same words after trimming
        /// "(offline)", punctuation and case, or most of its words already in one recent line (Dec 23, Emily:
        /// an NPC must not repeat a sentence within its last 4 replies).
        /// </summary>
        public static bool IsRepeat(string line, IEnumerable<string> recent, float overlap = .55f)
        {
            var a = Words(line);
            if (a.Count == 0 || recent == null) return false;
            foreach (var r in recent)
            {
                var b = Words(r);
                if (b.Count == 0) continue;
                if (a.SequenceEqual(b)) return true;
                // Compare content words only, so "the", "it", "and" don't hide (or fake) a reworded repeat.
                var sa = new HashSet<string>(a.Where(w => !Filler.Contains(w)));
                var sb = new HashSet<string>(b.Where(w => !Filler.Contains(w)));
                if (sa.Count == 0 || sb.Count == 0) continue;
                int shared = sa.Count(sb.Contains);
                if (shared >= 3 && shared >= overlap * Math.Min(sa.Count, sb.Count)) return true;
            }
            return false;
        }

        private static readonly HashSet<string> Filler = new()
        {
            "a", "an", "the", "and", "or", "but", "so", "to", "of", "in", "on", "at", "for", "with", "it", "it's", "is",
            "was", "be", "i", "i'm", "you", "your", "me", "my", "we", "he", "she", "they", "that", "this", "just", "if", "as",
        };

        private static List<string> Words(string text)
        {
            text = (text ?? "").Replace("(offline)", "").ToLowerInvariant();
            var chars = text.Select(c => char.IsLetterOrDigit(c) || c == '\'' ? c : ' ').ToArray();
            return new string(chars).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        /// <summary>The first {...} block, so a stray sentence around the JSON doesn't break parsing.</summary>
        public static string ExtractJson(string text)
        {
            text ??= "";
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            return a >= 0 && b > a ? text.Substring(a, b - a + 1) : "{}";
        }

        /// <summary>Trim to the character budget (about two lines) on a word boundary.</summary>
        public static string Clip(string text, int maxChars)
        {
            text = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim().Trim('"');
            while (text.Contains("  ")) text = text.Replace("  ", " ");
            if (text.Length <= maxChars) return text;
            int cut = text.LastIndexOf(' ', Math.Max(0, maxChars - 1));
            return (cut > maxChars / 2 ? text.Substring(0, cut) : text.Substring(0, maxChars)).TrimEnd(',', ';', ' ') + "…";
        }
    }

    /// <summary>All consequences of the sandbox. Code decides; the LLM only scores and phrases.</summary>
    public static class SandboxRules
    {
        public static float Clamp100(float v) => Math.Max(0f, Math.Min(100f, v));

        /// <summary>Whether code lets <paramref name="secret"/>'s owner admit it right now.</summary>
        public static bool CanShare(SecretDef secret, SandboxState s)
        {
            if (secret == null || s.FoundSecrets.Contains(secret.Id)) return secret != null;
            if (secret.RequiresSecret != null && !s.FoundSecrets.Contains(secret.RequiresSecret)) return false;
            var mind = s.Mind(secret.Owner);
            if (mind == null) return false;
            if (mind.Trust >= secret.TrustToShare) return true;
            return secret.LeverageClues.Length > 0 && secret.LeverageClues.All(s.FoundClues.Contains) && mind.Trust >= secret.LeverageTrust;
        }

        public static IEnumerable<SecretDef> Shareable(string npcId, SandboxState s) => MotelCast.SecretsOf(npcId).Where(x => CanShare(x, s));
        public static IEnumerable<SecretDef> Hidden(string npcId, SandboxState s) => MotelCast.SecretsOf(npcId).Where(x => !CanShare(x, s));

        /// <summary>Apply the model's verdict to <paramref name="npcId"/> after the player spoke to them.</summary>
        public static TurnOutcome ApplyPlayerTurn(SandboxState s, string npcId, NpcVerdict v, Channel channel)
        {
            var t = s.Tuning;
            var mind = s.Mind(npcId);
            var outcome = new TurnOutcome { Reply = SandboxText.Clip(v.Reply, t.MaxLineChars) };
            if (mind == null) return outcome;
            float Scale(float d) => Math.Max(-t.MaxDeltaPerTurn, Math.Min(t.MaxDeltaPerTurn, d * 1.5f));

            mind.Trust = Clamp100(mind.Trust + Scale(v.TrustChange));
            mind.Will = Clamp100(mind.Will + Scale(v.HelpChange));
            // A tired helper goes back on a friendly ask (Dec 23 playtest: the model kept scoring it down).
            if (mind.Tired && v.HelpChange > 0 && v.TrustChange >= 0 && v.AngerChange <= 0)
            {
                mind.Tired = false;
                mind.Will = Math.Max(mind.Will, t.HelpThreshold + 5);
            }
            string at = NormaliseTarget(v.AngerAt, npcId);
            if (at != null) mind.AngerAt[at] = Clamp100(mind.Anger(at) + Scale(v.AngerChange));
            else if (v.AngerChange < 0) // calming down in general
                foreach (var k in mind.AngerAt.Keys.ToList()) mind.AngerAt[k] = Clamp100(mind.AngerAt[k] + Scale(v.AngerChange) * .5f);

            // Secrets: only ones code allows, and only if the model says the reply admitted one.
            if (v.AdmitsSecret)
                foreach (var secret in Shareable(npcId, s).Where(x => !s.FoundSecrets.Contains(x.Id)).Take(1))
                    if (Reveal(s, secret.Id)) outcome.Revealed.Add(secret.Id);

            if (!mind.PlayerHasNumber && channel != Channel.Text && WillGiveNumber(s, npcId, v.GivesNumber))
            {
                mind.PlayerHasNumber = true;
                outcome.GaveNumber = true;
                s.Log($"{MotelCast.NameOf(npcId)} gave you their number");
            }
            return outcome;
        }

        public static bool WillGiveNumber(SandboxState s, string npcId, bool modelOffers)
        {
            var c = MotelCast.Get(npcId);
            var mind = s.Mind(npcId);
            if (c == null || mind == null || mind.PlayerHasNumber) return false;
            switch (c.Number)
            {
                case NumberRule.KnownAtStart: return true;
                case NumberRule.Trust: return mind.Trust >= c.NumberTrust;
                case NumberRule.Trade: return mind.Trust >= c.NumberTrust || (modelOffers && s.FoundSecrets.Contains("rook_fight"));
                default: return false; // Pickup: only the card
            }
        }

        /// <summary>Mark a secret found. Returns false if it already was.</summary>
        public static bool Reveal(SandboxState s, string secretId)
        {
            if (!s.FoundSecrets.Add(secretId)) return false;
            s.Log($"Found: {MotelCast.Secret(secretId)?.Title ?? secretId}");
            return true;
        }

        public static bool FindClue(SandboxState s, string clueId)
        {
            var clue = MotelCast.Clue(clueId);
            if (clue == null || !s.FoundClues.Add(clueId)) return false;
            s.Log($"Clue: {clue.Title}");
            if (clue.GivesNumberOf != null && s.Mind(clue.GivesNumberOf) is { } m && !m.PlayerHasNumber)
            {
                m.PlayerHasNumber = true;
                s.Log($"You have {MotelCast.NameOf(clue.GivesNumberOf)}'s number");
            }
            return true;
        }

        /// <summary>Two NPCs talked: apply the anger changes from their exchange.</summary>
        public static void ApplyAmbient(SandboxState s, string a, string b, AmbientVerdict v)
        {
            float Scale(float d) => Math.Max(-s.Tuning.MaxDeltaPerTurn, Math.Min(s.Tuning.MaxDeltaPerTurn, d * 1.5f));
            if (s.Mind(a) is { } ma) ma.AngerAt[b] = Clamp100(ma.Anger(b) + Scale(v.AngerAToB));
            if (s.Mind(b) is { } mb) mb.AngerAt[a] = Clamp100(mb.Anger(a) + Scale(v.AngerBToA));
        }

        /// <summary>Someone got shoved: the victim gets angry, everyone who saw it gets a little angry at the shover.</summary>
        public static void ApplyShove(SandboxState s, string shover, string victim, IEnumerable<string> witnesses)
        {
            if (s.Mind(victim) is { } mv) mv.AngerAt[shover] = Clamp100(mv.Anger(shover) + 25);
            if (s.Mind(shover) is { } ms) { ms.AngerAt[victim] = Clamp100(ms.Anger(victim) - 30); ms.LastShoveTime = s.Now; }
            foreach (var w in witnesses ?? Enumerable.Empty<string>())
                if (w != shover && w != victim && s.Mind(w) is { } mw) mw.AngerAt[shover] = Clamp100(mw.Anger(shover) + 8);
            s.Log($"{Cap(MotelCast.NameOf(shover))} shoved {MotelCast.NameOf(victim)}");
        }

        /// <summary>A saboteur hit the crate. Returns true when this hit split it open.</summary>
        public static bool DamageCrate(SandboxState s, string saboteur)
        {
            if (s.CrateOpen || s.CrateInPit) return false;
            s.CrateDamage++;
            s.Log($"{Cap(MotelCast.NameOf(saboteur))} kicked the crate");
            if (s.CrateDamage < s.Tuning.CrateDamageToOpen) return false;
            OpenCrate(s);
            return true;
        }

        public static void OpenCrate(SandboxState s)
        {
            if (s.CrateOpen) return;
            s.CrateOpen = true;
            s.Log("The crate split open. Otto is inside.");
            Reveal(s, MotelCast.OttoInCrate);
            // Everyone stops helping; Rook is the one they look at.
            foreach (var m in s.Minds.Values)
            {
                m.Will = m.Id == MotelCast.Bram ? 0 : Math.Min(m.Will, 10);
                if (m.Id != MotelCast.Rook) m.AngerAt[MotelCast.Rook] = Clamp100(m.Anger(MotelCast.Rook) + 35);
                m.Remember("The crate split open and Otto's body is inside.", s.Tuning.MemoryLines);
            }
        }

        /// <summary>Pick what an NPC does next from how they feel.</summary>
        public static Intent Decide(SandboxState s, string npcId)
        {
            var t = s.Tuning;
            var m = s.Mind(npcId);
            if (m == null) return new Intent(IntentKind.Routine);
            if (s.CrateOpen || s.Poured) return Fight(s, m) ?? new Intent(IntentKind.Routine);

            if (npcId != MotelCast.Bram && !s.CrateInPit && m.Anger(MotelCast.Bram) >= t.SabotageAnger)
                return new Intent(IntentKind.Sabotage, MotelCast.Bram);
            var fight = Fight(s, m);
            if (fight != null) return fight.Value;

            bool wantsHelp = npcId == MotelCast.Bram ? m.Will > 20 : m.Will >= t.HelpThreshold;
            bool annoyed = m.Anger(MotelCast.Bram) >= t.HelpQuitAnger || (npcId != MotelCast.Bram && m.Anger(MotelCast.Player) >= t.HelpQuitAnger);
            if (wantsHelp && !annoyed && s.Now >= m.RestUntil && !s.CrateInPit) return new Intent(IntentKind.Help);
            return new Intent(IntentKind.Routine);
        }

        private static Intent? Fight(SandboxState s, NpcMind m)
        {
            var t = s.Tuning;
            string target = m.MostAngryAt;
            float anger = m.Anger(target);
            if (target == null) return null;
            if (anger >= t.ShoveAnger && s.Now - m.LastShoveTime >= t.ShoveCooldown) return new Intent(IntentKind.Shove, target);
            if (anger >= t.ArgueAnger) return new Intent(IntentKind.Argue, target);
            return null;
        }

        /// <summary>Crate speed toward the pit (negative = pushed back).</summary>
        /// <summary>
        /// Count a helper's pushing time. Returns true the moment they get tired and stop:
        /// Bram rests and comes back on his own; anyone else loses the will and has to be talked back in.
        /// </summary>
        public static bool TickHelper(SandboxState s, string npcId, bool pushing, float dt)
        {
            var m = s.Mind(npcId);
            if (m == null || !pushing) return false;
            m.PushSeconds += dt;
            if (m.PushSeconds < s.Tuning.HelperStamina) return false;
            m.PushSeconds = 0;
            if (npcId == MotelCast.Bram) m.RestUntil = s.Now + s.Tuning.BramRestSeconds;
            else
            {
                m.Will = Math.Min(m.Will, s.Tuning.TiredWill);
                m.Tired = true;
                m.Remember("You got tired of pushing that crate and stopped. You'd go back if someone asked you nicely.", s.Tuning.MemoryLines);
            }
            return true;
        }

        /// <summary>Crate speed, using the lot rule: once room 3's door is clear, two pushers only rock it.</summary>
        public static float CrateSpeed(SandboxTuning t, int pushers, int saboteurs, float pushTime, float moved)
        {
            if (t.LotNeedsThree && pushers == 2 && moved >= t.DoorClearDistance) return CrateSpeed(t, 1, saboteurs, pushTime);
            return CrateSpeed(t, pushers, saboteurs, pushTime);
        }

        public static float CrateSpeed(SandboxTuning t, int pushers, int saboteurs, float pushTime = 0f)
        {
            float v = pushers >= 3 ? t.CratePushSpeedMore
                : pushers == 2 ? (IsShoving(t, pushers, pushTime) ? t.CratePushSpeedTwo : 0f)
                // Alone, Bram shoves it a few cm and it settles back while he breathes: it never really gets anywhere.
                : pushers == 1 ? (IsShoving(t, pushers, pushTime) ? t.CratePushSpeedOne : -t.CratePushSpeedOne * t.PushBurstOne / Math.Max(.1f, t.PushCycle - t.PushBurstOne))
                : 0f;
            return v - saboteurs * t.SabotagePushBack;
        }

        /// <summary>
        /// One or two pushers shove in bursts and then stop to catch their breath, so you can see them struggle.
        /// <paramref name="pushTime"/> is seconds since this group started pushing. Three or more never pause.
        /// </summary>
        public static bool IsShoving(SandboxTuning t, int pushers, float pushTime)
        {
            if (pushers <= 0) return false;
            if (pushers >= 3) return true;
            float burst = pushers == 1 ? t.PushBurstOne : t.PushBurstTwo;
            float phase = pushTime % Math.Max(.1f, t.PushCycle);
            return phase < burst;
        }

        /// <summary>Feelings drift back toward normal over time.</summary>
        public static void Tick(SandboxState s, float dt)
        {
            s.Now += dt;
            foreach (var m in s.Minds.Values)
            {
                foreach (var k in m.AngerAt.Keys.ToList()) m.AngerAt[k] = Math.Max(0f, m.AngerAt[k] - s.Tuning.AngerDecayPerSecond * dt);
                var start = MotelCast.Get(m.Id)?.StartWill ?? 0;
                if (m.Will > start) m.Will = Math.Max(start, m.Will - s.Tuning.WillDecayPerSecond * dt);
            }
        }

        /// <summary>Choose two NPCs to talk on their own: the most tense nearby pair, or any nearby pair.</summary>
        public static (string a, string b)? PickAmbientPair(SandboxState s, IEnumerable<(string a, string b)> nearbyPairs, Random rng)
        {
            var pairs = (nearbyPairs ?? Enumerable.Empty<(string, string)>()).ToList();
            if (pairs.Count == 0) return null;
            var tense = pairs.OrderByDescending(p => s.Mind(p.a).Anger(p.b) + s.Mind(p.b).Anger(p.a)).First();
            if (s.Mind(tense.a).Anger(tense.b) + s.Mind(tense.b).Anger(tense.a) >= 30) return tense;
            return pairs[rng.Next(pairs.Count)];
        }

        private static string NormaliseTarget(string at, string self)
        {
            if (string.IsNullOrEmpty(at) || at == "none" || at == self) return null;
            if (at == "you" || at == "traveller" || at == "traveler") return MotelCast.Player;
            return at == MotelCast.Player || MotelCast.Get(at) != null ? at : null;
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
