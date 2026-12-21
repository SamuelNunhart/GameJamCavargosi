using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Mother's story, Day 1: the shift at register two.
/// Customers come one by one and Maria gives change. Stress decides how hard the sums are, how short the timer is
/// and how often the phone buzzes. The phone holds LUCKY SPINS: a spin calms her at once, costs money,
/// helps less every time (tolerance) and the stress comes back stronger later. Holding SPACE to breathe is
/// slower but free. Ends with counting the till and the day's pay.</summary>
public sealed class MotherShopDirector : MonoBehaviour
{
    [Header("Story")]
    [SerializeField] private StoryPlayerRig rig;
    [SerializeField] private MotherNightDirector night;
    [Tooltip("After the shift: Maria shops for dinner in the same shop.")]
    [SerializeField] private MotherShoppingDirector shopping;

    [Header("Systems")]
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherAmbience ambience;
    [SerializeField] private MotherPhoneUI phone;
    [SerializeField] private MotherRegisterUI register;

    [Header("Shop")]
    [Tooltip("Root of the shop set (inactive until the shift starts).")]
    [SerializeField] private GameObject shopRoot;
    [SerializeField] private Camera registerCamera;
    [SerializeField] private Color shopAmbient = new Color(0.42f, 0.42f, 0.44f);
    [SerializeField] private AudioSource shopAmbienceSource;
    [SerializeField] private MotherPose[] customers = new MotherPose[0];
    [Tooltip("The shop manager (walks around, comes to the counter on mistakes).")]
    [SerializeField] private MotherShopBoss boss;
    [SerializeField] private Transform customerEntry;
    [SerializeField] private Transform customerCounter;
    [SerializeField] private Transform customerExit;
    [SerializeField] private Transform[] conveyorItems = new Transform[0];
    [SerializeField] private Transform conveyorStart;
    [SerializeField] private Transform conveyorEnd;
    [SerializeField] private MotherGhost ghost;
    [SerializeField] private Transform ghostShopPoint;

    [Header("Shift")]
    [SerializeField] private int customerCount = 6;
    [SerializeField] private float wage = 48f;
    [SerializeField] private float mistakePenalty = 3f;
    [SerializeField] private int sendHomeAfterMistakes = 5;
    [SerializeField] private Vector2 timeLimitCalmToPanic = new Vector2(30f, 14f);

    [Header("Phone")]
    [Tooltip("Spins she is pulled into before customer N (index = customer). The phone pops up by itself and Q does not close it until they are done.")]
    [SerializeField] private int[] forcedSpinsBeforeCustomer = { 0, 3, 0, 2, 0, 2 };
    [Tooltip("While she serves a customer, the first notification takes over the screen: spins she has to make (calm, panicking). The customer's timer waits.")]
    [SerializeField] private Vector2Int forcedSpinsDuringSale = new Vector2Int(1, 2);
    [SerializeField] private Vector2 notificationIntervalCalmToPanic = new Vector2(28f, 9f);
    [SerializeField] private float spinCost = 1f;
    [SerializeField] private float topUp = 10f;
    [SerializeField] private float firstSpinRelief = 22f;
    [Range(0.3f, 0.95f)]
    [SerializeField] private float tolerance = 0.7f;
    [SerializeField] private float reboundFactor = 1.4f;
    [SerializeField] private float reboundDelay = 6f;
    [SerializeField] private float reboundDuration = 20f;

    [Header("Breathing")]
    [SerializeField] private float breathHoldSeconds = 2.5f;
    [SerializeField] private float breathRelief = 10f;
    [SerializeField] private float breathCooldown = 9f;

    [Header("Audio")]
    [SerializeField] private AudioClip scanClip;
    [SerializeField] private AudioClip tillClip;
    [SerializeField] private AudioClip errorClip;
    [SerializeField] private AudioClip winClip;
    [SerializeField] private AudioClip loseClip;
    [SerializeField] private AudioClip breathClip;

