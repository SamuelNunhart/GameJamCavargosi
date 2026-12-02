using UnityEngine;
using UnityEngine.SceneManagement;
using Result = FatherSinkRepair.RepairResult;

internal sealed class FatherDinnerPuzzle
{
    private enum Step { Wait, SoupLow, SoupHigh, SoupOff, ToastOn, ToastOff, Serve }
    private static readonly string[] Steps = { "Wait", "Soup low", "Soup high", "Soup off", "Toast on", "Toast off", "Serve" };
    private static readonly Step[] LeftoverSteps = { Step.Wait, Step.SoupLow, Step.Serve };
    private readonly FatherStationPanel panel;
    private readonly System.Action<int, bool> showKnobs;
    private readonly Step[] plan = new Step[5];
    private int beers;
    private int selection;
    private bool leftovers;
    private Result tested;

    internal FatherDinnerPuzzle(Scene scene, System.Action<int, bool> showKnobs)
    {
        this.showKnobs = showKnobs;
        panel = new FatherStationPanel(scene, "Plan the burners",
            "Each step advances both burners. Soup takes 3 low steps and toast takes 1. Serve before either cooks any further.",
            "W/S Step  ·  A/D Set  ·  Space Test  ·  E Serve  ·  Q Quit", plan.Length);
    }

    internal void Open(int beerCount)
    {
        beers = beerCount;
        leftovers = false;
        selection = 0;
        ResetPlan();
        panel.Show();
    }

    internal Result HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.Space)) Test();
        else if (Input.GetKeyDown(KeyCode.E)) return tested;
        else if (Input.GetKeyDown(KeyCode.F) && beers >= 3)
        {
            leftovers = !leftovers;
            selection = 0;
            ResetPlan();
        }
        else if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            Select(-1);
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            Select(1);
        else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            Adjust(-1);
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            Adjust(1);
        return Result.Unfinished;
    }

    private int ActiveSteps => leftovers ? 3 : plan.Length;

    private void Select(int direction)
    {
        selection = (selection + direction + ActiveSteps) % ActiveSteps;
        Refresh();
    }

    private void Adjust(int direction)
    {
        if (leftovers)
        {
            int index = System.Array.IndexOf(LeftoverSteps, plan[selection]);
            plan[selection] = LeftoverSteps[(index + direction + LeftoverSteps.Length) % LeftoverSteps.Length];
        }
        else
            plan[selection] = (Step)(((int)plan[selection] + direction + Steps.Length) % Steps.Length);

        tested = Result.Unfinished;
        ShowPlanTip();
        Refresh();
    }

    private void ResetPlan()
    {
        showKnobs(0, false);
        System.Array.Clear(plan, 0, plan.Length);
        plan[ActiveSteps - 1] = Step.Serve;
        tested = Result.Unfinished;
        ShowPlanTip();
        Refresh();
    }

    private void ShowPlanTip()
    {
        panel.SetFeedback(leftovers ? "Leftovers need one low step, then Serve. F Return to recipe."
            : beers >= 3 ? "Space tests the plan. F Use leftovers for a shorter plan."
            : "Set the steps, then test the plan.");
    }

    private Result Evaluate(out string message, out int heat, out bool toastOn)
    {
        int soup = 0;
        int toast = 0;
        heat = 0;
        toastOn = false;
        bool scorched = false;
        for (int i = 0; i < ActiveSteps; i++)
        {
            switch (plan[i])
            {
                case Step.SoupLow: heat = 1; break;
                case Step.SoupHigh: heat = 3; break;
                case Step.SoupOff: heat = 0; break;
                case Step.ToastOn: toastOn = true; break;
                case Step.ToastOff: toastOn = false; break;
                case Step.Serve:
                    if (leftovers)
                    {
                        message = soup == 1 ? "Leftovers are warm." : "Leftovers need exactly one low step.";
                        return soup == 1 ? Result.DinnerLeftovers : Result.Unfinished;
                    }
                    if (soup < 3)
                    {
                        message = "The soup needs more heat before serving.";
                        return Result.Unfinished;
                    }
                    if (scorched)
                    {
                        message = "The soup scorched. Use low heat or take it off earlier.";
                        return beers >= 2 ? Result.DinnerScorched : Result.Unfinished;
                    }
                    if (toast != 1)
                    {
                        message = toast == 0 ? "Soup is ready. There is no toast." : "Soup is ready. The toast burned.";
                        return beers >= 1 ? Result.DinnerMissingSide : Result.Unfinished;
                    }
                    message = "Soup and toast are ready together.";
                    return Result.Fixed;
            }

            soup += heat;
            if (toastOn) toast++;
            scorched |= heat == 3 || soup > 3;
        }
        message = "The plan needs a Serve step.";
        return Result.Unfinished;
    }

    private void Test()
    {
        tested = Evaluate(out string message, out int heat, out bool toastOn);
        showKnobs(heat, toastOn);
        panel.SetFeedback(tested == Result.Unfinished ? message : message + "\nE Put dinner on the table");
    }

    private void Refresh()
    {
        for (int i = 0; i < plan.Length; i++)
        {
            string label = Steps[(int)plan[i]];
            if (leftovers && plan[i] == Step.SoupLow) label = "Reheat low";
            panel.SetRow(i, i < ActiveSteps ? $"{i + 1}   /   {label}" : string.Empty, i == selection);
        }
    }

    internal void Hide() => panel.Hide();
    internal void Destroy() => panel.Destroy();
}
