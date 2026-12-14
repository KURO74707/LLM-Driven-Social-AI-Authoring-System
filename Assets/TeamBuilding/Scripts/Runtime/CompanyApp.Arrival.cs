using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class CompanyApp
{
    private RectTransform turnsPanel;
    private Text turnTitle, verdict, narration, muffled, reactions;
    private Button pass, next;
    private readonly Button[] choices = new Button[3];
    private float hideNarration;

    private void BuildArrival()
    {
        timer.rectTransform.sizeDelta = new Vector2(368, 84);
        timer.fontSize = 18;
        progress.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(18, -94);
        narration = Caption(566);
        muffled = Caption(478);
        turnsPanel = Panel(screen, 20, 283, 575, 350, Ink);
        reactions = Label(Panel(turnsPanel, 608, 142, 575, 208, Ink), "", 18, 10, 539, 188);
        turnTitle = Label(turnsPanel, "", 18, 8, 540, 48, 21);
        turnTitle.color = Mint;
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            choices[i] = Button(turnsPanel, "", 18, 64 + 55 * i, 539, () => game.Intro.Guess(index));
        }
        verdict = Label(turnsPanel, "", 18, 222, 540, 55);
        next = Button(turnsPanel, "Next", 18, 284, 259, () => game.Intro.NextTurn(false));
        pass = Button(turnsPanel, "Pass remaining turns", 298, 284, 259, () => game.Intro.NextTurn(true));
        turnsPanel.gameObject.SetActive(false);
    }

    private Text Caption(int y)
    {
        var bar = Panel(hud, 0, y, 676, 80, Ink);
        var t = Label(bar, "", 15, 0, 646, 80);
        t.fontStyle = FontStyle.Italic;
        bar.gameObject.SetActive(false);
        return t;
    }

    public void Narrate(string text, bool? distant = null)
    {
        var label = distant.HasValue ? muffled : narration;
        label.text = distant == true ? "(muffled)  " + text : text;
        label.color = distant == true ? new Color(1, 1, 1, .37f) : Paper;
        label.transform.parent.gameObject.SetActive(true);
        if (!distant.HasValue) hideNarration = Time.time + game.Rules.SpeechSeconds;
    }

    public void EndArgument() => muffled.transform.parent.gameObject.SetActive(false);

    public void Spoken(string id, string text) =>
        Append(NameOf(id), text, id == GameSession.Player ? Mint : game.Body(id).label.color);

    public void Tutorial(string value)
    {
        var color = timer.color;
        color.a = Mathf.MoveTowards(color.a, timer.text == value ? 1 : 0, Time.deltaTime / game.Intro.tuning.FadeSeconds);
        if (color.a == 0) timer.text = value;
        timer.color = color;
        progress.sizeDelta = new Vector2(368 * game.job.State.Progress, 8);
    }

    public void ShowTurn(string speaker, bool optional)
    {
        reactions.text = "";
        reactions.transform.parent.gameObject.SetActive(false);
        CursorMode(true);
        turnsPanel.gameObject.SetActive(!IsOpen);
        turnTitle.text = speaker + "   /   Two truths and a lie";
        verdict.text = "";
        next.gameObject.SetActive(false);
        pass.gameObject.SetActive(optional);
        foreach (var button in choices)
        {
            button.interactable = false;
            button.gameObject.SetActive(false);
        }
    }

    public void Statement(int i, string text)
    {
        choices[i].gameObject.SetActive(true);
        choices[i].GetComponentInChildren<Text>().text = $"{i + 1}   /   {text}";
    }

    public void EnableGuesses()
    {
        verdict.text = "Which is the lie?   1 / 2 / 3";
        foreach (var button in choices) button.interactable = true;
    }

    public void WaitForReply()
    {
        verdict.text = "Waiting for a reply...";
        pass.gameObject.SetActive(false);
        foreach (var button in choices) button.interactable = false;
    }

    public void ShowResult(bool right, bool last)
    {
        verdict.text = right ? DayZeroContent.RightGuess : DayZeroContent.WrongGuess;
        next.gameObject.SetActive(true);
        next.GetComponentInChildren<Text>().text = last ? "Finish" : "Next";
    }

    private void DinnerReply(NpcReply reply)
    {
        reactions.transform.parent.gameObject.SetActive(true);
        if (reactions.text.Length > 0) reactions.text += "\n\n";
        reactions.text += reply.DisplayName + "   /   " + reply.Response.dialogue;
    }

    public void HideTurns()
    {
        turnsPanel.gameObject.SetActive(false);
        CursorMode(IsOpen);
    }

    private void UpdateArrival()
    {
        if (Time.time > hideNarration) narration.transform.parent.gameObject.SetActive(false);
        var keyboard = Keyboard.current;
        if (!game.Intro.Choosing || IsOpen || keyboard == null) return;
        if (keyboard.digit1Key.wasPressedThisFrame) game.Intro.Guess(0);
        if (keyboard.digit2Key.wasPressedThisFrame) game.Intro.Guess(1);
        if (keyboard.digit3Key.wasPressedThisFrame) game.Intro.Guess(2);
    }

    public void EndArrival(string notes)
    {
        CursorMode(true);
        screen.gameObject.SetActive(false);
        var black = Panel(screen.parent, 0, 0, 0, 0, Color.black);
        black.anchorMin = Vector2.zero;
        black.anchorMax = Vector2.one;
        var summary = Box(black, "Summary", 0, 0, 640, 440);
        summary.anchorMin = summary.anchorMax = summary.pivot = Vector2.one * .5f;
        var title = Label(summary, DayZeroContent.EndTitle, 0, 0, 640, 96, 54);
        title.color = Mint;
        Label(summary, notes, 0, 120, 640, 220, 24);
        Button(summary, "Continue to Day 1", 0, 380, 340, game.Intro.Continue);
    }
}