    [Header("Dialogue")]
    [SerializeField] private DialogueData shiftStart;
    [SerializeField] private DialogueData shiftEnd;
    [SerializeField] private DialogueData sentHome;
    [SerializeField] private DialogueData ghostAfterSpins;
    [SerializeField] private DialogueData ghostNoSpins;

    private static readonly string[] Products =
    {
        "Bread", "Milk", "Eggs", "Apples", "Coffee", "Butter", "Cheese", "Rolls", "Yogurt", "Pasta",
        "Rice", "Juice", "Chocolate", "Tea", "Ham", "Tomatoes", "Detergent", "Soap", "Bananas", "Flour"
    };

    private static readonly string[] Notifications =
    {
        "Maria, your FREE SPINS are waiting!",
        "Someone near you just won € 480!",
        "Bad day? One spin. Just one.",
        "Your bonus expires in 1 hour!",
        "Lucky streak detected. Come back!",
    };

    private readonly List<(float start, float amount)> rebounds = new List<(float, float)>();
    private float notificationTimer;
    private float notificationHideTimer;
    private float breathProgress;
    private float breathCooldownLeft;
    private bool phoneOpen;
    private int forcedLeft;
    private bool forcedActive;
    private float forcedCloseDelay;
    private bool forcedThisSale;
    private bool explainedUnreadable;
    private bool spinning;
    private bool topUpOffered;
    private string slotMessage = string.Empty;
    private AudioSource sfx;
    private AmbientMode previousAmbientMode;
    private Color previousAmbient;

    private float Stress => MotherDayState.Stress;
    private float Stress01 => Stress / 100f;

