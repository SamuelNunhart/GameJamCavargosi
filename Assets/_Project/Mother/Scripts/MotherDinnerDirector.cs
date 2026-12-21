using System.Collections;
using UnityEngine;

/// <summary>Mother's story, Day 1, the evening: dinner. Either Maria is at the table (the food is as good as
/// the shopping was) and she can tell Robert about the slots, or she comes in late and the table is
/// already cleared around her cold plate. The ghost closes the day.</summary>
public sealed class MotherDinnerDirector : MonoBehaviour
{
    [Header("Story")]
    [SerializeField] private StoryPlayerRig rig;
    [SerializeField] private MotherNightDirector night;
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherAmbience ambience;
    [SerializeField] private MotherNightLighting lighting;
    [SerializeField] private MotherPhoneUI phone;
    [SerializeField] private MotherChoiceUI choice;
    [SerializeField] private MotherGhost ghost;
    [SerializeField] private Transform ghostPoint;

    [Header("Cameras")]
    [SerializeField] private Camera seatCamera;
    [SerializeField] private Camera doorCamera;
    [SerializeField] private Camera wideCamera;

    [Header("Table")]
    [SerializeField] private GameObject robert;
    [SerializeField] private GameObject arthur;
    [SerializeField] private GameObject goodFood;
    [SerializeField] private GameObject cheapFood;
    [SerializeField] private GameObject treat;
    [SerializeField] private GameObject mariaPlate;
    [SerializeField] private GameObject coldPlate;
    [SerializeField] private GameObject[] hideAtDinner = new GameObject[0];

    [Header("Dialogue")]
    [SerializeField] private DialogueData dinnerGood;
    [SerializeField] private DialogueData dinnerCheap;
    [SerializeField] private DialogueData treatLine;
    [SerializeField] private DialogueData phoneAtTable;
    [SerializeField] private DialogueData confess;
    [SerializeField] private DialogueData silent;
    [SerializeField] private DialogueData late;
    [SerializeField] private DialogueData ghostEvening;
    [SerializeField] private DialogueData ghostLate;

    public IEnumerator Run()
    {
        fx.BlackAlpha = 1f;
        foreach (GameObject go in hideAtDinner)
            if (go != null)
                go.SetActive(false);
        if (lighting != null)
            lighting.Apply();     // evening: lamps on, dark windows
        bool good = MotherDayState.DinnerQuality >= 6;
        Set(robert, true);
        Set(arthur, true);
        Set(goodFood, good);
        Set(cheapFood, !good && MotherDayState.DinnerQuality > 0);
        Set(treat, MotherDayState.BoughtTreat);
        bool atTable = MotherDayState.AtTable;
        Set(mariaPlate, atTable && MotherDayState.DinnerQuality > 0);
        Set(coldPlate, !atTable);
        if (ambience != null)
            ambience.Tension = MotherDayState.Stress / 100f * 0.6f;

        if (atTable)
            yield return AtTheTable();
        else
            yield return Late();

        // The ghost closes the day at the empty table.
        yield return fx.Fade(1f, 1.2f);
        Set(robert, false);
        Set(arthur, false);
        rig.BeginCutscene(wideCamera);
        yield return new WaitForSeconds(0.6f);
        yield return fx.Fade(0f, 1.2f);
        if (ghost != null && ghostPoint != null)
        {
            ghost.PlaceAt(ghostPoint.position);
            yield return ghost.Appear(1.2f);
            yield return PlayDialogue(atTable ? ghostEvening : ghostLate);
            yield return ghost.Vanish(1.2f);
        }
        yield return fx.Fade(1f, 1.6f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, false);
        if (ambience != null)
            yield return ambience.FadeEverything(1.2f);

        string dinnerLine = atTable
            ? (MotherDayState.Confessed ? "At the table. She told him." : "At the table. She said nothing.")
            : $"Late. {MotherDayState.MinutesLate} minutes on the pavement.";
        if (night != null)
            night.ShowEndCard("END OF DAY ONE",
                $"{dinnerLine}\n" +
                $"Cash left € {MotherDayState.Money:0.00}     Put into the app € {MotherDayState.SpentOnSlots:0.00}     Stress {MotherDayState.Stress:0}\n\n" +
                "R - replay        Enter - main menu");
    }

    private IEnumerator AtTheTable()
    {
        rig.BeginCutscene(seatCamera);
        fx.ShowTitle("DINNER", "18:30. All three of them.");
        yield return new WaitForSeconds(2.2f);
        yield return fx.HideTitle(0.8f);
        yield return fx.Fade(0f, 1.4f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);

        yield return PlayDialogue(MotherDayState.DinnerQuality >= 6 ? dinnerGood : dinnerCheap);
        if (MotherDayState.BoughtTreat)
            yield return PlayDialogue(treatLine);

        // Even here: the phone lights up next to her plate.
        yield return new WaitForSeconds(1.2f);
        phone.ShowSlots(false);
        phone.SetCard("LUCKY SPINS", "Your evening bonus is waiting, Maria!", "Q - look        (or leave it)", new Color(1f, 0.72f, 0.2f));
        StartCoroutine(phone.Show("18:52", "Friday"));
        phone.Ding();
        bool looked = false;
        float elapsed = 0f;
        while (elapsed < 4.5f && !looked)
        {
            elapsed += Time.deltaTime;
            if (!AudioSettingsOverlay.IsOpen && Input.GetKeyDown(KeyCode.Q))
                looked = true;
            yield return null;
        }
        yield return phone.Hide();
        if (looked)
        {
            MotherDayState.AddStress(-4f);
            yield return PlayDialogue(phoneAtTable);
        }
        else
        {
            fx.ShowToast("She turns the phone face down.", 2.2f);
            yield return new WaitForSeconds(2.4f);
        }

        // The ghost's advice: "You two should talk more."
        int answer = -1;
        yield return choice.Choose("ROBERT IS LOOKING AT HER",
            new[] { "Tell him about the slots", "Say nothing" }, null, r => answer = r);
        MotherDayState.Confessed = answer == 0;
        if (MotherDayState.Confessed)
            MotherDayState.AddStress(-10f);
        yield return PlayDialogue(MotherDayState.Confessed ? confess : silent);
        yield return new WaitForSeconds(0.6f);
    }

    private IEnumerator Late()
    {
        rig.BeginCutscene(doorCamera);
        int minutes = 30 + MotherDayState.MinutesLate;
        string time = $"{18 + minutes / 60}:{minutes % 60:00}";
        fx.ShowTitle("DINNER", $"{time}. They started without her.");
        yield return new WaitForSeconds(2.2f);
        yield return fx.HideTitle(0.8f);
        yield return fx.Fade(0f, 1.4f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);
        MotherDayState.AddStress(8f);
        yield return PlayDialogue(late);
        yield return new WaitForSeconds(0.8f);
    }

    private static void Set(GameObject go, bool on)
    {
        if (go != null)
            go.SetActive(on);
    }

    private static IEnumerator PlayDialogue(DialogueData dialogue)
    {
        DialogueUI ui = DialogueUI.Instance;
        if (dialogue == null || ui == null)
            yield break;
        bool finished = false;
        if (!ui.StartDialogue(dialogue, true, () => finished = true))
            yield break;
        while (!finished)
            yield return null;
    }
}
