using System.Collections.Generic;

/// <summary>Mother's numbers that carry over between her chapters (morning → shift → shopping → dinner).
/// Static on purpose, so they survive scene loads without extra objects.</summary>
public static class MotherDayState
{
    /// <summary>0..100. High stress makes the cash register harder and the phone slots more tempting.</summary>
    public static float Stress = 55f;

    /// <summary>Cash Maria carries, in euros.</summary>
    public static float Money = 112.40f;

    /// <summary>Euros put into each envelope this morning (RENT, FOOD, SCHOOL, SINK, LOAN).</summary>
    public static readonly Dictionary<string, int> Envelopes = new Dictionary<string, int>();

    /// <summary>Envelopes that got less than they needed.</summary>
    public static readonly List<string> Unpaid = new List<string>();

    /// <summary>Euros of app credit on the slot app (winnings stay in the app, as in real ones).</summary>
    public static float SlotCredit;

    /// <summary>Real cash moved into the slot app today.</summary>
    public static float SpentOnSlots;

    public static int Spins;
    public static int FreeSpins = 3;
    public static int ShiftMistakes;
    public static float ShiftPay;
    public static bool SentHomeEarly;

    // Evening (shopping, the way home, dinner).
    /// <summary>0..10: 2 per good ingredient, 1 per cheap one.</summary>
    public static int DinnerQuality;
    public static bool BoughtTreat;
    public static float SpentOnFood;
    /// <summary>Minutes lost on the way home (standing on the pavement with the phone).</summary>
    public static int MinutesLate;
    public static int WalkGaveIn;
    public static int WalkResisted;
    public static bool AtTable;
    public static bool Confessed;

    public static void AddStress(float amount)
    {
        Stress = UnityEngine.Mathf.Clamp(Stress + amount, 0f, 100f);
    }

    public static void Reset()
    {
        Stress = 55f;
        Money = 112.40f;
        Envelopes.Clear();
        Unpaid.Clear();
        SlotCredit = 0f;
        SpentOnSlots = 0f;
        Spins = 0;
        FreeSpins = 3;
        ShiftMistakes = 0;
        ShiftPay = 0f;
        SentHomeEarly = false;
        DinnerQuality = 0;
        BoughtTreat = false;
        SpentOnFood = 0f;
        MinutesLate = 0;
        WalkGaveIn = 0;
        WalkResisted = 0;
        AtTable = false;
        Confessed = false;
    }

    public static int FoodEnvelope
    {
        get => Envelopes.TryGetValue("FOOD", out int value) ? value : 0;
        set => Envelopes["FOOD"] = value;
    }
}