    /// <summary>Started by MotherMorningDirector after Maria leaves for work (screen is black).</summary>
    public IEnumerator Run()
    {
        EnsureAudio();

        // --- Into the shop.
        if (shopRoot != null)
            shopRoot.SetActive(true);
        foreach (Light light in shopRoot.GetComponentsInChildren<Light>(true))
            light.enabled = true;
        previousAmbientMode = RenderSettings.ambientMode;
        previousAmbient = RenderSettings.ambientLight;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = shopAmbient;
        foreach (MotherPose customer in customers)
            if (customer != null)
                customer.gameObject.SetActive(false);
        // Different people every time: shuffle the queue.
        customers = (MotherPose[])customers.Clone();
        for (int i = customers.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (customers[i], customers[j]) = (customers[j], customers[i]);
        }
        if (boss != null)
            boss.PlaceAtStart();
        foreach (Transform item in conveyorItems)
            if (item != null)
                item.gameObject.SetActive(false);
        // The shop ambience loop (fridge hum / hiss) was distracting, so it stays silent.
        if (shopAmbienceSource != null)
            shopAmbienceSource.Stop();

        rig.BeginCutscene(registerCamera);
        fx.ShowTitle("THE SHOP", "8:00. Register two.");
        yield return new WaitForSeconds(2.6f);
        yield return fx.HideTitle(1f);
        yield return fx.Fade(0f, 1.4f);
        if (ambience != null)
        {
            ambience.ResumeHeartbeat(0.55f);
            ambience.Tension = Stress01 * 0.7f;
        }
        fx.SetStatus(Stress, MotherDayState.Money, true);
        yield return PlayDialogue(shiftStart);
        if (boss != null)
            boss.StartRoutine();

        fx.SetObjective("Give every customer the right change.",
            "Less stress: hold SPACE to breathe, give the right change.\nAt stress 80+ she can't read the total.");
        register.SetHint("Type the change, ENTER to give it\nhold SPACE - breathe (less stress)      Q - phone");
        notificationTimer = 6f;

        // --- Customers.
        for (int i = 0; i < customerCount; i++)
        {
            if (i < forcedSpinsBeforeCustomer.Length && forcedSpinsBeforeCustomer[i] > 0)
                yield return ForcedSpins(forcedSpinsBeforeCustomer[i], i == 1);

            MotherPose customer = customers.Length > 0 ? customers[i % customers.Length] : null;
            yield return CustomerArrives(customer, i);

            MotherRegisterUI.Sale sale = CreateSale(Stress);
            if (sale.TotalUnreadable && !explainedUnreadable)
            {
                explainedUnreadable = true;
                fx.ShowToast("Too much stress - she can't read the total.\nAdd up the items, or hold SPACE to breathe.", 4f);
            }
            float limit = Mathf.Lerp(timeLimitCalmToPanic.x, timeLimitCalmToPanic.y, Stress01);
            ShowItems(sale.Items.Count);
            Play(scanClip, 0.6f);
            forcedThisSale = false;
            register.Begin(sale, limit);

            while (!register.Finished)
            {
                Tick();
                yield return null;
            }
            register.End();
            ClosePhone();
            HideNotification();
            register.SetBreath(-1f);

            if (register.Correct)
            {
                Play(tillClip, 0.8f);
                register.SetFeedback("Correct.", new Color(0.2f, 0.55f, 0.25f));
                MotherDayState.AddStress(-3f);
            }
            else
            {
                Play(errorClip, 0.8f);
                MotherDayState.ShiftMistakes++;
                MotherDayState.AddStress(register.TimedOut ? 10f : 8f);
                string should = MotherRegisterUI.Euro(sale.ChangeCents);
                register.SetFeedback(register.TimedOut ? "Too slow!" : "Wrong change!", new Color(0.75f, 0.15f, 0.15f));
                if (DialogueUI.Instance != null)
                    DialogueUI.Instance.ShowTemporaryCenterMessage(register.TimedOut
                        ? $"Customer: I don't have all day! It's € {should}."
                        : $"Customer: That's wrong. I should get € {should}.", 2.6f);
                BossReacts();
            }
            UpdateHud();
            yield return new WaitForSeconds(1.6f);
            register.Show(false);
            HideItems();
            yield return CustomerLeaves(customer);

            if (MotherDayState.ShiftMistakes >= sendHomeAfterMistakes)
            {
                MotherDayState.SentHomeEarly = true;
                break;
            }
        }
        fx.SetObjective(null, null);

        // --- Closing: count the till (or be sent home).
        if (MotherDayState.SentHomeEarly)
        {
            if (boss != null)
            {
                boss.Scold(0f, true);
                yield return new WaitForSeconds(2.5f);
            }
            yield return PlayDialogue(sentHome);
        }
        else
        {
            fx.SetObjective("Count the till.", null);
            yield return CountTill();
            fx.SetObjective(null, null);
            if (boss != null)
            {
                boss.Scold(0f, true);
                yield return new WaitForSeconds(2.2f);
            }
            yield return PlayDialogue(shiftEnd);
        }

        // --- Pay.
        float pay = Mathf.Max(0f, wage - MotherDayState.ShiftMistakes * mistakePenalty);
        if (MotherDayState.SentHomeEarly)
            pay *= 0.5f;
        MotherDayState.ShiftPay = pay;
        MotherDayState.Money += pay;
        UpdateHud();
        fx.ShowSummary($"Pay today: € {pay:0.00}   Mistakes: {MotherDayState.ShiftMistakes}\n" +
                       $"Spins: {MotherDayState.Spins}   Put into the app: € {MotherDayState.SpentOnSlots:0.00}");
        yield return new WaitForSeconds(5.5f);
        yield return fx.HideSummary(0.6f);

        // The boss goes back to the floor and leaves her alone with the ghost.
        if (boss != null)
            boss.StartRoutine();

        // --- The ghost behind the counter.
        if (ghost != null && ghostShopPoint != null)
        {
            ghost.PlaceAt(ghostShopPoint.position);
            yield return ghost.Appear(1.2f);
            yield return PlayDialogue(MotherDayState.Spins > 0 ? ghostAfterSpins : ghostNoSpins);
            yield return ghost.Vanish(1.2f);
        }

        // --- End of the shift.
        yield return fx.Fade(1f, 1.6f);
        if (shopping != null)
        {
            // Same shop, other side of the counter; the boss keeps doing his rounds.
            yield return shopping.Run();
            yield break;
        }
        if (boss != null)
            boss.Stop();
        fx.SetStatus(Stress, MotherDayState.Money, false);
        if (shopAmbienceSource != null)
            shopAmbienceSource.Stop();
        if (ambience != null)
            yield return ambience.FadeEverything(1.2f);
        RenderSettings.ambientMode = previousAmbientMode;
        RenderSettings.ambientLight = previousAmbient;
        if (night != null)
            night.ShowEndCard("SHOPPING",
                "14:00. The same shop, the other side of the counter.\n" +
                "Next: a shopping list, a budget, and the phone in her pocket.\n\nR - replay        Enter - main menu");
    }

