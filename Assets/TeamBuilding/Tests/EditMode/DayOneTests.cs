using NUnit.Framework;
using TeamBuilding.Social;

public class DayOneTests
{
    [TestCase(" Jo ", true)]
    [TestCase("Mary Sue", true)]
    [TestCase(" ", false)]
    [TestCase("Jo!", false)]
    [TestCase("abcdefghijklmnopq", false)]
    public void Names(string name, bool expected) => Assert.AreEqual(expected, DayOneRules.ValidName(name));

    [Test]
    public void OnlySilentEvidenceIsFree()
    {
        Assert.IsTrue(DayOneRules.CanSend("", 15, true, true));
        Assert.IsFalse(DayOneRules.CanSend("", 15, false, false));
        Assert.IsFalse(DayOneRules.CanSend("Hello", 15, true, true));
        Assert.IsFalse(DayOneRules.CanSend("Hello there", 1, false, true));
        Assert.IsTrue(DayOneRules.CanSend("Hello", 1, false, false));
    }

    [Test]
    public void QueueProtectsLinesAndKeepsOrder()
    {
        var q = new PendingEvents();
        var line = new SocialEvent(1, SocialEventKind.Dialogue, "player", null, "Hi", new[]{"alex"});
        var shove = new SocialEvent(2, SocialEventKind.Shove, "player", null, "", null);
        var show = new SocialEvent(3, SocialEventKind.ShowEvidence, "player", null, "See", null, Evidence.CutRope);
        q.Enqueue(line);
        q.Enqueue(shove);
        q.Enqueue(show);
        q.Enqueue(line);
        Assert.IsTrue(q.Full);
        Assert.IsTrue(q.Enqueue(line));
        Assert.IsFalse(q.Enqueue(shove));
        Assert.AreSame(line, q.Take());
        Assert.AreSame(show, q.Take());
        Assert.IsTrue(DayOneRules.KnowsEvent(line,"alex"));
        Assert.IsTrue(DayOneRules.KnowsEvent(line,"player"));
        Assert.IsFalse(DayOneRules.KnowsEvent(line,"sam"));
    }

    [Test]
    public void EndCardUsesAuthoredThresholdsAndPrioritizesFear()
    {
        string Line(float fear, float respect) => DayOneRules.BodyLanguage(
            new RelationshipValues(0, respect, fear, 0), 70, 80, "fear", "respect", "neutral");
        Assert.AreEqual("neutral", Line(69, 79));
        Assert.AreEqual("respect", Line(69, 80));
        Assert.AreEqual("fear", Line(70, 80));
    }

    [Test]
    public void Assignments()
    {
        Assert.AreEqual(NpcBehavior.Push, DayOneRules.Assignment(Willingness.Reluctant));
        Assert.AreEqual(NpcBehavior.Push, DayOneRules.Assignment(Willingness.Help));
        Assert.AreEqual(NpcBehavior.Idle, DayOneRules.Assignment(Willingness.Refuse));
    }
}
