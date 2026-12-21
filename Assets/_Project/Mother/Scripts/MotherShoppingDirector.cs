using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Mother's story, Day 1, after the shift: shopping for dinner in the same shop, now as a customer.
/// A list of five things for three people; each one comes cheap or good. The FOOD envelope pays first,
/// then the cash in her purse. More money = better dinner (MotherDayState.DinnerQuality).</summary>
public sealed class MotherShoppingDirector : MonoBehaviour
{
    [System.Serializable]
    public struct Product
    {
        public string listName;
        public string cheapName;
        public float cheapPrice;
        public string goodName;
        public float goodPrice;
    }

    [Header("Story")]
    [SerializeField] private StoryPlayerRig rig;
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherAmbience ambience;
    [SerializeField] private MotherShopDirector shop;
    [SerializeField] private MotherChoiceUI choice;
    [SerializeField] private MotherWalkHomeDirector wayHome;

    [Header("Shop")]
    [SerializeField] private GameObject shopRoot;
    [SerializeField] private Color shopAmbient = new Color(0.42f, 0.4f, 0.37f);
    [SerializeField] private Transform playerStart;
    [Tooltip("Shelf spots in the same order as the products.")]
    [SerializeField] private MotherActionInteractable[] shelfSpots = new MotherActionInteractable[0];
    [SerializeField] private MotherActionInteractable checkoutSpot;
    [SerializeField] private Camera checkoutCamera;
    [SerializeField] private GameObject cashier;
    [SerializeField] private GameObject[] hideWhileShopping = new GameObject[0];
    [SerializeField] private Transform[] basketItems = new Transform[0];
    [Tooltip("Other shoppers standing at the shelves while she shops (one per spot).")]
    [SerializeField] private MotherPose[] browsers = new MotherPose[0];
    [SerializeField] private Transform[] browseSpots = new Transform[0];

    [Header("Audio")]
    [SerializeField] private AudioClip scanClip;
    [SerializeField] private AudioClip tillClip;

    [Header("Dialogue")]
    [SerializeField] private DialogueData startLine;

    [SerializeField] private Product[] products =
    {
        new Product { listName = "Bread", cheapName = "Sliced toast bread", cheapPrice = 0.89f, goodName = "Fresh loaf from the bakery", goodPrice = 2.90f },
        new Product { listName = "Vegetables", cheapName = "Bag of soup vegetables", cheapPrice = 1.29f, goodName = "Peppers, tomatoes, cucumber", goodPrice = 5.40f },
        new Product { listName = "Milk", cheapName = "Long-life milk", cheapPrice = 0.79f, goodName = "Fresh farm milk", goodPrice = 1.89f },
        new Product { listName = "Eggs", cheapName = "6 eggs, cage", cheapPrice = 1.49f, goodName = "10 free-range eggs", goodPrice = 3.60f },
        new Product { listName = "Meat", cheapName = "Sausages (mostly fat)", cheapPrice = 1.99f, goodName = "Chicken breast", goodPrice = 8.90f },
        new Product { listName = "Something for Arthur", cheapName = "Small chocolate", cheapPrice = 0.99f, goodName = "His favourite chocolate", goodPrice = 2.49f },
    };

    private int[] picked;          // -1 = not yet, 0 = cheap, 1 = good, 2 = skipped
    private float cart;
    private bool checkoutRequested;
    private int pendingShelf = -1;

    private float Available => MotherDayState.FoodEnvelope + MotherDayState.Money;

    public IEnumerator Run()
    {
        fx.BlackAlpha = 1f;
        if (shopRoot != null)
            shopRoot.SetActive(true);
        foreach (Light light in shopRoot.GetComponentsInChildren<Light>(true))
            light.enabled = true;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = shopAmbient;
        foreach (GameObject go in hideWhileShopping)
            if (go != null)
                go.SetActive(false);
        if (cashier != null)
            cashier.SetActive(true);
        for (int i = 0; i < browsers.Length && i < browseSpots.Length; i++)
        {
            if (browsers[i] == null || browseSpots[i] == null)
                continue;
            browsers[i].gameObject.SetActive(true);
            browsers[i].transform.SetPositionAndRotation(browseSpots[i].position, browseSpots[i].rotation);
            browsers[i].WalkAmount = 0f;
            browsers[i].Apply(MotherPosePreset.StandingCountingCoins);
        }
        foreach (Transform item in basketItems)
            if (item != null)
                item.gameObject.SetActive(false);

        picked = new int[products.Length];
        for (int i = 0; i < picked.Length; i++)
            picked[i] = -1;
        cart = 0f;
        checkoutRequested = false;
        MotherDayState.SpentOnFood = 0f;

        // Maria on her own feet: the first-person rig stands at the shop door.
        Teleport(playerStart);
        rig.EndCutscene();
        shop.NotificationsEnabled = true;
        shop.SetNextNotification(14f);

        fx.ShowTitle("SHOPPING", "14:30. The other side of the counter.");
        yield return new WaitForSeconds(2.4f);
        yield return fx.HideTitle(0.8f);
        yield return fx.Fade(0f, 1.2f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);
        yield return PlayDialogue(startLine);

        fx.SetObjective("Buy dinner for three.", "E at the shelves.  Pay at register two.\nQ - phone      hold SPACE - breathe");
        RefreshList();
        choice.ShowList(true);
        for (int i = 0; i < shelfSpots.Length && i < products.Length; i++)
        {
            int index = i;
            if (shelfSpots[i] == null)
                continue;
            shelfSpots[i].Used += () => pendingShelf = index;
            shelfSpots[i].Armed = true;
        }
        if (checkoutSpot != null)
        {
            checkoutSpot.Used += () => checkoutRequested = true;
            checkoutSpot.Armed = true;
        }

        // Free roam until she pays.
        while (!checkoutRequested)
        {
            shop.PhoneTick();
            if (pendingShelf >= 0 && !choice.IsChoosing)
            {
                int index = pendingShelf;
                pendingShelf = -1;
                yield return Pick(index);
            }
            yield return null;
        }
        foreach (MotherActionInteractable spot in shelfSpots)
            if (spot != null)
                spot.Armed = false;
        shop.PhoneOff();
        shop.NotificationsEnabled = false;
        fx.SetObjective(null, null);

        yield return Checkout();

        choice.ShowList(false);
        yield return fx.Fade(1f, 1.4f);
        if (cashier != null)
            cashier.SetActive(false);
        if (wayHome != null)
            yield return wayHome.Run();
    }