    // ------------------------------------------------------------------ phone for later scenes

    /// <summary>The phone, the slots, breathing and the stress HUD outside the shift (shopping, the way home).
    /// Call every frame while the scene runs.</summary>
    public void PhoneTick()
    {
        EnsureAudio();
        Tick();
    }

    /// <summary>The phone wins: the slots open by themselves and close only after the spins.</summary>
    public IEnumerator PhonePull(int spins, string message)
    {
        EnsureAudio();
        HideNotification();
        StartForced(spins, message);
        while (forcedActive)
        {
            Tick();
            yield return null;
        }
    }

    public void PhoneOff()
    {
        ClosePhone();
        HideNotification();
    }

    public bool PhoneOpen => phoneOpen;

    /// <summary>Random LUCKY SPINS notifications (off on the way home, where the pull events take over).</summary>
    public bool NotificationsEnabled { get; set; } = true;

    public void SetNextNotification(float seconds) => notificationTimer = seconds;

    private void EnsureAudio()
    {
        if (sfx != null)
            return;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
    }

    // ------------------------------------------------------------------ per frame

    private void Tick()
    {
        // Stress coming back after spins.
        float now = Time.time;
        for (int i = rebounds.Count - 1; i >= 0; i--)
        {
            (float start, float amount) = rebounds[i];
            if (now < start)
                continue;
            float rate = amount / reboundDuration;
            float step = Mathf.Min(rate * Time.deltaTime, amount);
            MotherDayState.AddStress(step);
            amount -= step;
            if (amount <= 0.01f)
                rebounds.RemoveAt(i);
            else
                rebounds[i] = (start, amount);
        }

        // Waiting customers wear her down a little.
        if (!register.Finished && register.TimeLeft01 < 0.35f)
            MotherDayState.AddStress(0.6f * Time.deltaTime);

        UpdatePhone();
        if (!phoneOpen)
            UpdateBreathing();

        register.Stress = Stress;
        UpdateHud();
    }

    private void UpdateHud()
    {
        fx.SetStatus(Stress, MotherDayState.Money, true);
        if (ambience != null)
            ambience.Tension = Stress01 * 0.75f;
    }

    private void UpdateBreathing()
    {
        breathCooldownLeft -= Time.deltaTime;
        if (breathCooldownLeft > 0f)
        {
            register.SetBreath(-1f);
            return;
        }
        if (Input.GetKey(KeyCode.Space) && !AudioSettingsOverlay.IsOpen)
        {
            if (breathProgress <= 0f)
                Play(breathClip, 0.7f);
            breathProgress += Time.deltaTime / breathHoldSeconds;
            register.SetBreath(breathProgress);
            if (breathProgress >= 1f)
            {
                MotherDayState.AddStress(-breathRelief);
                breathProgress = 0f;
                breathCooldownLeft = breathCooldown;
                register.SetBreath(-1f);
                if (DialogueUI.Instance != null)
                    DialogueUI.Instance.ShowTemporaryCenterMessage("In… and out.", 1.2f);
            }
        }
        else if (breathProgress > 0f)
        {
            breathProgress = Mathf.Max(0f, breathProgress - Time.deltaTime);
            register.SetBreath(breathProgress > 0f ? breathProgress : -1f);
        }
    }

    // ------------------------------------------------------------------ phone and slots

