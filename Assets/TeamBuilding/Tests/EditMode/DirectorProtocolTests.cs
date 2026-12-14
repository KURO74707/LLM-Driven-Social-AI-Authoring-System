using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace TeamBuilding.Social.Tests
{
    public sealed class DirectorProtocolTests
    {
        private static readonly SocialTuning Tuning = new SocialTuning();

        private static SocialGraph NewGraph() => new SocialGraph(TeamBuildingCast.PlayerId, TeamBuildingCast.CoreCast());

        private static SocialEvent Taunt() => new SocialEvent(7, SocialEventKind.Dialogue, "player", "morgan",
            "Morgan, you were closest during the trust fall. Just saying.", new[] { "morgan", "sam", "alex" });

        private const string ValidResponse = @"{
            ""updates"": [
              {""npc_id"":""morgan"",""toward_actor"":{""trust"":-2,""respect"":-1,""fear"":0,""anger"":8},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Say that again, I dare you."",""hot_button"":""should_have_caught"",""hot_button_quote"":""you were closest during the trust fall""},
              {""npc_id"":""sam"",""toward_actor"":{""trust"":0,""respect"":0,""fear"":2,""anger"":0},""toward_target"":{""trust"":-3,""respect"":0,""fear"":0,""anger"":0},""thought"":""See? Even the boss thinks so."",""hot_button"":""none"",""hot_button_quote"":""""},
              {""npc_id"":""alex"",""toward_actor"":{""trust"":0,""respect"":1,""fear"":0,""anger"":0},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Popcorn time."",""hot_button"":""none"",""hot_button_quote"":""""}
            ],
            ""responders"": [""sam"", ""alex""]
        }";

        [Test]
        public void PayloadListsOnlyWitnessesAndTheirHotButtons()
        {
            var graph = NewGraph();
            var payload = JObject.Parse(DirectorProtocol.BuildPayload(graph, Taunt(), null));
            var ids = payload["witnesses"].Select(w => (string)w["npc_id"]).ToArray();
            Assert.That(ids, Is.EquivalentTo(new[] { "morgan", "sam", "alex" }));
            Assert.That(payload["witnesses"].First(w => (string)w["npc_id"] == "morgan")["is_target"].Value<bool>(), Is.True);
            Assert.That(payload.ToString(), Does.Not.Contain("I cut the rope"), "The Director never sees the truth.");
        }

        [Test]
        public void SchemaIsSizedToTheWitnesses()
        {
            var format = DirectorProtocol.ResponseFormat(NewGraph(), Taunt(), Tuning);
            var updates = format["json_schema"]["schema"]["properties"]["updates"];
            Assert.That(updates["minItems"].Value<int>(), Is.EqualTo(3));
            Assert.That(updates["items"]["properties"]["hot_button"]["enum"].Select(t => (string)t), Does.Contain("should_have_caught"));
            Assert.That(updates["items"]["properties"]["hot_button"]["enum"].Select(t => (string)t), Does.Not.Contain("liability"), "Priya did not witness it.");
        }

        [Test]
        public void ParsesAndPutsTheAddressedNpcFirst()
        {
            var graph = NewGraph();
            Assert.That(DirectorProtocol.TryParse(ValidResponse, graph, Taunt(), Tuning, out var result, out var error), Is.True, error);
            Assert.That(result.Responders, Is.EqualTo(new[] { "morgan", "sam" }));
            Assert.That(result.Updates.Single(u => u.NpcId == "morgan").HotButton, Is.EqualTo("should_have_caught"));
            Assert.That(result.Updates.Single(u => u.NpcId == "sam").HotButton, Is.Null);
        }

        [Test]
        public void RejectsMissingWitnessesAndForeignHotButtons()
        {
            var graph = NewGraph();
            string missing = ValidResponse.Replace(@"{""npc_id"":""alex"",""toward_actor"":{""trust"":0,""respect"":1,""fear"":0,""anger"":0},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Popcorn time."",""hot_button"":""none"",""hot_button_quote"":""""}", "")
                .Replace(@"""hot_button_quote"":""""},
              ]", @"""hot_button_quote"":""""}
              ]");
            Assert.That(DirectorProtocol.TryParse(missing, graph, Taunt(), Tuning, out _, out _), Is.False);

            string foreign = ValidResponse.Replace(@"""hot_button"":""should_have_caught""", @"""hot_button"":""counting_snacks""");
            Assert.That(DirectorProtocol.TryParse(foreign, graph, Taunt(), Tuning, out _, out var error), Is.False);
            Assert.That(error, Does.Contain("counting_snacks"));

            Assert.That(DirectorProtocol.TryParse("not json", graph, Taunt(), Tuning, out _, out _), Is.False);
        }

        [Test]
        public void NeutralQuestionsCannotTriggerHotButtons()
        {
            var graph = NewGraph();
            var question = new SocialEvent(2, SocialEventKind.Dialogue, "player", null, "what are you doing", new[] { "morgan", "sam" });
            string json = @"{""updates"":[
              {""npc_id"":""morgan"",""toward_actor"":{""trust"":0,""respect"":0,""fear"":0,""anger"":1},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Checking up on me?"",""hot_button"":""corrected_publicly"",""hot_button_quote"":""what are you doing""},
              {""npc_id"":""sam"",""toward_actor"":{""trust"":0,""respect"":0,""fear"":1,""anger"":4},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Am I in trouble?"",""hot_button"":""ignored"",""hot_button_quote"":""you ignored me""}],
              ""responders"":[""morgan""]}";
            Assert.That(DirectorProtocol.TryParse(json, graph, question, Tuning, out var result, out var error), Is.True, error);
            var morgan = result.Updates.Single(u => u.NpcId == "morgan");
            var sam = result.Updates.Single(u => u.NpcId == "sam");
            Assert.That(morgan.HotButton, Is.Null, "Too little anger for a hot button.");
            Assert.That(morgan.RejectedHotButton, Is.EqualTo("corrected_publicly"));
            Assert.That(sam.HotButton, Is.Null, "The quote isn't in the event.");
            Assert.That(sam.Reason, Is.EqualTo("Am I in trouble?"));
        }

        [Test]
        public void VerifiedQuotesIgnoreCaseAndPunctuation()
        {
            var e = Taunt();
            Assert.That(DirectorProtocol.IsVerifiedHotButton(e, "You were CLOSEST during the trust fall!", new SocialDelta(0, 0, 0, 5), Tuning), Is.True);
            Assert.That(DirectorProtocol.IsVerifiedHotButton(e, "closest during the trust", new SocialDelta(0, 0, 0, 5), Tuning), Is.True);
            Assert.That(DirectorProtocol.IsVerifiedHotButton(e, "lose", new SocialDelta(0, 0, 0, 5), Tuning), Is.False, "Partial words don't count.");
            Assert.That(DirectorProtocol.IsVerifiedHotButton(e, "", new SocialDelta(0, 0, 0, 5), Tuning), Is.False);
        }

        [Test]
        public void ClampsOutOfRangeDeltas()
        {
            var graph = NewGraph();
            string wild = ValidResponse.Replace(@"""anger"":8", @"""anger"":999");
            Assert.That(DirectorProtocol.TryParse(wild, graph, Taunt(), Tuning, out var result, out _), Is.True);
            Assert.That(result.Updates.Single(u => u.NpcId == "morgan").TowardActor.Anger, Is.EqualTo(Tuning.DirectorDeltaRange));
        }

        [Test]
        public void ApplyScalesByTraitsAndUpdatesBothRelationships()
        {
            var graph = NewGraph();
            DirectorProtocol.TryParse(ValidResponse, graph, Taunt(), Tuning, out var result, out _);
            var beforeMorgan = graph.TowardPlayer("morgan");
            var beforeSamOnMorgan = graph.Get("sam", "morgan");

            var changes = DirectorProtocol.Apply(graph, Taunt(), result, Tuning);

            // Morgan: pride 5 in public doubles anger; agreeableness 2 adds 15%: 8 * 2.5 * 1.15 * 2 = 46, capped at 30.
            Assert.That(graph.TowardPlayer("morgan").Anger - beforeMorgan.Anger, Is.EqualTo(30).Within(0.01f));
            Assert.That(graph.Get("sam", "morgan").Trust, Is.EqualTo(beforeSamOnMorgan.Trust - 7.5f).Within(0.01f));
            Assert.That(changes.Any(c => c.ObserverId == "sam" && c.SubjectId == "morgan"), Is.True);
        }

        [Test]
        public void ShowingEvidenceIsRemembered()
        {
            var graph = NewGraph();
            var show = new SocialEvent(3, SocialEventKind.ShowEvidence, "player", "alex", "Recognize this?", new[] { "alex" }, Evidence.GregsPhone);
            string json = @"{""updates"":[{""npc_id"":""alex"",""toward_actor"":{""trust"":0,""respect"":0,""fear"":3,""anger"":2},""toward_target"":{""trust"":0,""respect"":0,""fear"":0,""anger"":0},""thought"":""Where did they find that?"",""hot_button"":""none"",""hot_button_quote"":""""}],""responders"":[]}";
            Assert.That(DirectorProtocol.TryParse(json, graph, show, Tuning, out var result, out var error), Is.True, error);
            DirectorProtocol.Apply(graph, show, result, Tuning);
            Assert.That(graph.ShownEvidence("alex"), Does.Contain(Evidence.GregsPhone));
            Assert.That(result.Responders, Is.EqualTo(new[] { "alex" }));
        }
    }
}