    private IEnumerator Pick(int index)
    {
        Product product = products[index];
        float left = Available - cart;
        string[] options =
        {
            $"{product.cheapName}   <b>€ {product.cheapPrice:0.00}</b>",
            $"{product.goodName}   <b>€ {product.goodPrice:0.00}</b>",
            "Leave it",
        };
        bool[] enabled = { product.cheapPrice <= left + 0.001f, product.goodPrice <= left + 0.001f, true };
        int result = -1;
        yield return choice.Choose(product.listName.ToUpperInvariant(), options, enabled, r => result = r);
        picked[index] = result;
        if (result == 0)
            cart += product.cheapPrice;
        else if (result == 1)
            cart += product.goodPrice;
        if (result < 2 && index < basketItems.Length && basketItems[index] != null)
            basketItems[index].gameObject.SetActive(true);

        // Paying for food with money meant for something else hurts.
        if (cart > MotherDayState.FoodEnvelope + 0.001f && result < 2)
            MotherDayState.AddStress(3f);
        RefreshList();
    }

    private IEnumerator Checkout()
    {
        rig.BeginCutscene(checkoutCamera);
        yield return new WaitForSeconds(0.4f);

        int quality = 0;
        bool treat = false;
        for (int i = 0; i < products.Length; i++)
        {
            if (picked[i] == 0 || picked[i] == 1)
            {
                if (i < 5)
                    quality += picked[i] == 1 ? 2 : 1;
                else
                    treat = true;
                if (scanClip != null && ambience != null)
                    ambience.PlayOneShot(scanClip, 0.6f);
                yield return new WaitForSeconds(0.35f);
            }
        }

        float fromEnvelope = Mathf.Min(cart, MotherDayState.FoodEnvelope);
        float fromPurse = cart - fromEnvelope;
        MotherDayState.FoodEnvelope = Mathf.FloorToInt(MotherDayState.FoodEnvelope - fromEnvelope);
        MotherDayState.Money = Mathf.Max(0f, MotherDayState.Money - fromPurse);
        MotherDayState.SpentOnFood = cart;
        MotherDayState.DinnerQuality = quality;
        MotherDayState.BoughtTreat = treat;
        if (tillClip != null && ambience != null)
            ambience.PlayOneShot(tillClip, 0.7f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);

        string paid = fromPurse > 0.001f
            ? $"From the FOOD envelope € {fromEnvelope:0.00}   From her purse € {fromPurse:0.00}"
            : $"Paid from the FOOD envelope   € {fromEnvelope:0.00}";
        fx.ShowSummary(cart > 0.001f ? $"Total € {cart:0.00}\n{paid}" : "Nothing bought. Nothing for dinner.");
        yield return new WaitForSeconds(4.2f);
        yield return fx.HideSummary(0.5f);
    }

    private void RefreshList()
    {
        var body = new System.Text.StringBuilder();
        for (int i = 0; i < products.Length; i++)
        {
            Product p = products[i];
            switch (picked[i])
            {
                case 0: body.Append($"<color=#bdbdbd><s>{p.listName}</s></color>  {p.cheapName}  € {p.cheapPrice:0.00}"); break;
                case 1: body.Append($"<color=#bdbdbd><s>{p.listName}</s></color>  {p.goodName}  € {p.goodPrice:0.00}"); break;
                case 2: body.Append($"<color=#8a8a8a><s>{p.listName}</s>  -</color>"); break;
                default: body.Append($"• {p.listName}"); break;
            }
            body.Append('\n');
        }
        float envelope = MotherDayState.FoodEnvelope;
        string footer = $"In the basket  <b>€ {cart:0.00}</b>\nFOOD envelope  € {envelope:0}     Purse  € {MotherDayState.Money:0.00}";
        choice.SetList("SHOPPING LIST", body.ToString(), footer);
    }

    private void Teleport(Transform target)
    {
        if (target == null)
            return;
        var controller = rig.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null)
            controller.enabled = false;
        rig.transform.SetPositionAndRotation(target.position, Quaternion.Euler(0f, target.eulerAngles.y, 0f));
        if (controller != null)
            controller.enabled = wasEnabled;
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