    private void UpdatePhone()
    {
        if (AudioSettingsOverlay.IsOpen)
            return;

        if (Input.GetKeyDown(KeyCode.Q))
        {
            if (phoneOpen && forcedActive)
            {
                if (!spinning)
                {
                    slotMessage = ForcedPleas[Random.Range(0, ForcedPleas.Length)];
                    RefreshSlots();
                }
            }
            else if (phoneOpen)
                ClosePhone();
            else
                OpenPhone();
            return;
        }

        if (phoneOpen)
        {
            if (!spinning && Input.GetKeyDown(KeyCode.Space))
                StartCoroutine(SpinOnce());
            if (forcedActive && forcedLeft <= 0 && !spinning)
            {
                forcedCloseDelay -= Time.deltaTime;
                if (forcedCloseDelay <= 0f)
                {
                    forcedActive = false;
                    ClosePhone();
                }
            }
            return;
        }

        // Notifications: the higher the stress, the more often it buzzes.
        if (notificationHideTimer > 0f)
        {
            notificationHideTimer -= Time.deltaTime;
            if (notificationHideTimer <= 0f && phone.IsShown)
                StartCoroutine(phone.Hide());
        }
        if (!NotificationsEnabled)
            return;
        notificationTimer -= Time.deltaTime;
        if (notificationTimer <= 0f)
        {
            notificationTimer = Mathf.Lerp(notificationIntervalCalmToPanic.x, notificationIntervalCalmToPanic.y, Stress01)
                                * Random.Range(0.8f, 1.2f);
            if (register.Active && !register.Finished && !forcedThisSale)
            {
                // The phone does not ask any more: it lights up and she is already spinning.
                forcedThisSale = true;
                int spins = Stress < 60f ? forcedSpinsDuringSale.x : forcedSpinsDuringSale.y;
                StartForced(spins, "One quick spin.\nThe customer can wait.");
                return;
            }
            string text = MotherDayState.FreeSpins > 0
                ? $"Maria, you still have {MotherDayState.FreeSpins} FREE SPINS!"
                : Notifications[Random.Range(0, Notifications.Length)];
            phone.ShowSlots(false);
            phone.SetCard("LUCKY SPINS", text, "Q - open", new Color(1f, 0.72f, 0.2f));
            if (!phone.IsShown)
                StartCoroutine(phone.Show("10:" + Random.Range(10, 59), "Friday"));
            phone.Ding();
            notificationHideTimer = 4.5f;
        }
    }

    private void HideNotification()
    {
        notificationHideTimer = 0f;
        if (!phoneOpen && phone.IsShown)
            StartCoroutine(phone.Hide());
    }

    private void OpenPhone()
    {
        phoneOpen = true;
        register.InputEnabled = false;
        register.SetBreath(-1f);
        breathProgress = 0f;
        notificationHideTimer = 0f;
        topUpOffered = false;
        slotMessage = "Feeling lucky, Maria?";
        phone.ShowSlots(true);
        RefreshSlots();
        if (!phone.IsShown)
            StartCoroutine(phone.Show("10:00", "Friday"));
    }

    private void ClosePhone()
    {
        if (!phoneOpen)
            return;
        phoneOpen = false;
        spinning = false;
        forcedActive = false;
        forcedLeft = 0;
        register.InputEnabled = true;
        register.Paused = false;
        StartCoroutine(phone.Hide());
    }

    private static readonly string[] ForcedPleas =
    {
        "Not yet. One more.",
        "She can't put it down.",
        "Just one more spin…",
        "Her thumb won't stop.",
    };

    /// <summary>Between customers the phone lights up by itself and pulls her in: the slots open and
    /// cannot be closed until she has spun the given number of times (or has no money left).</summary>
    private IEnumerator ForcedSpins(int count, bool first)
    {
        HideNotification();
        register.Show(false);
        phone.Ding();
        if (first)
            fx.ShowToast("The phone lights up in her pocket.\nShe is already holding it.", 2.8f);
        yield return new WaitForSeconds(0.6f);
        StartForced(count, MotherDayState.FreeSpins > 0 ? "BONUS ROUND!\nYour free spins are ready." : "Lucky hour!\nDon't break the streak.");
        while (forcedActive)
        {
            Tick();
            yield return null;
        }
        yield return new WaitForSeconds(0.5f);
    }

    /// <summary>Opens the slots by itself; Q cannot close them until the spins are done (or the money is gone).</summary>
    private void StartForced(int count, string message)
    {
        if (count <= 0)
            return;
        if (!phoneOpen)
            OpenPhone();
        phone.Ding();
        forcedActive = true;
        register.Paused = true;
        forcedLeft = count;
        forcedCloseDelay = 1.1f;
        slotMessage = message;
        RefreshSlots();
    }

    private void RefreshSlots()
    {
        string credit = MotherDayState.FreeSpins > 0
            ? $"FREE SPINS: {MotherDayState.FreeSpins}"
            : $"Credit: € {MotherDayState.SlotCredit:0.00}";
        string hint;
        if (forcedLeft > 0)
            hint = !topUpOffered ? $"SPACE - spin   ({forcedLeft} more)" : $"SPACE - top up € {topUp:0}";
        else
            hint = !topUpOffered ? "SPACE - spin      Q - close" : $"SPACE - top up € {topUp:0}      Q - close";
        phone.SetSlotsInfo(credit, slotMessage, hint);
    }

    private IEnumerator SpinOnce()
    {
        // Pay for the spin: free spins first, then app credit, then real cash as a top-up.
        if (MotherDayState.FreeSpins > 0)
        {
            MotherDayState.FreeSpins--;
        }
        else if (MotherDayState.SlotCredit >= spinCost)
        {
            MotherDayState.SlotCredit -= spinCost;
        }
        else if (!topUpOffered)
        {
            topUpOffered = true;
            slotMessage = "Out of credit!\nTop up and keep the streak?";
            RefreshSlots();
            yield break;
        }
        else if (MotherDayState.Money >= topUp)
        {
            MotherDayState.Money -= topUp;
            MotherDayState.SpentOnSlots += topUp;
            MotherDayState.SlotCredit += topUp - spinCost;
            topUpOffered = false;
            UpdateHud();
        }
        else
        {
            slotMessage = "Not enough cash.";
            forcedLeft = 0;
            RefreshSlots();
            yield break;
        }

        spinning = true;
        if (forcedLeft > 0)
            forcedLeft--;
        MotherDayState.Spins++;
        slotMessage = string.Empty;
        RefreshSlots();

        // Relief right now, smaller every time; the stress comes back later, stronger.
        float relief = firstSpinRelief * Mathf.Pow(tolerance, MotherDayState.Spins - 1);
        MotherDayState.AddStress(-relief);
        rebounds.Add((Time.time + reboundDelay, relief * reboundFactor));

        int[] result = RollReels(out float win);
        yield return phone.Spin(result, 1.4f);
        if (!phoneOpen)
            yield break;

        if (win > 0f)
        {
            MotherDayState.SlotCredit += win;
            slotMessage = win >= 20f ? $"JACKPOT!  +€ {win:0}" : $"WIN  +€ {win:0}";
            phone.PlayClip(winClip, 0.8f);
            phone.FlashWin(result[1] == result[2] && result[0] == result[1] ? 3 : 2);
        }
        else
        {
            slotMessage = Random.value < 0.5f ? "So close!" : "Almost! Try again!";
            phone.PlayClip(loseClip, 0.6f);
        }
        spinning = false;
        RefreshSlots();
    }

    /// <summary>Roughly 80 % return: rare jackpots, small wins, many "near misses".</summary>
    private static int[] RollReels(out float win)
    {
        int count = MotherPhoneUI.SymbolCount;
        float roll = Random.value;
        int a = Random.Range(0, count);
        int[] result;
        if (roll < 0.01f)
        {
            result = new[] { 0, 0, 0 };
            win = 25f;
        }
        else if (roll < 0.06f)
        {
            int s = Random.Range(1, count);
            result = new[] { s, s, s };
            win = 5f;
        }
        else if (roll < 0.36f)
        {
            int b;
            do b = Random.Range(0, count); while (b == a);
            result = new[] { a, a, b };
            win = 1f;
        }
        else
        {
            // Near miss: two sevens and something else looks like "almost".
            if (Random.value < 0.3f)
                result = new[] { 0, 0, Random.Range(1, count) };
            else
            {
                int b, c;
                do b = Random.Range(0, count); while (b == a);
                do c = Random.Range(0, count); while (c == a || c == b);
                result = new[] { a, b, c };
            }
            win = result[0] == result[1] ? 1f : 0f;
        }
        return result;
    }

    // ------------------------------------------------------------------ sales

    /// <summary>The higher the stress, the harder the sum (the table agreed for the register).</summary>
    private static MotherRegisterUI.Sale CreateSale(float stress)
    {
        int tier = stress < 30f ? 0 : stress < 60f ? 1 : stress < 80f ? 2 : 3;
        var sale = new MotherRegisterUI.Sale();
        int itemCount = tier switch { 0 => Random.Range(1, 3), 1 => Random.Range(2, 4), 2 => Random.Range(3, 5), _ => Random.Range(4, 6) };
        var used = new HashSet<int>();
        for (int i = 0; i < itemCount; i++)
        {
            int product;
            do product = Random.Range(0, Products.Length); while (!used.Add(product));
            int price = tier switch
            {
                0 => Random.Range(1, 7) * 100 + (Random.value < 0.5f ? 50 : 0),
                1 => Random.Range(8, 70) * 10,
                _ => Random.Range(39, 1000),
            };
            int quantity = tier >= 2 && Random.value < 0.35f ? Random.Range(2, 5) : 1;
            sale.Items.Add((Products[product], quantity, price));
            sale.TotalCents += price * quantity;
        }

        int note = tier switch
        {
            0 => sale.TotalCents <= 500 ? 500 : 1000,
            1 => sale.TotalCents <= 1000 ? 1000 : 2000,
            2 => sale.TotalCents <= 2000 ? 2000 : 5000,
            _ => sale.TotalCents <= 5000 ? 5000 : 10000,
        };
        while (note < sale.TotalCents)
            note *= 2;
        sale.PaidCents = note;
        // Highest stress: the customer adds coins so the change is "round" - one more step to work out.
        if (tier == 3 && Random.value < 0.5f)
            sale.PaidCents += sale.TotalCents % 100;
        sale.TotalUnreadable = tier == 3;
        sale.ShowSubtotals = tier == 3;
        return sale;
    }

    private IEnumerator CountTill()
    {
        // Till breakdown; Maria types the total. Same register UI, answer = sum.
        int[] values = { 2000, 1000, 500, 200, 100, 50 };
        string[] names = { "€20 notes", "€10 notes", "€5 notes", "€2 coins", "€1 coins", "50c coins" };
        var sale = new MotherRegisterUI.Sale { Header = "CLOSING", PaidLabel = null, AnswerLabel = "IN THE TILL", TotalUnreadable = true };
        int lines = Stress < 50f ? 4 : 6;
        for (int i = 0; i < lines; i++)
        {
            int quantity = Random.Range(2, 9);
            sale.Items.Add((names[i], quantity, values[i]));
            sale.TotalCents += values[i] * quantity;
        }
        sale.AnswerOverride = sale.TotalCents;
        register.Begin(sale, 45f);
        while (!register.Finished)
        {
            Tick();
            yield return null;
        }
        register.End();
        ClosePhone();
        HideNotification();
        register.SetBreath(-1f);
        if (register.Correct)
        {
            Play(tillClip, 0.8f);
            register.SetFeedback("The till is right.", new Color(0.2f, 0.55f, 0.25f));
            MotherDayState.AddStress(-5f);
        }
        else
        {
            Play(errorClip, 0.8f);
            MotherDayState.ShiftMistakes++;
            MotherDayState.AddStress(6f);
            register.SetFeedback($"Short! It was € {MotherRegisterUI.Euro(sale.TotalCents)}", new Color(0.75f, 0.15f, 0.15f));
            if (DialogueUI.Instance != null)
                DialogueUI.Instance.ShowTemporaryCenterMessage("Boss: The till is wrong again, Maria.", 2.6f);
            if (boss != null)
                boss.Scold(0f, true);
        }
        yield return new WaitForSeconds(2.2f);
        register.Show(false);
    }

    private void BossReacts()
    {
        string line = MotherDayState.ShiftMistakes switch
        {
            2 => "Boss: Careful, Maria. People are watching.",
            3 => "Boss: Maria! Focus!",
            4 => "Boss: One more mistake and you go home.",
            _ => null,
        };
        if (line == null)
            return;
        if (boss != null)
            boss.Scold();
        if (DialogueUI.Instance != null)
            StartCoroutine(DelayedMessage(line, 2.7f));
    }

    private static IEnumerator DelayedMessage(string text, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.ShowTemporaryCenterMessage(text, 2.4f);
    }

    // ------------------------------------------------------------------ customers and items

    private IEnumerator CustomerArrives(MotherPose customer, int index)
    {
        if (customer == null || customerEntry == null || customerCounter == null)
            yield break;
        customer.gameObject.SetActive(true);
        customer.Apply(MotherPosePreset.Standing);
        yield return Walk(customer, customerEntry.position, customerCounter.position, 2.6f);
        customer.transform.rotation = customerCounter.rotation;
    }

    private IEnumerator CustomerLeaves(MotherPose customer)
    {
        if (customer == null || customerExit == null)
            yield break;
        yield return Walk(customer, customer.transform.position, customerExit.position, 2.2f);
        customer.gameObject.SetActive(false);
    }

    private static IEnumerator Walk(MotherPose body, Vector3 from, Vector3 to, float duration)
    {
        Vector3 direction = to - from;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            body.transform.rotation = Quaternion.LookRotation(direction);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            body.WalkAmount = Mathf.Clamp01(Mathf.Min(t * 5f, (1f - t) * 5f));
            body.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        body.WalkAmount = 0f;
        body.transform.position = to;
    }

    private void ShowItems(int count)
    {
        if (conveyorStart == null || conveyorEnd == null)
            return;
        var block = new MaterialPropertyBlock();
        for (int i = 0; i < conveyorItems.Length; i++)
        {
            Transform item = conveyorItems[i];
            if (item == null)
                continue;
            bool on = i < count;
            item.gameObject.SetActive(on);
            if (!on)
                continue;
            float t = count <= 1 ? 0.5f : (float)i / (count - 1);
            item.position = Vector3.Lerp(conveyorStart.position, conveyorEnd.position, t);
            item.localScale = new Vector3(Random.Range(0.14f, 0.3f), Random.Range(0.12f, 0.32f), Random.Range(0.12f, 0.24f));
            item.position += Vector3.up * item.localScale.y * 0.5f;
            Color color = Color.HSVToRGB(Random.value, Random.Range(0.35f, 0.8f), Random.Range(0.6f, 0.95f));
            Renderer renderer = item.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }
        }
    }

    private void HideItems()
    {
        foreach (Transform item in conveyorItems)
            if (item != null)
                item.gameObject.SetActive(false);
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null && sfx != null)
            sfx.PlayOneShot(clip, volume * MotherAmbience.SfxChannel);
    }

    private static IEnumerator PlayDialogue(DialogueData dialogue)
    {
        DialogueUI ui = DialogueUI.Instance;
        if (dialogue == null || ui == null)
            yield break;
        while (ui.IsDialogueOpen)
            yield return null;
        bool finished = false;
        if (!ui.StartDialogue(dialogue, true, () => finished = true))
            yield break;
        while (!finished)
            yield return null;
        yield return null;
    }
}
