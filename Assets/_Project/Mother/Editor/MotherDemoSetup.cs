using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Builds the mother's night scene inside "Demo Kiko" (and only there).
/// Menu: Tools > The Visitor > Mother > Build night scene in Demo Kiko.
/// Safe to run again: the previous MOTHER root is replaced and existing objects are only switched off, never deleted.</summary>
public static class MotherDemoSetup
{
    private const string ScenePath = "Assets/_Project/Scenes/Demo Kiko.unity";
    private const string Folder = "Assets/_Project/Mother";
    private const string RootName = "MOTHER_NIGHT";
    private const string ShopRootName = "MOTHER_SHOP";
    private const string StreetRootName = "MOTHER_STREET";
    private const string HouseTextures = "Assets/Textures/";

    // Arthur's systems that the father's demo also switches off (same list as Demo Burzon).
    private static readonly string[] ArthurObjects =
    {
        "FamilyMinigame", "PaintingDialogueTrigger_Old", "WindowSequence", "PhonePromptRoot",
        "StartGhostDialogue", "PuzzleSystem", "PaintingDialogueTrigger"
    };

    private static Transform root;
    private static Transform shopTransform;
    private static readonly List<MotherPose> shopCustomers = new List<MotherPose>();
    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    [MenuItem("Tools/The Visitor/Mother/Build night scene in Demo Kiko")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            // In Play mode the scene cannot be changed or saved: the build would stop half way.
            EditorUtility.DisplayDialog("Mother - night scene", "Stop Play mode first (Ctrl+P), then run the build again.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Mother - night scene",
                "This opens and changes ONLY the scene 'Demo Kiko':\n\n" +
                "- switches Arthur's sequences off (like Demo Burzon does for the father)\n" +
                "- sets the player rig to the Mother story\n" +
                "- (re)builds the MOTHER_NIGHT object with the couch, drawer, ghost and cameras\n\n" +
                "Other scenes and shared scripts are not touched. Continue?", "Build", "Cancel"))
            return;

        Scene current = SceneManager.GetActiveScene();
        if (current.path != ScenePath)
        {
            if (current.isDirty)
            {
                int choice = EditorUtility.DisplayDialogComplex("Mother - night scene",
                    $"Save changes in '{current.name}' before opening Demo Kiko?", "Save", "Cancel", "Don't save");
                if (choice == 1)
                    return;
                if (choice == 0)
                    EditorSceneManager.SaveScene(current);
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            EditorUtility.DisplayDialog("Mother - night scene", "Could not open " + ScenePath, "OK");
            return;
        }

        Materials.Clear();
        EnsureFolder(Folder + "/Materials");

        List<Transform> all = AllTransforms(scene);
        GameObject old = all.Find(t => t.parent == null && t.name == RootName)?.gameObject;
        if (old != null)
            Object.DestroyImmediate(old);
        GameObject oldShop = all.Find(t => t != null && t.parent == null && t.name == ShopRootName)?.gameObject;
        if (oldShop != null)
            Object.DestroyImmediate(oldShop);
        GameObject oldStreet = all.Find(t => t != null && t.parent == null && t.name == StreetRootName)?.gameObject;
        if (oldStreet != null)
            Object.DestroyImmediate(oldStreet);
        all = AllTransforms(scene);

        root = new GameObject(RootName).transform;

        // ---------- Arthur off ----------
        foreach (string name in ArthurObjects)
        {
            Transform t = all.Find(x => x != null && x.name == name);
            if (t != null)
                t.gameObject.SetActive(false);
        }
        foreach (Transform t in all)
        {
            if (t == null)
                continue;
            if (t.name == "IntroCamera")
            {
                if (t.TryGetComponent(out Camera c)) c.enabled = false;
                if (t.TryGetComponent(out AudioListener l)) l.enabled = false;
            }
            foreach (PuzzleOpener p in t.GetComponents<PuzzleOpener>()) p.enabled = false;
            foreach (DoorDialogueTrigger d in t.GetComponents<DoorDialogueTrigger>()) d.enabled = false;
        }

        // Arthur's family props (man by the fridge, woman at the table, boy). In this story Robert sleeps
        // on the couch and the player IS Maria, so the props are switched off in this scene only.
        foreach (Transform t in all)
            if (t != null && t.parent == null && (t.name == "man" || t.name == "woman" || t.name == "boy"))
                t.gameObject.SetActive(false);

        // ---------- Layout from the house model ----------
        Transform house = all.Find(t => t != null && t.name == "final_house_from_house02");
        Bounds door = BoundsOf(house, "door_board.005", new Bounds(new Vector3(-26.29f, 1.44f, 16.18f), new Vector3(1.21f, 2.89f, 0.3f)));
        // The south-wall door is only decoration on a solid wall; door_board.001 has a real opening
        // into an empty room, which becomes the stairwell hallway Maria comes from.
        Bounds front = BoundsOf(house, "door_board.001", new Bounds(new Vector3(-23.83f, 1.44f, 26.53f), new Vector3(0.3f, 2.89f, 1.21f)));
        Bounds cupboard = BoundsOf(house, "Cupboard", new Bounds(new Vector3(-29.78f, 0.77f, 16.67f), new Vector3(1.46f, 1.53f, 1.06f)));
        Bounds sink = BoundsOf(house, "Cupboard_Sink", new Bounds(new Vector3(-32.59f, 0.9f, 16.65f), new Vector3(1.47f, 1.8f, 1.12f)));
        Bounds hood = BoundsOf(house, "Digestor", new Bounds(new Vector3(-31.19f, 3.06f, 16.6f), new Vector3(1.26f, 1f, 1.04f)));
        Bounds table = BoundsOf(house, "Diing_Table_02", new Bounds(new Vector3(-29.62f, 0.66f, 24.0f), new Vector3(2.11f, 1.32f, 2.37f)));
        Bounds chair = BoundsOf(house, "Chair", new Bounds(new Vector3(-28.19f, 0.94f, 24.1f), new Vector3(1.28f, 1.88f, 1.28f)));
        Bounds window = BoundsOf(house, "Window_Frame.004", new Bounds(new Vector3(-35.86f, 2.77f, 21.55f), new Vector3(0.43f, 2.15f, 1.56f)));
        const float floorY = 0.02f;

        // Into the flat, away from the front-door wall.
        float iz = Mathf.Sign(table.center.z - door.center.z);
        Vector3 inward = new Vector3(0f, 0f, iz);
        Vector3 frontIn = front.size.x < front.size.z
            ? new Vector3(Mathf.Sign(table.center.x - front.center.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(table.center.z - front.center.z));
        Vector3 frontFloor = new Vector3(front.center.x, floorY, front.center.z);
        float counterFront = iz > 0f ? cupboard.max.z : cupboard.min.z;
        float wallInner = iz > 0f ? cupboard.min.z : cupboard.max.z;

        // ---------- Materials ----------
        Material fabric = Mat("Couch Fabric", new Color(0.24f, 0.22f, 0.27f), 0.15f);
        Material cushion = Mat("Couch Cushion", new Color(0.3f, 0.27f, 0.33f), 0.1f);
        Material wood = Mat("Drawer Wood", new Color(0.42f, 0.3f, 0.2f), 0.35f);
        Material paper = Mat("Envelope Paper", new Color(0.86f, 0.82f, 0.72f), 0.1f);
        Material receiptPaper = Mat("Receipt", new Color(0.95f, 0.95f, 0.93f), 0.05f);
        Material gold = Mat("Coin Gold", new Color(0.83f, 0.66f, 0.3f), 0.85f, 0.9f);
        Material silver = Mat("Coin Silver", new Color(0.75f, 0.76f, 0.78f), 0.85f, 0.9f);
        Material tin = Mat("Tin", new Color(0.35f, 0.38f, 0.42f), 0.7f, 0.8f);
        Material dark = Mat("Dark Plastic", new Color(0.05f, 0.05f, 0.06f), 0.6f);
        Material screenGlow = Mat("Cracked Screen", new Color(0.1f, 0.15f, 0.2f), 0.9f, 0f, new Color(0.35f, 0.55f, 0.8f) * 1.4f);
        Material glass = Mat("Bottle Glass", new Color(0.45f, 0.58f, 0.5f), 0.95f, 0.2f);
        Material clockFace = Mat("Clock Face", new Color(0.92f, 0.9f, 0.84f), 0.3f);
        Material water = Mat("Water Drop", new Color(0.7f, 0.85f, 1f), 1f, 0f, new Color(0.15f, 0.2f, 0.25f));
        Material shoes = Mat("Shoes", new Color(0.35f, 0.08f, 0.1f), 0.4f);

        // ---------- Systems ----------
        var systems = new GameObject("Systems").transform;
        systems.SetParent(root, false);
        var fx = systems.gameObject.AddComponent<MotherScreenFx>();
        var lighting = systems.gameObject.AddComponent<MotherNightLighting>();
        var ambience = systems.gameObject.AddComponent<MotherAmbience>();
        var noise = systems.gameObject.AddComponent<MotherNoiseMeter>();
        var director = systems.gameObject.AddComponent<MotherNightDirector>();

        TMP_FontAsset font = FindProjectFont(all);
        Set(fx, "font", font);
        Set(ambience, "nightLoop", Clip("Assets/_Project/Audio/Music/Nature - Essentials/Ambiance_Night_Loop_Stereo.wav"));
        Set(ambience, "heartbeatLoop", Clip(Folder + "/Audio/heartbeat_loop.wav"));
        Set(ambience, "droneLoop", Clip(Folder + "/Audio/ghost_drone_loop.wav"));
        Set(ambience, "musicLoop", Clip("Assets/_Project/Audio/Music/Dreamcore Music/6 LOOP Dreamcore Purgatory (by juanjo_sound).wav"));

        // ---------- Player rig (Mother story) ----------
        PlayerMove playerMove = Object.FindObjectOfType<PlayerMove>(true);
        if (playerMove == null)
        {
            EditorUtility.DisplayDialog("Mother - night scene", "No PlayerFPS (PlayerMove) found in Demo Kiko.", "OK");
            return;
        }
        GameObject player = playerMove.gameObject;
        player.name = "Mother Player";
        PlayerLook look = player.GetComponentInChildren<PlayerLook>(true);
        Camera gameplayCamera = player.GetComponentInChildren<Camera>(true);
        // TryGetComponent: in the Editor GetComponent returns a "fake null" object, so ?? would never add the component.
        if (!player.TryGetComponent(out PlayerControlLocker locker))
            locker = player.AddComponent<PlayerControlLocker>();
        SetArray(locker, "behavioursToDisable", new Object[] { playerMove, look });
        if (look != null)
            Set(look, "externalCursorOwner", true);
        if (!player.TryGetComponent(out StoryPlayerRig rig))
            rig = player.AddComponent<StoryPlayerRig>();

        DialogueUI dialogueUI = Object.FindObjectOfType<DialogueUI>(true);
        if (dialogueUI != null)
            Set(dialogueUI, "playerControlLocker", locker);

        Vector3 doorFloor = new Vector3(door.center.x, floorY, door.center.z);
        var spawn = Empty("Mother Spawn", frontFloor + frontIn * 1.5f + Vector3.up * 1.7f);

        // ---------- Couch with Robert ----------
        float couchX = Mathf.Lerp(door.center.x, cupboard.center.x, 0.5f);
        var couchCenter = new Vector3(couchX, floorY, counterFront + iz * 2.95f);
        float headSign = Mathf.Sign(door.center.x - couchX);
        Vector3 along = new Vector3(headSign, 0f, 0f);
        Transform couch = Empty("Couch", couchCenter).transform;
        couch.rotation = Quaternion.LookRotation(-inward); // seat faces the kitchen path
        const float couchLength = 3.4f, couchDepth = 1.3f, seatHeight = 0.62f;
        Box("Base", couch, new Vector3(0f, 0.2f, 0f), new Vector3(couchLength, 0.4f, couchDepth), fabric);
        Box("Seat Cushion", couch, new Vector3(0f, seatHeight - 0.11f, 0.05f), new Vector3(couchLength - 0.5f, 0.22f, couchDepth - 0.3f), cushion);
        Box("Backrest", couch, new Vector3(0f, 0.8f, -couchDepth * 0.5f + 0.14f), new Vector3(couchLength, 1.2f, 0.28f), fabric);
        Box("Arm A", couch, new Vector3(couchLength * 0.5f - 0.14f, 0.5f, 0f), new Vector3(0.28f, 0.95f, couchDepth), fabric);
        Box("Arm B", couch, new Vector3(-couchLength * 0.5f + 0.14f, 0.5f, 0f), new Vector3(0.28f, 0.95f, couchDepth), fabric);
        Box("Pillow", couch, new Vector3(1.12f * Vector3.Dot(couch.right, along), seatHeight + 0.08f, 0.05f), new Vector3(0.5f, 0.16f, 0.62f), cushion)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 12f);

        MotherPose father = Character("Robert (sleeping)", "Assets/man.fbx", 1.705f);
        if (father != null)
        {
            Vector3 feet = couchCenter - along * 1.45f + Vector3.up * (seatHeight + 0.27f) - inward * 0.05f;
            father.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(Vector3.up, along));
            Set(father, "initialPose", (int)MotherPosePreset.LyingAsleep);
            Set(father, "hangDirection", -inward);
            Set(father, "breathDegrees", 2.2f);
            var snore = AddSource(father.gameObject, null, 1f, 1.5f, 14f); // snoring removed on request (was snore_loop.wav)
            var sleeper = father.gameObject.AddComponent<MotherSleepingFather>();
            Set(sleeper, "pose", father);
            Set(sleeper, "snore", snore);
        }

        // Broken phone, bottle and cup on the floor in front of the couch.
        Vector3 couchFront = couchCenter - inward * (couchDepth * 0.5f + 0.45f);
        GameObject phone = Box("Robert's broken phone", root, couchFront + along * 0.35f + Vector3.up * 0.012f, new Vector3(0.14f, 0.022f, 0.28f), dark);
        phone.transform.rotation = Quaternion.Euler(0f, 27f, 0f);
        Box("Cracked screen", phone.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.88f, 0.1f, 0.9f), screenGlow, false);
        Box("Crack", phone.transform, new Vector3(0.05f, 0.75f, 0.1f), new Vector3(0.05f, 0.1f, 0.7f), clockFace, false)
            .transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
        phone.GetComponent<BoxCollider>().size = new Vector3(2.5f, 6f, 1.8f);
        Light phoneLight = MakeLight("Phone glow", phone.transform.position + Vector3.up * 0.15f, LightType.Point, new Color(0.45f, 0.65f, 1f), 0.9f, 1.4f);
        phoneLight.gameObject.AddComponent<MotherFlickerLight>();
        Set(phoneLight.GetComponent<MotherFlickerLight>(), "baseIntensity", 0.9f);

        GameObject bottle = Cylinder("Vodka bottle", root, couchFront - along * 0.75f + Vector3.up * 0.26f, 0.15f, 0.5f, glass);
        Cylinder("Neck", bottle.transform, new Vector3(0f, 1.25f, 0f), 0.38f, 0.7f, glass, false);
        Cylinder("Cap", bottle.transform, new Vector3(0f, 1.62f, 0f), 0.42f, 0.12f, dark, false);
        GameObject cup = Cylinder("Cup", root, couchFront - along * 0.35f + Vector3.up * 0.07f - inward * 0.2f, 0.13f, 0.14f, clockFace);
        cup.transform.rotation = Quaternion.Euler(90f, 40f, 0f);

        // ---------- Front door, stairwell hallway, Maria at the door ----------
        var doorRig = Empty("Front door").AddComponent<MotherDoor>();
        Transform doorMesh = Child(house, "door_board.001");
        Transform roomPoint = Empty("Door swings towards", frontFloor + frontIn * 2f).transform;
        roomPoint.SetParent(doorRig.transform, true);
        Set(doorRig, "door", doorMesh);
        Set(doorRig, "roomPoint", roomPoint);
        AudioSource doorSource = AddSource(doorRig.gameObject, null, 0.8f, 2f, 18f);
        doorRig.transform.position = front.center;

        // Outside behind the door: a closed "night yard" box (sky walls and ceiling, ground, fence, street lamp)
        // built in the empty room behind door_board.001, so the doorway shows the street, not the void.
        Transform outside = Empty("Outside (night yard)", frontFloor - frontIn * 3.2f).transform;
        outside.rotation = Quaternion.LookRotation(frontIn);
        Material sky = Mat("Night Sky", new Color(0.01f, 0.012f, 0.02f), 0f, 0f, new Color(0.035f, 0.055f, 0.12f));
        Material ground = Mat("Night Ground", new Color(0.07f, 0.075f, 0.07f), 0.15f);
        Material fence = Mat("Fence Wood", new Color(0.16f, 0.12f, 0.09f), 0.2f);
        Box("Sky back", outside, new Vector3(0f, 2.45f, -3.05f), new Vector3(5.4f, 4.9f, 0.1f), sky, false);
        Box("Sky side A", outside, new Vector3(-2.65f, 2.45f, 0f), new Vector3(0.1f, 4.9f, 6.2f), sky, false);
        Box("Sky side B", outside, new Vector3(2.65f, 2.45f, 0f), new Vector3(0.1f, 4.9f, 6.2f), sky, false);
        Box("Sky top", outside, new Vector3(0f, 4.8f, 0f), new Vector3(5.4f, 0.05f, 6.2f), sky, false);
        Box("Ground", outside, new Vector3(0f, 0.03f, 0f), new Vector3(5.3f, 0.02f, 6.1f), ground, false);
        Box("Path", outside, new Vector3(0f, 0.045f, 1.2f), new Vector3(1.3f, 0.01f, 3.6f), Mat("Path Stone", new Color(0.2f, 0.2f, 0.21f), 0.2f), false);
        Box("Doormat", outside, new Vector3(0f, 0.055f, 2.75f), new Vector3(1.1f, 0.02f, 0.6f), Mat("Doormat", new Color(0.32f, 0.12f, 0.1f), 0.05f), false);
        for (int i = 0; i < 9; i++)
        {
            float x = -2.4f + i * 0.6f;
            if (Mathf.Abs(x) < 0.7f)
                continue; // gate gap
            Box("Fence post " + i, outside, new Vector3(x, 0.55f, -1.6f), new Vector3(0.09f, 1.1f, 0.09f), fence, false);
        }
        Box("Fence rail L", outside, new Vector3(-1.6f, 0.8f, -1.6f), new Vector3(1.8f, 0.07f, 0.05f), fence, false);
        Box("Fence rail R", outside, new Vector3(1.6f, 0.8f, -1.6f), new Vector3(1.8f, 0.07f, 0.05f), fence, false);
        Material lampPost = Mat("Lamp Post", new Color(0.05f, 0.05f, 0.055f), 0.5f, 0.6f);
        Cylinder("Street lamp post", outside, new Vector3(1.5f, 1.9f, -2.3f), 0.12f, 3.8f, lampPost, false);
        Material shade = Mat("Lamp Shade", new Color(0.9f, 0.8f, 0.6f), 0.2f, 0f, new Color(1f, 0.62f, 0.3f) * 2f);
        Box("Street lamp head", outside, new Vector3(1.5f, 3.85f, -2.3f), new Vector3(0.35f, 0.2f, 0.35f), shade, false);
        Light hallwayLight = MakeLight("Hallway light", Vector3.zero, LightType.Point, new Color(1f, 0.64f, 0.34f), 0f, 9f);
        hallwayLight.transform.SetParent(outside, false);
        hallwayLight.transform.localPosition = new Vector3(1.3f, 3.5f, -2.0f);
        hallwayLight.shadows = LightShadows.Soft;

        MotherPose maria = Character("Maria (model)", "Assets/woman.fbx", 1.66f);
        Transform doorwayPoint = Empty("Doorway point", frontFloor - frontIn * 0.7f).transform;
        doorwayPoint.rotation = Quaternion.LookRotation(frontIn);
        Transform entryEnd = Empty("Entry end point", frontFloor + frontIn * 1.45f).transform;
        entryEnd.rotation = doorwayPoint.rotation;
        GameObject heldShoes = null;
        if (maria != null)
        {
            maria.transform.SetPositionAndRotation(doorwayPoint.position, doorwayPoint.rotation);
            Set(maria, "initialPose", (int)MotherPosePreset.StandingCountingCoins);
            Transform hand = FindDeep(maria.transform, "bip R Hand");
            if (hand != null)
            {
                // Handbag follows the hand every frame (MotherHeldItem), so it hangs from the fingers in any pose.
                heldShoes = new GameObject("Handbag");
                heldShoes.transform.SetParent(root, false);
                Material leather = Mat("Handbag Leather", new Color(0.33f, 0.19f, 0.11f), 0.45f);
                Box("Strap A", heldShoes.transform, new Vector3(0f, -0.08f, -0.1f), new Vector3(0.025f, 0.17f, 0.025f), leather, false);
                Box("Strap B", heldShoes.transform, new Vector3(0f, -0.08f, 0.1f), new Vector3(0.025f, 0.17f, 0.025f), leather, false);
                Box("Strap top", heldShoes.transform, new Vector3(0f, 0f, 0f), new Vector3(0.025f, 0.025f, 0.22f), leather, false);
                Box("Bag", heldShoes.transform, new Vector3(0f, -0.3f, 0f), new Vector3(0.13f, 0.3f, 0.42f), leather, false);
                Box("Clasp", heldShoes.transform, new Vector3(0.07f, -0.2f, 0f), new Vector3(0.01f, 0.05f, 0.08f), gold, false);
                var held = heldShoes.AddComponent<MotherHeldItem>();
                Set(held, "pose", maria);
                Set(held, "bone", hand);
            }
        }

        // ---------- Kitchen: drawer with the envelopes ----------
        float drawerWidth = cupboard.size.x * 0.78f, drawerDepth = cupboard.size.z * 0.8f;
        var drawerRoot = Empty("Kitchen drawer", new Vector3(cupboard.center.x, cupboard.max.y - 0.2f, counterFront)).transform;
        drawerRoot.rotation = Quaternion.LookRotation(inward);
        var drawerCollider = drawerRoot.gameObject.AddComponent<BoxCollider>();
        drawerCollider.center = new Vector3(0f, 0f, 0.03f);
        drawerCollider.size = new Vector3(drawerWidth + 0.04f, 0.26f, 0.06f);
        Transform slide = new GameObject("Slide").transform;
        slide.SetParent(drawerRoot, false);
        slide.localPosition = new Vector3(0f, 0f, -drawerDepth * 0.5f + 0.02f);
        Box("Front", slide, new Vector3(0f, 0f, drawerDepth * 0.5f), new Vector3(drawerWidth + 0.04f, 0.22f, 0.03f), wood, false);
        Box("Bottom", slide, new Vector3(0f, -0.095f, 0f), new Vector3(drawerWidth, 0.015f, drawerDepth), wood, false);
        Box("Side L", slide, new Vector3(-drawerWidth * 0.5f, -0.02f, 0f), new Vector3(0.015f, 0.16f, drawerDepth), wood, false);
        Box("Side R", slide, new Vector3(drawerWidth * 0.5f, -0.02f, 0f), new Vector3(0.015f, 0.16f, drawerDepth), wood, false);
        Box("Back", slide, new Vector3(0f, -0.02f, -drawerDepth * 0.5f), new Vector3(drawerWidth, 0.16f, 0.015f), wood, false);
        Box("Knob", slide, new Vector3(0f, 0f, drawerDepth * 0.5f + 0.03f), new Vector3(0.14f, 0.035f, 0.035f), tin, false);

        // Two staggered rows of envelopes, labels readable from the drawer camera.
        string[] envelopes = { "RENT", "FOOD", "SCHOOL", "SINK", "LOAN" };
        Vector2[] slots = { new Vector2(-0.38f, 0.07f), new Vector2(-0.02f, 0.08f), new Vector2(0.33f, 0.06f), new Vector2(-0.22f, -0.15f), new Vector2(0.12f, -0.16f) };
        for (int i = 0; i < envelopes.Length; i++)
        {
            float y = i < 3 ? -0.074f : -0.081f;
            GameObject envelope = Box("Envelope " + envelopes[i], slide, new Vector3(slots[i].x * drawerWidth / 1.14f, y, slots[i].y), new Vector3(0.33f, 0.01f, 0.18f), paper, false);
            envelope.transform.localRotation = Quaternion.Euler(0f, Random.Range(-5f, 5f), 0f);
            Label(envelopes[i], envelope.transform, font);
        }
        Transform tinTransform = Cylinder("Coin tin", slide, new Vector3(drawerWidth * 0.5f - 0.14f, -0.05f, drawerDepth * 0.5f - 0.13f), 0.2f, 0.08f, tin, false).transform;
        Transform coinTarget = new GameObject("Coin target").transform;
        coinTarget.SetParent(slide, false);
        coinTarget.position = tinTransform.position + Vector3.up * 0.045f;
        Transform receiptHidden = new GameObject("Receipt hidden point").transform;
        receiptHidden.SetParent(slide, false);
        receiptHidden.localPosition = new Vector3(0.05f, -0.083f, 0f);
        receiptHidden.localRotation = Quaternion.Euler(0f, 18f, 0f);
        Transform handPoint = new GameObject("Hand point").transform;
        handPoint.SetParent(drawerRoot, false);
        handPoint.localPosition = new Vector3(0.05f, 0.42f, drawerDepth * 0.85f + 0.35f);
        GameObject receipt = Box("Crumpled receipt", drawerRoot, handPoint.localPosition, new Vector3(0.11f, 0.008f, 0.24f), receiptPaper, false);
        receipt.transform.localRotation = Quaternion.Euler(8f, 30f, -6f);
        var coins = new List<Object>();
        for (int i = 0; i < 6; i++)
        {
            GameObject coin = Cylinder("Coin " + (i + 1), drawerRoot, handPoint.localPosition, 0.055f, 0.008f, i % 3 == 0 ? silver : gold, false);
            coins.Add(coin.transform);
        }

        var drawer = drawerRoot.gameObject.AddComponent<MotherDrawer>();
        AudioSource drawerSource = AddSource(drawerRoot.gameObject, null, 0.6f, 1.5f, 12f);
        Set(drawer, "playerRig", rig);
        Set(drawer, "focusPoint", drawerRoot);
        Set(drawer, "slide", slide);
        Set(drawer, "openOffset", inward * drawerDepth * 0.85f);
        Set(drawer, "handPoint", handPoint);
        Set(drawer, "receipt", receipt.transform);
        Set(drawer, "receiptHiddenPoint", receiptHidden);
        SetArray(drawer, "coins", coins.ToArray());
        Set(drawer, "coinTarget", coinTarget);
        Set(drawer, "source", drawerSource);
        Set(drawer, "slideClip", Clip(Folder + "/Audio/drawer_slide.wav"));
        Set(drawer, "paperClip", null); // receipt rustle removed on request
        SetArray(drawer, "coinClips", new Object[] { Clip(Folder + "/Audio/coin_1.wav"), Clip(Folder + "/Audio/coin_2.wav"), Clip(Folder + "/Audio/coin_3.wav") });

        Vector3 drawerOpen = drawerRoot.position + inward * drawerDepth * 0.85f;
        Camera drawerCamera = MakeCamera("Cam Drawer", drawerOpen + inward * 1.05f + Vector3.up * 1.0f, drawerOpen - inward * 0.3f + Vector3.down * 0.1f, 42f);

        // ---------- Kitchen: hood light, sink drip, wall clock ----------
        Light hoodLight = MakeLight("Range hood light", new Vector3(hood.center.x, hood.min.y - 0.12f, hood.center.z), LightType.Point, new Color(1f, 0.76f, 0.48f), 4f, 6f);
        hoodLight.shadows = LightShadows.Soft;

        Transform drip = Empty("Sink drip", new Vector3(sink.center.x, sink.max.y, sink.center.z)).transform;
        Transform dripStart = Empty("Drip start", new Vector3(sink.center.x, sink.max.y + 0.3f, sink.center.z - iz * 0.18f)).transform;
        Transform dripEnd = Empty("Drip end", new Vector3(sink.center.x, sink.max.y - 0.12f, sink.center.z - iz * 0.18f)).transform;
        dripStart.SetParent(drip, true);
        dripEnd.SetParent(drip, true);
        GameObject drop = Sphere("Drop", drip, dripStart.position, 0.03f, water);
        var dripSource = AddSource(dripEnd.gameObject, null, 1f, 1.5f, 14f);
        var sinkDrip = drip.gameObject.AddComponent<MotherSinkDrip>();
        Set(sinkDrip, "drop", drop.transform);
        Set(sinkDrip, "start", dripStart);
        Set(sinkDrip, "end", dripEnd);
        Set(sinkDrip, "source", dripSource);
        Set(sinkDrip, "dripClip", null); // drip sound removed on request, the falling drop stays visible
        var sinkLook = Box("Sink (look)", root, new Vector3(sink.center.x, sink.max.y + 0.05f, sink.center.z), new Vector3(sink.size.x * 0.8f, 0.1f, sink.size.z * 0.8f), null);

        float clockX = Mathf.Lerp(door.center.x - headSign * door.extents.x, cupboard.center.x + headSign * cupboard.extents.x, 0.5f);
        Transform clock = Empty("Wall clock", new Vector3(clockX, 2.95f, wallInner + iz * 0.04f)).transform;
        clock.rotation = Quaternion.LookRotation(inward);
        GameObject face = Cylinder("Face", clock, Vector3.zero, 0.64f, 0.05f, clockFace, false);
        face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        GameObject rim = Cylinder("Rim", clock, new Vector3(0f, 0f, -0.01f), 0.7f, 0.04f, dark, false);
        rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        for (int i = 0; i < 12; i++)
        {
            var mark = new GameObject("Mark " + i).transform;
            mark.SetParent(clock, false);
            mark.localRotation = Quaternion.Euler(0f, 0f, i * 30f);
            Box("Tick", mark, new Vector3(0f, 0.26f, 0.03f), new Vector3(0.02f, i % 3 == 0 ? 0.07f : 0.04f, 0.01f), dark, false);
        }
        Transform hourHand = Hand("Hour hand", clock, 0.16f, 0.03f, 0.035f, dark);
        Transform minuteHand = Hand("Minute hand", clock, 0.24f, 0.02f, 0.045f, dark);
        Transform secondHand = Hand("Second hand", clock, 0.26f, 0.008f, 0.055f, Mat("Clock Red", new Color(0.7f, 0.1f, 0.1f), 0.3f));
        var clockSource = AddSource(clock.gameObject, null, 1f, 1.2f, 16f);
        var wallClock = clock.gameObject.AddComponent<MotherWallClock>();
        Set(wallClock, "hourHand", hourHand);
        Set(wallClock, "minuteHand", minuteHand);
        Set(wallClock, "secondHand", secondHand);
        Set(wallClock, "tickSource", clockSource);
        Set(wallClock, "tick", null); // ticking removed on request, the hands still move
        Set(wallClock, "tock", null);

        // ---------- Moonlight through the kitchen window ----------
        Vector3 roomCentre = new Vector3(Mathf.Lerp(table.center.x, couchX, 0.4f), floorY, Mathf.Lerp(couchCenter.z, table.center.z, 0.5f));
        Vector3 inside = window.center + (roomCentre - window.center).normalized * 0.6f;
        Light moon = MakeLight("Moonlight", new Vector3(inside.x, window.max.y + 0.4f, inside.z), LightType.Spot, new Color(0.55f, 0.66f, 1f), 14f, 24f);
        moon.spotAngle = 75f;
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.LookRotation(roomCentre - moon.transform.position);
        // Soft cold fill so the flat is readable without losing the night mood.
        MakeLight("Night fill", roomCentre + Vector3.up * 3.8f, LightType.Point, new Color(0.6f, 0.68f, 0.9f), 2.2f, 14f);
        MakeLight("Couch fill", couchCenter + Vector3.up * 3f - inward * 0.5f, LightType.Point, new Color(0.65f, 0.7f, 0.95f), 1.4f, 6f);

        // ---------- Ghost ----------
        MotherGhost ghost = BuildGhost(all, floorY);
        Vector3 ghostAppear = new Vector3(sink.center.x, floorY + 1.57f, counterFront + iz * 3.3f);
        Vector3 toTable = table.center - chair.center;
        toTable.y = 0f;
        toTable = toTable.sqrMagnitude > 0.01f ? toTable.normalized : -along;
        Vector3 tableFloor = new Vector3(table.center.x, floorY, table.center.z);
        Vector3 ghostTable = tableFloor + toTable * (Mathf.Max(table.extents.x, table.extents.z) + 0.75f) + Vector3.up * 1.57f;
        Transform ghostAppearPoint = Empty("Ghost appear point", ghostAppear).transform;
        Transform ghostTablePoint = Empty("Ghost table point", ghostTable).transform;
        if (ghost != null)
            ghost.transform.position = ghostAppear;
        Camera turnCamera = MakeCamera("Cam Turn To Ghost", drawerCamera.transform.position, drawerOpen, 50f);

        // ---------- Table ----------
        Vector3 chairFloor = new Vector3(chair.center.x, floorY, chair.center.z);
        float seatY = floorY + table.max.y * 0.6f + 0.12f;
        Transform seat = Empty("Maria seat (pelvis)", new Vector3(chairFloor.x, seatY, chairFloor.z) + toTable * 0.05f).transform;
        seat.rotation = Quaternion.LookRotation(toTable);
        Vector3 perp = Vector3.Cross(Vector3.up, toTable).normalized;
        if (Vector3.Dot(perp, inward) < 0f)
            perp = -perp; // keep the wide shot on the side away from the couch
        Vector3 motherHead = seat.position + Vector3.up * 1.15f;
        Vector3 ghostHead = ghostTable + Vector3.up * 0.75f;
        Camera tableWide = MakeCamera("Cam Table Wide", tableFloor + perp * 4.2f + toTable * 0.2f + Vector3.up * 2.1f, tableFloor + Vector3.up * 1.3f, 45f);
        Camera tableMother = MakeCamera("Cam Table On Maria", new Vector3(ghostTable.x, 2.35f, ghostTable.z) + perp * 0.6f, motherHead, 38f);
        Camera tableGhost = MakeCamera("Cam Table On Ghost", new Vector3(seat.position.x, 2.45f, seat.position.z) - toTable * 0.6f - perp * 0.5f, ghostHead, 38f);

        // ---------- Intro camera: over the couch, looking at the front door ----------
        Vector3 introPos = couchCenter - inward * (couchDepth * 0.5f + 1.1f) - along * 0.5f + Vector3.up * 2.6f;
        Vector3 doorLook = new Vector3(front.center.x, 1.55f, front.center.z);
        Camera introCamera = MakeCamera("Cam Intro Door", introPos, doorLook, 50f);
        Transform introEnd = Empty("Cam Intro Door (end)", introPos + (doorLook - introPos).normalized * 1.1f + Vector3.down * 0.15f).transform;
        introEnd.rotation = Quaternion.LookRotation(doorLook - introEnd.position);

        // ---------- Optional thoughts ----------
        Thought(phone, rig, "Assets/_Project/Mother/Dialogue/Mother_Thought_Phone.asset", "E - Look at his phone");
        Thought(bottle, rig, "Assets/_Project/Mother/Dialogue/Mother_Thought_Bottle.asset", "E - Look at the bottle");
        Thought(sinkLook, rig, "Assets/_Project/Mother/Dialogue/Mother_Thought_Sink.asset", "E - Look at the sink");

        // ---------- Morning (Day 1) ----------
        var phoneUi = systems.gameObject.AddComponent<MotherPhoneUI>();
        Set(phoneUi, "font", font);
        Set(phoneUi, "alarmLoop", Clip(Folder + "/Audio/phone_alarm_loop.wav"));
        Set(phoneUi, "notificationClip", Clip(Folder + "/Audio/phone_notification.wav"));
        var envelopeUi = systems.gameObject.AddComponent<MotherEnvelopeUI>();
        Set(envelopeUi, "font", font);
        Set(envelopeUi, "addClip", Clip(Folder + "/Audio/coin_1.wav"));
        Set(envelopeUi, "removeClip", Clip(Folder + "/Audio/coin_3.wav"));
        var morning = systems.gameObject.AddComponent<MotherMorningDirector>();

        // She wakes with her head on her arms: the camera starts just above the tabletop.
        Camera wakeCamera = MakeCamera("Cam Wake Up", seat.position + Vector3.up * 0.45f + toTable * 0.45f,
            seat.position + Vector3.up * 0.1f + toTable * 1.4f, 55f);
        Transform wakeLook = Empty("Wake look target", drawerRoot.position + Vector3.up * 0.4f).transform;
        Transform standPoint = Empty("Morning stand point", new Vector3(seat.position.x, 1.7f, seat.position.z) - toTable * 0.95f).transform;
        standPoint.rotation = Quaternion.LookRotation(Flat(drawerRoot.position - standPoint.position));

        // Envelope spot sits just in front of the drawer front, so the ray hits it before the night drawer.
        var envelopeObject = Empty("Envelopes (morning)", drawerRoot.position + inward * 0.1f);
        envelopeObject.transform.rotation = drawerRoot.rotation;
        envelopeObject.transform.SetParent(drawerRoot, true); // part of the drawer for its raycast check too
        var envelopeCollider = envelopeObject.AddComponent<BoxCollider>();
        envelopeCollider.size = new Vector3(drawerWidth + 0.1f, 0.3f, 0.06f);
        var envelopeSpot = envelopeObject.AddComponent<MotherActionInteractable>();
        Set(envelopeSpot, "playerRig", rig);
        Set(envelopeSpot, "focusPoint", envelopeObject.transform);
        Set(envelopeSpot, "prompt", "E - Split the money");

        var doorObject = Empty("Front door (leave)", frontFloor + frontIn * 0.25f + Vector3.up * 1.3f);
        doorObject.transform.rotation = Quaternion.LookRotation(frontIn);
        var doorCollider = doorObject.AddComponent<BoxCollider>();
        doorCollider.size = new Vector3(front.size.x < front.size.z ? front.size.z : front.size.x, 2.6f, 0.08f);
        var doorSpot = doorObject.AddComponent<MotherActionInteractable>();
        Set(doorSpot, "playerRig", rig);
        Set(doorSpot, "focusPoint", doorObject.transform);
        Set(doorSpot, "prompt", "E - Leave for work");
        Set(doorSpot, "interactionDistance", 3.8f);

        Transform ghostMorningPoint = Empty("Ghost morning point", frontFloor + frontIn * 1.3f + Vector3.up * 1.57f).transform;
        Camera ghostCamera = MakeCamera("Cam Morning Ghost", frontFloor + frontIn * 5.2f + Vector3.up * 2.45f,
            ghostMorningPoint.position + Vector3.up * 0.7f, 42f);

        var hidden = new List<Object>();
        if (father != null) hidden.Add(father.gameObject);
        hidden.Add(phone);
        hidden.Add(phoneLight.gameObject);
        if (maria != null) hidden.Add(maria.gameObject);
        if (heldShoes != null) hidden.Add(heldShoes);
        var hiddenObjects = new List<Object>(hidden);

        Set(morning, "rig", rig);
        Set(morning, "night", director);
        Set(morning, "fx", fx);
        Set(morning, "lighting", lighting);
        Set(morning, "ambience", ambience);
        Set(morning, "wallClock", wallClock);
        Set(morning, "phone", phoneUi);
        Set(morning, "envelopes", envelopeUi);
        Set(morning, "wakeCamera", wakeCamera);
        Set(morning, "wakeLookTarget", wakeLook);
        Set(morning, "standPoint", standPoint);
        SetArray(morning, "hideInMorning", hiddenObjects.ToArray());
        Set(morning, "envelopeSpot", envelopeSpot);
        Set(morning, "drawer", drawer);
        Set(morning, "drawerCamera", drawerCamera);
        Set(morning, "ghost", ghost);
        Set(morning, "ghostMorningPoint", ghostMorningPoint);
        Set(morning, "ghostCamera", ghostCamera);
        Set(morning, "doorSpot", doorSpot);
        Set(morning, "doorSource", doorSource);
        Set(morning, "doorOpenClip", Clip("Assets/_Project/Audio/SFX/door-opening.mp3"));
        Set(morning, "wakeLine", Dialogue("Mother_06_Wake"));
        Set(morning, "envelopesLine", Dialogue("Mother_07_Envelopes"));
        Set(morning, "ghostLine", Dialogue("Mother_08_GhostMorning"));
        Set(director, "morning", morning);
        Set(director, "father", father != null ? father.gameObject : null);
        Set(director, "maria", maria != null ? maria.gameObject : null);

        // ---------- The shop (Day 1 shift) ----------
        // A closed set floating high above the flat: no new scene, no Build Settings change,
        // and the day's stress and money simply carry over.
        var shopDirector = systems.gameObject.AddComponent<MotherShopDirector>();
        var registerUi = systems.gameObject.AddComponent<MotherRegisterUI>();
        Set(registerUi, "font", font);
        Set(registerUi, "keyClip", Clip(Folder + "/Audio/key_click.wav"));
        Set(phoneUi, "reelTickClip", Clip(Folder + "/Audio/reel_tick.wav"));
        Camera registerCamera = BuildShop(shopDirector, font, ghost);
        Set(shopDirector, "rig", rig);
        Set(shopDirector, "night", director);
        Set(shopDirector, "fx", fx);
        Set(shopDirector, "ambience", ambience);
        Set(shopDirector, "phone", phoneUi);
        Set(shopDirector, "register", registerUi);
        Set(shopDirector, "scanClip", Clip(Folder + "/Audio/scan_beep.wav"));
        Set(shopDirector, "tillClip", Clip(Folder + "/Audio/till_open.wav"));
        Set(shopDirector, "errorClip", Clip(Folder + "/Audio/error_buzz.wav"));
        Set(shopDirector, "winClip", Clip(Folder + "/Audio/slot_win.wav"));
        Set(shopDirector, "loseClip", Clip(Folder + "/Audio/slot_lose.wav"));
        Set(shopDirector, "breathClip", Clip(Folder + "/Audio/breath.wav"));
        Set(shopDirector, "shiftStart", Dialogue("Mother_09_ShiftStart"));
        Set(shopDirector, "shiftEnd", Dialogue("Mother_10_ShiftEnd"));
        Set(shopDirector, "sentHome", Dialogue("Mother_11_SentHome"));
        Set(shopDirector, "ghostAfterSpins", Dialogue("Mother_12_GhostSpins"));
        Set(shopDirector, "ghostNoSpins", Dialogue("Mother_13_GhostNoSpins"));
        Set(morning, "shop", shopDirector);

        // ---------- Evening: shopping, the way home, dinner ----------
        var choiceUi = systems.gameObject.AddComponent<MotherChoiceUI>();
        Set(choiceUi, "font", font);
        Set(choiceUi, "selectClip", Clip(Folder + "/Audio/key_click.wav"));
        var shopping = systems.gameObject.AddComponent<MotherShoppingDirector>();
        var wayHome = systems.gameObject.AddComponent<MotherWalkHomeDirector>();
        var dinner = systems.gameObject.AddComponent<MotherDinnerDirector>();
        Camera checkoutCamera = BuildShopping(shopping, rig, font);
        Camera walkCamera = BuildStreet(wayHome, font);

        // Dinner at the same table: Robert and Arthur on the other two chairs, food as good as the shopping was.
        float houseMariaHeight = ModelHeight("Assets/woman.fbx", 1.66f);
        if (houseMariaHeight <= 0.01f)
            houseMariaHeight = 1.66f;
        Bounds chairWest = BoundsOf(house, "Chair.001", new Bounds(new Vector3(-30.62f, 0.94f, 24.05f), new Vector3(1.28f, 1.88f, 1.28f)));
        Bounds chairNorth = BoundsOf(house, "Chair.004", new Bounds(new Vector3(-29.69f, 0.94f, 25.45f), new Vector3(1.28f, 1.88f, 1.28f)));
        Transform dinnerRoot = Empty("Dinner (evening)").transform;
        Transform SeatAt(string name, Bounds c)
        {
            Vector3 towards = Flat(table.center - c.center).normalized;
            Transform t = Empty(name, new Vector3(c.center.x, seatY, c.center.z) + towards * 0.05f).transform;
            t.rotation = Quaternion.LookRotation(towards);
            t.SetParent(dinnerRoot, true);
            return t;
        }
        Vector3 PlateAt(Bounds c)
        {
            Vector3 d = Flat(c.center - table.center).normalized;
            float reach = Mathf.Abs(d.x) * table.extents.x + Mathf.Abs(d.z) * table.extents.z;
            Vector3 p = table.center + d * (reach - 0.4f);
            p.y = table.max.y;
            return p;
        }
        Transform robertSeat = SeatAt("Robert seat (pelvis)", chairWest);
        Transform arthurSeat = SeatAt("Arthur seat (pelvis)", chairNorth);
        GameObject Seated(string name, string model, float scale, float height, Transform seatPoint)
        {
            MotherPose body = Character(name, model, scale, height);
            if (body == null)
                return null;
            body.transform.SetParent(dinnerRoot, true);
            body.transform.SetPositionAndRotation(seatPoint.position, seatPoint.rotation);
            Set(body, "initialPose", (int)MotherPosePreset.Sitting);
            var seated = body.gameObject.AddComponent<MotherSeated>();
            Set(seated, "seat", seatPoint);
            body.gameObject.SetActive(false);
            return body.gameObject;
        }
        GameObject robertDinner = Seated("Robert (dinner)", "Assets/man.fbx", 1.705f, 0f, robertSeat);
        GameObject arthurDinner = Seated("Arthur (dinner)", "Assets/boy.fbx", 1f, houseMariaHeight * 0.74f, arthurSeat);

        Material plateMat = Mat("Plate", new Color(0.9f, 0.88f, 0.82f), 0.6f);
        Material chicken = Mat("Food Chicken", new Color(0.62f, 0.4f, 0.2f), 0.4f);
        Material pepperRed = Mat("Food Pepper Red", new Color(0.7f, 0.15f, 0.1f), 0.6f);
        Material pepperYellow = Mat("Food Pepper Yellow", new Color(0.85f, 0.65f, 0.15f), 0.6f);
        Material salad = Mat("Food Salad", new Color(0.35f, 0.55f, 0.22f), 0.3f);
        Material breadCrust = Mat("Food Bread", new Color(0.7f, 0.5f, 0.28f), 0.2f);
        Material soup = Mat("Food Soup", new Color(0.66f, 0.55f, 0.32f), 0.7f);
        Material toast = Mat("Food Toast", new Color(0.82f, 0.7f, 0.5f), 0.2f);
        Material sausage = Mat("Food Sausage", new Color(0.6f, 0.3f, 0.25f), 0.5f);
        Material domeMetal = Mat("Plate Cover", new Color(0.6f, 0.6f, 0.62f), 0.8f, 0.8f);
        Material wrapper = Mat("Chocolate Wrapper", new Color(0.4f, 0.15f, 0.45f), 0.6f);
        Vector3 mariaPlatePos = PlateAt(chair);
        Vector3[] familyPlates = { PlateAt(chairWest), PlateAt(chairNorth), mariaPlatePos };

        GameObject goodFood = new GameObject("Dinner food (good)");
        goodFood.transform.SetParent(dinnerRoot, false);
        GameObject cheapFood = new GameObject("Dinner food (cheap)");
        cheapFood.transform.SetParent(dinnerRoot, false);
        for (int i = 0; i < familyPlates.Length; i++)
        {
            Vector3 p = familyPlates[i];
            if (i < 2)
            {
                Cylinder("Plate", goodFood.transform, p + Vector3.up * 0.015f, 0.46f, 0.03f, plateMat, false);
                Cylinder("Bowl", cheapFood.transform, p + Vector3.up * 0.05f, 0.34f, 0.1f, plateMat, false);
            }
            Box("Chicken", goodFood.transform, p + new Vector3(0.05f, 0.06f, 0.02f), new Vector3(0.18f, 0.07f, 0.12f), chicken, false);
            Primitive(PrimitiveType.Sphere, "Pepper", goodFood.transform, p + new Vector3(-0.09f, 0.06f, 0.06f), Vector3.one * 0.08f, pepperRed, false);
            Primitive(PrimitiveType.Sphere, "Pepper", goodFood.transform, p + new Vector3(-0.1f, 0.06f, -0.05f), Vector3.one * 0.07f, pepperYellow, false);
            Primitive(PrimitiveType.Sphere, "Salad", goodFood.transform, p + new Vector3(0.02f, 0.05f, -0.1f), new Vector3(0.14f, 0.05f, 0.1f), salad, false);
            Cylinder("Soup", cheapFood.transform, p + Vector3.up * 0.09f, 0.29f, 0.01f, soup, false);
            Box("Toast", cheapFood.transform, p + new Vector3(0.22f, 0.02f, 0.05f), new Vector3(0.13f, 0.02f, 0.13f), toast, false);
            Box("Sausage", cheapFood.transform, p + new Vector3(0.22f, 0.04f, -0.1f), new Vector3(0.12f, 0.035f, 0.035f), sausage, false);
        }
        Vector3 tableTop = new Vector3(table.center.x, table.max.y, table.center.z);
        Primitive(PrimitiveType.Sphere, "Bread loaf", goodFood.transform, tableTop + new Vector3(0.15f, 0.07f, -0.2f), new Vector3(0.32f, 0.15f, 0.2f), breadCrust, false);
        Cylinder("Salad bowl", goodFood.transform, tableTop + new Vector3(-0.2f, 0.05f, 0.15f), 0.3f, 0.1f, plateMat, false);
        Primitive(PrimitiveType.Sphere, "Salad", goodFood.transform, tableTop + new Vector3(-0.2f, 0.1f, 0.15f), new Vector3(0.26f, 0.08f, 0.26f), salad, false);
        Cylinder("Pot", cheapFood.transform, tableTop + new Vector3(0f, 0.12f, 0f), 0.36f, 0.24f, domeMetal, false);
        GameObject mariaPlate = Cylinder("Maria's plate", dinnerRoot, mariaPlatePos + Vector3.up * 0.015f, 0.46f, 0.03f, plateMat, false);
        GameObject coldPlate = new GameObject("Maria's cold plate (covered)");
        coldPlate.transform.SetParent(dinnerRoot, false);
        Cylinder("Plate", coldPlate.transform, mariaPlatePos + Vector3.up * 0.015f, 0.46f, 0.03f, plateMat, false);
        Primitive(PrimitiveType.Sphere, "Cover", coldPlate.transform, mariaPlatePos + Vector3.up * 0.02f, new Vector3(0.42f, 0.24f, 0.42f), domeMetal, false);
        Vector3 arthurPlate = PlateAt(chairNorth);
        GameObject treat = Box("Chocolate for Arthur", dinnerRoot, arthurPlate + Flat(table.center - arthurPlate).normalized * 0.32f + Vector3.up * 0.015f,
            new Vector3(0.17f, 0.025f, 0.08f), wrapper, false);
        foreach (GameObject go in new[] { goodFood, cheapFood, mariaPlate, coldPlate, treat })
            go.SetActive(false);

        Vector3 robertHead = robertSeat.position + Vector3.up * 1.0f;
        Vector3 arthurHead = arthurSeat.position + Vector3.up * 0.75f;
        Camera dinnerSeatCamera = MakeCamera("Cam Dinner (her chair)", seat.position + Vector3.up * 1.12f - toTable * 0.12f,
            Vector3.Lerp(robertHead, arthurHead, 0.35f) - Vector3.up * 0.2f, 58f);
        Camera dinnerDoorCamera = MakeCamera("Cam Dinner (front door)", frontFloor + frontIn * 1.1f + Vector3.up * 2.3f,
            new Vector3(table.center.x, 1.4f, table.center.z), 50f);

        var dinnerHidden = new List<Object>();
        if (father != null) dinnerHidden.Add(father.gameObject);
        if (maria != null) dinnerHidden.Add(maria.gameObject);
        if (heldShoes != null) dinnerHidden.Add(heldShoes);

        Set(shopping, "rig", rig);
        Set(shopping, "fx", fx);
        Set(shopping, "ambience", ambience);
        Set(shopping, "shop", shopDirector);
        Set(shopping, "choice", choiceUi);
        Set(shopping, "wayHome", wayHome);
        Set(shopping, "scanClip", Clip(Folder + "/Audio/scan_beep.wav"));
        Set(shopping, "tillClip", Clip(Folder + "/Audio/till_open.wav"));
        Set(shopping, "startLine", Dialogue("Mother_14_ShoppingStart"));
        Set(shopping, "shopAmbient", new Color(0.36f, 0.34f, 0.31f));
        Set(shopDirector, "shopping", shopping);
        Set(shopDirector, "shopAmbient", new Color(0.36f, 0.34f, 0.31f));

        Set(wayHome, "rig", rig);
        Set(wayHome, "fx", fx);
        Set(wayHome, "ambience", ambience);
        Set(wayHome, "shop", shopDirector);
        Set(wayHome, "phone", phoneUi);
        Set(wayHome, "dinner", dinner);
        Set(wayHome, "shopRoot", shopTransform != null ? shopTransform.gameObject : null);
        Set(wayHome, "startLine", Dialogue("Mother_15_WayHome"));
        SetArray(wayHome, "footsteps", ClipsIn("Assets/_Project/Audio/SFX/Footsteps - Essentials/Footsteps_Rock/Footsteps_Rock_Walk"));

        Set(dinner, "rig", rig);
        Set(dinner, "night", director);
        Set(dinner, "fx", fx);
        Set(dinner, "ambience", ambience);
        Set(dinner, "lighting", lighting);
        Set(dinner, "phone", phoneUi);
        Set(dinner, "choice", choiceUi);
        Set(dinner, "ghost", ghost);
        Set(dinner, "ghostPoint", ghostTablePoint);
        Set(dinner, "seatCamera", dinnerSeatCamera);
        Set(dinner, "doorCamera", dinnerDoorCamera);
        Set(dinner, "wideCamera", tableWide);
        Set(dinner, "robert", robertDinner);
        Set(dinner, "arthur", arthurDinner);
        Set(dinner, "goodFood", goodFood);
        Set(dinner, "cheapFood", cheapFood);
        Set(dinner, "treat", treat);
        Set(dinner, "mariaPlate", mariaPlate);
        Set(dinner, "coldPlate", coldPlate);
        SetArray(dinner, "hideAtDinner", dinnerHidden.ToArray());
        Set(dinner, "dinnerGood", Dialogue("Mother_16_DinnerGood"));
        Set(dinner, "dinnerCheap", Dialogue("Mother_17_DinnerCheap"));
        Set(dinner, "treatLine", Dialogue("Mother_18_Treat"));
        Set(dinner, "phoneAtTable", Dialogue("Mother_19_PhoneAtTable"));
        Set(dinner, "confess", Dialogue("Mother_20_Confess"));
        Set(dinner, "silent", Dialogue("Mother_21_Silent"));
        Set(dinner, "late", Dialogue("Mother_22_Late"));
        Set(dinner, "ghostEvening", Dialogue("Mother_23_GhostEvening"));
        Set(dinner, "ghostLate", Dialogue("Mother_24_GhostLate"));

        Set(director, "shopping", shopping);
        Set(director, "wayHome", wayHome);
        Set(director, "dinner", dinner);

        // ---------- Wire the rig ----------
        Set(rig, "story", (int)StoryId.Mother);
        Set(rig, "controlLocker", locker);
        Set(rig, "gameplayCamera", gameplayCamera);
        Set(rig, "spawnPoint", spawn.transform);
        spawn.transform.rotation = Quaternion.LookRotation(Flat(couchCenter - spawn.transform.position));
        SetArray(rig, "managedCameras", new Object[] { gameplayCamera, introCamera, drawerCamera, turnCamera, tableWide, tableMother, tableGhost, wakeCamera, ghostCamera, registerCamera,
            checkoutCamera, walkCamera, dinnerSeatCamera, dinnerDoorCamera });

        // ---------- Wire systems ----------
        Set(lighting, "ownedRoot", root);
        SetArray(lighting, "flickerLights", new Object[] { hoodLight });
        Set(noise, "player", player.GetComponent<CharacterController>());
        Set(noise, "father", father != null ? father.GetComponent<MotherSleepingFather>() : null);
        Set(noise, "fx", fx);
        Set(noise, "ambience", ambience);
        SetArray(noise, "footsteps", ClipsIn("Assets/_Project/Audio/SFX/Footsteps - Essentials/Footsteps_Wood/Footsteps_Wood_Walk"));

        Set(director, "rig", rig);
        Set(director, "fx", fx);
        Set(director, "lighting", lighting);
        Set(director, "ambience", ambience);
        Set(director, "noise", noise);
        Set(director, "wallClock", wallClock);
        Set(director, "introCamera", introCamera);
        Set(director, "introCameraEnd", introEnd);
        Set(director, "frontDoor", doorRig);
        Set(director, "hallwayLight", hallwayLight);
        Set(director, "hallwayIntensity", 4.5f);
        Set(director, "motherModel", maria);
        Set(director, "doorwayPoint", doorwayPoint);
        Set(director, "entryEndPoint", entryEnd);
        Set(director, "heldShoes", heldShoes);
        Set(director, "doorSource", doorSource);
        Set(director, "doorOpenClip", Clip("Assets/_Project/Audio/SFX/door-opening.mp3"));
        Set(director, "doorCloseClip", Clip(Folder + "/Audio/door_close_soft.wav"));
        Set(director, "drawer", drawer);
        Set(director, "drawerCamera", drawerCamera);
        Set(director, "ghost", ghost);
        Set(director, "ghostAppearPoint", ghostAppearPoint);
        Set(director, "ghostTablePoint", ghostTablePoint);
        Set(director, "turnCamera", turnCamera);
        Set(director, "ghostAppearClip", Clip(Folder + "/Audio/ghost_appear.wav"));
        Set(director, "motherSeat", seat);
        Set(director, "tableWideCamera", tableWide);
        Set(director, "tableMotherCamera", tableMother);
        Set(director, "tableGhostCamera", tableGhost);
        Set(director, "drawerLine", Dialogue("Mother_01_Drawer"));
        Set(director, "ghostFirstLine", Dialogue("Mother_02_GhostFirstLine"));
        Set(director, "ghostReveal", Dialogue("Mother_03_GhostReveal"));
        Set(director, "tableTalk", Dialogue("Mother_04_Table"));
        Set(director, "ending", Dialogue("Mother_05_End"));

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("Mother night scene built in Demo Kiko. Press Play.", root);
        EditorUtility.DisplayDialog("Mother - night scene", "Done. Demo Kiko is saved.\nPress Play to run the night scene.", "OK");
    }

    // ================= checkpoints =================

    [MenuItem("Tools/The Visitor/Mother/Play from: Night (full)", false, 20)]
    private static void PlayFromNight() => PlayFrom(MotherCheckpoint.Night);

    [MenuItem("Tools/The Visitor/Mother/Play from: Morning", false, 21)]
    private static void PlayFromMorning() => PlayFrom(MotherCheckpoint.Morning);

    [MenuItem("Tools/The Visitor/Mother/Play from: Shop", false, 22)]
    private static void PlayFromShop() => PlayFrom(MotherCheckpoint.Shop);

    [MenuItem("Tools/The Visitor/Mother/Play from: Shopping", false, 23)]
    private static void PlayFromShopping() => PlayFrom(MotherCheckpoint.Shopping);

    [MenuItem("Tools/The Visitor/Mother/Play from: Way home", false, 24)]
    private static void PlayFromWayHome() => PlayFrom(MotherCheckpoint.WayHome);

    [MenuItem("Tools/The Visitor/Mother/Play from: Dinner", false, 25)]
    private static void PlayFromDinner() => PlayFrom(MotherCheckpoint.Dinner);

    /// <summary>Sets the start checkpoint on the night director in Demo Kiko and presses Play.
    /// The choice stays until another one is picked (visible in the Inspector as "Start From").</summary>
    private static void PlayFrom(MotherCheckpoint checkpoint)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Mother", "Stop Play mode first (Ctrl+P).", "OK");
            return;
        }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorUtility.DisplayDialog("Mother", "Open Demo Kiko to play the mother's story?", "Open", "Cancel"))
                return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        MotherNightDirector director = Object.FindObjectOfType<MotherNightDirector>(true);
        if (director == null)
        {
            EditorUtility.DisplayDialog("Mother", "MOTHER_NIGHT not found. Run 'Build night scene in Demo Kiko' first.", "OK");
            return;
        }
        Set(director, "startFrom", (int)checkpoint);
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        EditorSceneManager.SaveScene(director.gameObject.scene);
        EditorApplication.EnterPlaymode();
    }

    // ================= helpers =================

    private static List<Transform> AllTransforms(Scene scene)
    {
        var result = new List<Transform>();
        foreach (GameObject go in scene.GetRootGameObjects())
            result.AddRange(go.GetComponentsInChildren<Transform>(true));
        return result;
    }

    private static Transform Child(Transform parent, string name)
    {
        return parent != null ? FindDeep(parent, name) : null;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    private static Bounds BoundsOf(Transform house, string name, Bounds fallback)
    {
        Transform t = Child(house, name);
        if (t == null)
        {
            // Someone may have pulled the piece out of the house model into the scene root.
            GameObject loose = GameObject.Find(name);
            if (loose != null)
                t = loose.transform;
        }
        if (t == null)
        {
            Debug.LogWarning($"Mother setup: '{name}' not found in the house model, using a fallback position.");
            return fallback;
        }
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return fallback;
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v : Vector3.forward;
    }

    private static GameObject Empty(string name, Vector3? position = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        if (position.HasValue)
            go.transform.position = position.Value;
        return go;
    }

    private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collider = true)
    {
        return Primitive(PrimitiveType.Cube, name, parent, position, size, material, collider);
    }

    private static GameObject Cylinder(string name, Transform parent, Vector3 position, float diameter, float height, Material material, bool collider = true)
    {
        GameObject go = Primitive(PrimitiveType.Cylinder, name, parent, position, new Vector3(diameter, height * 0.5f, diameter), material, collider);
        return go;
    }

    private static GameObject Sphere(string name, Transform parent, Vector3 worldPosition, float diameter, Material material)
    {
        GameObject go = Primitive(PrimitiveType.Sphere, name, null, worldPosition, Vector3.one * diameter, material, false);
        go.transform.SetParent(parent, true);
        return go;
    }

    /// <summary>Parent == root means world position; any other parent means local position.</summary>
    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!collider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        if (parent == null || parent == root)
        {
            go.transform.SetParent(root, false);
            go.transform.position = position;
        }
        else
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
        }
        go.transform.localScale = size;
        Renderer renderer = go.GetComponent<Renderer>();
        if (material != null)
            renderer.sharedMaterial = material;
        else
            Object.DestroyImmediate(renderer);
        return go;
    }

    private static Transform Hand(string name, Transform clock, float length, float width, float depth, Material material)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(clock, false);
        pivot.localPosition = new Vector3(0f, 0f, depth);
        Box("Blade", pivot, new Vector3(0f, length * 0.4f, 0f), new Vector3(width, length, 0.008f), material, false);
        return pivot;
    }

    private static void Label(string text, Transform envelope, TMP_FontAsset font)
    {
        var go = new GameObject("Label " + text, typeof(RectTransform));
        go.transform.SetParent(envelope.parent, false);
        go.transform.localPosition = envelope.localPosition + new Vector3(0f, 0.007f, 0f);
        // Text faces up out of the drawer, its top edge towards the wall, so it reads correctly from the room side.
        go.transform.localRotation = envelope.localRotation * Quaternion.LookRotation(Vector3.down, Vector3.back);
        var tmp = go.AddComponent<TextMeshPro>();
        if (font != null)
            tmp.font = font;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.12f, 0.1f, 0.1f);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 0.5f;
        tmp.fontStyle = FontStyles.Bold;
        ((RectTransform)go.transform).sizeDelta = new Vector2(envelope.localScale.x * 0.8f, 0.08f);
    }

    private static Light MakeLight(string name, Vector3 position, LightType type, Color color, float intensity, float range)
    {
        GameObject go = Empty(name, position);
        var light = go.AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private static Camera MakeCamera(string name, Vector3 position, Vector3 lookAt, float fov)
    {
        GameObject go = Empty(name, position);
        go.transform.rotation = Quaternion.LookRotation(lookAt - position);
        var camera = go.AddComponent<Camera>();
        camera.fieldOfView = fov;
        camera.nearClipPlane = 0.05f;
        camera.enabled = false;
        var listener = go.AddComponent<AudioListener>();
        listener.enabled = false;
        return camera;
    }

    private static AudioSource AddSource(GameObject go, AudioClip clip, float spatial, float minDistance, float maxDistance)
    {
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.spatialBlend = spatial;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        return source;
    }

    /// <summary>Builds the shop set: counter with register and belt, shelves full of goods, fridges, lights,
    /// customers, the boss and the cashier camera. Returns the camera.</summary>
    private static Camera BuildShop(MotherShopDirector director, TMP_FontAsset font, MotherGhost ghost)
    {
        var shop = new GameObject(ShopRootName).transform;
        shop.position = new Vector3(-30f, 120f, 20f);
        shopTransform = shop;
        shopCustomers.Clear();
        Vector3 W(float x, float y, float z) => shop.TransformPoint(new Vector3(x, y, z));

        // Same hand-painted, worn look as the flat: the house's own textures (tiles, dark wood),
        // muted colours, warm and slightly dim light. No clean white supermarket.
        Material floor = MatTex("Shop Floor", new Color(0.85f, 0.82f, 0.75f), 0.25f, HouseTextures + "floor_basement.png", new Vector2(5f, 4f));
        Material wall = MatTex("Shop Wall", new Color(0.8f, 0.82f, 0.72f), 0.1f, HouseTextures + "floor_basement.png", new Vector2(5f, 1.6f));
        Material brand = Mat("Shop Brand", new Color(0.2f, 0.36f, 0.25f), 0.2f);
        Material counter = MatTex("Shop Counter", new Color(0.55f, 0.72f, 0.58f), 0.3f, HouseTextures + "wood.png", new Vector2(2f, 1f));
        Material belt = Mat("Shop Belt", new Color(0.06f, 0.06f, 0.07f), 0.2f);
        Material shelf = MatTex("Shop Shelf", new Color(0.85f, 0.78f, 0.7f), 0.25f, HouseTextures + "wood.png", new Vector2(1f, 3f));
        Material panel = Mat("Shop Light Panel", new Color(0.95f, 0.9f, 0.78f), 0.2f, 0f, new Color(1f, 0.9f, 0.72f) * 1.1f);
        Material screen = Mat("Register Screen", new Color(0.05f, 0.2f, 0.1f), 0.8f, 0f, new Color(0.15f, 0.65f, 0.3f));
        Material glassDoor = Mat("Shop Door Glass", new Color(0.6f, 0.75f, 0.85f), 0.95f, 0f, new Color(0.55f, 0.7f, 0.8f) * 0.8f);
        Material product = Mat("Shop Product", Color.white, 0.3f);
        var productColors = new List<Material>();
        Color[] palette =
        {
            new Color(0.66f, 0.26f, 0.22f), new Color(0.78f, 0.64f, 0.3f), new Color(0.3f, 0.45f, 0.6f), new Color(0.35f, 0.52f, 0.33f),
            new Color(0.82f, 0.8f, 0.72f), new Color(0.48f, 0.32f, 0.22f), new Color(0.74f, 0.47f, 0.25f), new Color(0.48f, 0.34f, 0.52f)
        };
        for (int i = 0; i < palette.Length; i++)
            productColors.Add(Mat("Shop Goods " + i, palette[i], 0.35f));

        // Room.
        Box("Floor", shop, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 12f), floor);
        Box("Ceiling", shop, new Vector3(0f, 4.65f, 0f), new Vector3(16f, 0.1f, 12f), wall, false);
        Box("Wall back", shop, new Vector3(0f, 2.3f, 6.05f), new Vector3(16f, 4.6f, 0.1f), wall);
        Box("Wall front", shop, new Vector3(0f, 2.3f, -6.05f), new Vector3(16f, 4.6f, 0.1f), wall);
        Box("Wall left", shop, new Vector3(-8.05f, 2.3f, 0f), new Vector3(0.1f, 4.6f, 12f), wall);
        Box("Wall right", shop, new Vector3(8.05f, 2.3f, 0f), new Vector3(0.1f, 4.6f, 12f), wall);
        Box("Brand stripe back", shop, new Vector3(0f, 3.7f, 5.99f), new Vector3(16f, 0.35f, 0.02f), brand, false);
        Box("Brand stripe left", shop, new Vector3(-7.99f, 3.7f, 0f), new Vector3(0.02f, 0.35f, 12f), brand, false);
        Box("Brand stripe right", shop, new Vector3(7.99f, 3.7f, 0f), new Vector3(0.02f, 0.35f, 12f), brand, false);
        Box("Entrance doors", shop, new Vector3(-5.2f, 1.45f, -5.98f), new Vector3(2.6f, 2.9f, 0.04f), glassDoor, false);
        var sign = new GameObject("Shop sign", typeof(RectTransform));
        sign.transform.SetParent(shop, false);
        sign.transform.localPosition = new Vector3(0f, 4.15f, 5.97f);
        sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var signText = sign.AddComponent<TextMeshPro>();
        if (font != null) signText.font = font;
        signText.text = "FRESH MARKET";
        signText.fontSize = 6f;
        signText.alignment = TextAlignmentOptions.Center;
        signText.color = new Color(0.2f, 0.36f, 0.25f);
        ((RectTransform)sign.transform).sizeDelta = new Vector2(10f, 1f);

        // Back wall fridges.
        Box("Fridges", shop, new Vector3(0f, 1.3f, 5.55f), new Vector3(14f, 2.6f, 0.8f), Mat("Shop Fridge Body", new Color(0.36f, 0.4f, 0.37f), 0.35f));
        // Fridge fronts: dark cool interior with goods on shelves, metal door frames (no glowing white wall).
        Material fridgeInside = Mat("Shop Fridge Inside", new Color(0.16f, 0.2f, 0.21f), 0.6f, 0f, new Color(0.05f, 0.08f, 0.09f));
        Material fridgeFrame = Mat("Shop Fridge Frame", new Color(0.55f, 0.57f, 0.56f), 0.6f, 0.6f);
        Box("Fridges inside", shop, new Vector3(0f, 1.35f, 5.14f), new Vector3(13.6f, 2.2f, 0.02f), fridgeInside, false);
        var fridgeRng = new System.Random(21);
        foreach (float fy in new[] { 0.45f, 0.95f, 1.45f, 1.95f })
        {
            Box("Fridge shelf", shop, new Vector3(0f, fy, 5.08f), new Vector3(13.6f, 0.03f, 0.12f), fridgeFrame, false);
            float fx = -6.7f;
            while (fx < 6.6f)
            {
                float w = 0.14f + (float)fridgeRng.NextDouble() * 0.16f;
                float h = 0.14f + (float)fridgeRng.NextDouble() * 0.24f;
                if (fridgeRng.NextDouble() > 0.15)
                    Box("Fridge goods", shop, new Vector3(fx + w * 0.5f, fy + 0.015f + h * 0.5f, 5.08f), new Vector3(w, h, 0.1f),
                        productColors[fridgeRng.Next(productColors.Count)], false);
                fx += w + 0.05f;
            }
        }
        for (float fx = -6.8f; fx <= 6.81f; fx += 1.7f)
            Box("Fridge door frame", shop, new Vector3(fx, 1.35f, 5.03f), new Vector3(0.05f, 2.2f, 0.04f), fridgeFrame, false);
        Box("Fridge top frame", shop, new Vector3(0f, 2.46f, 5.03f), new Vector3(13.6f, 0.05f, 0.04f), fridgeFrame, false);
        Box("Fridge bottom frame", shop, new Vector3(0f, 0.25f, 5.03f), new Vector3(13.6f, 0.05f, 0.04f), fridgeFrame, false);

        // Shelving rows on both sides of the centre lane.
        var rng = new System.Random(7);
        foreach (float x in new[] { -5.6f, -3.2f, 3.2f, 5.6f })
        {
            Transform row = new GameObject("Shelf row " + x).transform;
            row.SetParent(shop, false);
            row.localPosition = new Vector3(x, 0f, 2.45f);
            Box("Base", row, new Vector3(0f, 0.08f, 0f), new Vector3(1f, 0.16f, 6.8f), shelf);
            Box("Back panel", row, new Vector3(0f, 1.25f, 0f), new Vector3(0.06f, 2.5f, 6.8f), shelf);
            foreach (float y in new[] { 0.55f, 1.15f, 1.75f, 2.35f })
            {
                Box("Board", row, new Vector3(0f, y, 0f), new Vector3(1f, 0.04f, 6.8f), shelf, false);
                foreach (float side in new[] { -0.27f, 0.27f })
                {
                    float z = -3.25f;
                    while (z < 3.2f)
                    {
                        float w = 0.18f + (float)rng.NextDouble() * 0.2f;
                        float h = 0.16f + (float)rng.NextDouble() * 0.3f;
                        if (rng.NextDouble() > 0.12)
                            Box("Goods", row, new Vector3(side, y + 0.02f + h * 0.5f, z + w * 0.5f), new Vector3(0.36f, h, w),
                                productColors[rng.Next(productColors.Count)], false);
                        z += w + 0.04f;
                    }
                }
            }
        }

        // Checkout counter (customer side +z, cashier side -z).
        Box("Counter", shop, new Vector3(0f, 0.68f, -3f), new Vector3(3.8f, 1.36f, 1.05f), counter);
        Box("Belt", shop, new Vector3(-0.45f, 1.375f, -2.95f), new Vector3(2.7f, 0.03f, 0.62f), belt, false);
        Box("Register", shop, new Vector3(1.35f, 1.5f, -3.15f), new Vector3(0.62f, 0.26f, 0.52f), counter, false);
        GameObject registerScreen = Box("Register screen", shop, new Vector3(1.35f, 1.83f, -3.3f), new Vector3(0.5f, 0.34f, 0.04f), screen, false);
        registerScreen.transform.localRotation = Quaternion.Euler(-15f, 180f, 0f);
        Box("Card terminal", shop, new Vector3(1.4f, 1.42f, -2.62f), new Vector3(0.14f, 0.08f, 0.22f), belt, false);
        Transform conveyorStart = new GameObject("Belt start").transform;
        conveyorStart.SetParent(shop, false);
        conveyorStart.localPosition = new Vector3(-1.6f, 1.39f, -2.95f);
        Transform conveyorEnd = new GameObject("Belt end").transform;
        conveyorEnd.SetParent(shop, false);
        conveyorEnd.localPosition = new Vector3(0.7f, 1.39f, -2.95f);
        var items = new List<Object>();
        for (int i = 0; i < 6; i++)
        {
            GameObject item = Box("Belt item " + i, shop, conveyorStart.localPosition, Vector3.one * 0.2f, product, false);
            item.SetActive(false);
            items.Add(item.transform);
        }

        // Lights.
        foreach (Vector2 p in new[] { new Vector2(-4f, -2.5f), new Vector2(4f, -2.5f), new Vector2(-4f, 2.5f), new Vector2(4f, 2.5f), new Vector2(0f, 0f) })
            Box("Light panel", shop, new Vector3(p.x, 4.58f, p.y), new Vector3(1.6f, 0.04f, 0.5f), panel, false);
        foreach (Vector3 p in new[] { new Vector3(-4f, 4.1f, -1.5f), new Vector3(4f, 4.1f, -1.5f), new Vector3(-4f, 4.1f, 3f), new Vector3(4f, 4.1f, 3f) })
        {
            Light l = MakeLight("Shop light", W(p.x, p.y, p.z), LightType.Point, new Color(1f, 0.88f, 0.72f), 4.6f, 12f);
            l.transform.SetParent(shop, true);
        }
        Light counterLight = MakeLight("Counter light", W(0.3f, 4.2f, -2.6f), LightType.Spot, new Color(1f, 0.9f, 0.76f), 7.5f, 8f);
        counterLight.spotAngle = 80f;
        counterLight.shadows = LightShadows.Soft;
        counterLight.transform.rotation = Quaternion.LookRotation(Vector3.down);
        counterLight.transform.SetParent(shop, true);

        // People. Customers and the boss use CityPeople characters that are NOT the family
        // (woman.fbx = casual_Female_K = Maria, man.fbx = casual_Male_K = Robert, boy.fbx = Arthur).
        float mariaHeight = ModelHeight("Assets/woman.fbx", 1.66f);
        if (mariaHeight <= 0.01f)
            mariaHeight = 1.66f;
        const string People = "Assets/_Project/ThirdParty/DenysAlmaral/CityPeople/Prefabs/";
        var customers = new List<Object>();
        foreach ((string label, string model, float height) in new[]
                 {
                     ("Customer - woman in a coat", People + "city/casual_Female_G.prefab", 1.0f),
                     ("Customer - old lady", People + "elder/elder_Female_A.prefab", 0.95f),
                     ("Customer - policewoman", People + "professions/police_Female_A.prefab", 1.01f),
                     ("Customer - builder", People + "worker_Male_constructor_B.prefab", 1.08f),
                     ("Customer - doctor", People + "professions/Doctor_Male_B.prefab", 1.07f),
                     ("Customer - girl", People + "disabilities/prostheticLeg_girl.prefab", 0.8f),
                 })
        {
            MotherPose c = Character(label, model, 1f, mariaHeight * height);
            if (c == null)
                continue;
            c.transform.SetParent(shop, true);
            c.transform.position = W(0.3f, 0f, 5f);
            Set(c, "initialPose", (int)MotherPosePreset.Standing);
            c.gameObject.SetActive(false);   // the shift (or the shopping) shows them one at a time
            customers.Add(c);
            shopCustomers.Add(c);
        }

        // The boss: a different man from Robert, with a clipboard, walking his rounds.
        Transform Point(string name, float x, float z, Vector3 face)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(shop, false);
            t.localPosition = new Vector3(x, 0f, z);
            t.localRotation = Quaternion.LookRotation(face);
            return t;
        }
        Vector3 towardsTill = new Vector3(0.4f, 0f, -4.15f) - new Vector3(2.1f, 0f, -1.3f);
        Transform bossStart = Point("Boss start", 2.1f, -1.3f, towardsTill);
        Transform bossScold = Point("Boss at counter", 2.25f, -1.85f, new Vector3(0.4f, 0f, -4.15f) - new Vector3(2.25f, 0f, -1.85f));
        var bossRoute = new (Transform point, float dwell, MotherPosePreset pose)[]
        {
            (Point("Boss route - watch till", 2.1f, -1.3f, towardsTill), 6f, MotherPosePreset.Standing),
            (Point("Boss route - fridges", 2.0f, 4.35f, Vector3.forward), 6f, MotherPosePreset.StandingCountingCoins),
            (Point("Boss route - lane", 2.0f, -1.3f, Vector3.back), 0f, MotherPosePreset.Standing),
            (Point("Boss route - aisle mouth", 4.4f, -1.6f, Vector3.forward), 0f, MotherPosePreset.Standing),
            (Point("Boss route - restock right", 4.4f, 0.9f, Vector3.right), 7f, MotherPosePreset.StandingCountingCoins),
            (Point("Boss route - restock left", 4.4f, 3.7f, Vector3.left), 6f, MotherPosePreset.StandingCountingCoins),
            (Point("Boss route - aisle out", 4.4f, -1.6f, Vector3.back), 0f, MotherPosePreset.Standing),
        };
        MotherPose boss = Character("Boss (Mr. Novak)", People + "city/casual_Male_G.prefab", 1f, mariaHeight * 1.08f);
        if (boss != null)
        {
            boss.transform.SetParent(shop, true);
            boss.transform.SetPositionAndRotation(bossStart.position, bossStart.rotation);
            Set(boss, "initialPose", (int)MotherPosePreset.Standing);
            MotherShopBoss walker = boss.gameObject.AddComponent<MotherShopBoss>();
            Set(walker, "startPoint", bossStart);
            Set(walker, "scoldPoint", bossScold);
            var so = new SerializedObject(walker);
            SerializedProperty routeProperty = so.FindProperty("route");
            routeProperty.arraySize = bossRoute.Length;
            for (int i = 0; i < bossRoute.Length; i++)
            {
                SerializedProperty element = routeProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("point").objectReferenceValue = bossRoute[i].point;
                element.FindPropertyRelative("dwell").floatValue = bossRoute[i].dwell;
                element.FindPropertyRelative("pose").intValue = (int)bossRoute[i].pose;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Set(director, "boss", walker);

            Transform bossHand = FindDeep(boss.transform, "bip R Hand");
            if (bossHand != null)
            {
                var clipboard = new GameObject("Boss clipboard");
                clipboard.transform.SetParent(shop, false);
                Material board = Mat("Clipboard Board", new Color(0.45f, 0.3f, 0.18f), 0.3f);
                Material paperWhite = Mat("Clipboard Paper", new Color(0.95f, 0.95f, 0.92f), 0.1f);
                Box("Board", clipboard.transform, new Vector3(0f, -0.17f, 0f), new Vector3(0.02f, 0.32f, 0.23f), board, false);
                Box("Paper", clipboard.transform, new Vector3(0.012f, -0.18f, 0f), new Vector3(0.004f, 0.27f, 0.2f), paperWhite, false);
                Box("Clip", clipboard.transform, new Vector3(0.01f, -0.02f, 0f), new Vector3(0.025f, 0.03f, 0.08f), board, false);
                var held = clipboard.AddComponent<MotherHeldItem>();
                Set(held, "pose", boss);
                Set(held, "bone", bossHand);
                Set(held, "drop", 0.02f);
                Set(held, "sideOffset", 0.04f);
            }
        }
        Transform entry = new GameObject("Customer entry").transform;
        entry.SetParent(shop, false);
        entry.localPosition = new Vector3(0.3f, 0f, 5f);
        Transform counterSpot = new GameObject("Customer at counter").transform;
        counterSpot.SetParent(shop, false);
        counterSpot.localPosition = new Vector3(0f, 0f, -1.95f);
        counterSpot.localRotation = Quaternion.LookRotation(Vector3.back);
        Transform exit = new GameObject("Customer exit").transform;
        exit.SetParent(shop, false);
        exit.localPosition = new Vector3(-4.3f, 0f, -1.5f);
        Transform ghostPoint = new GameObject("Ghost shop point").transform;
        ghostPoint.SetParent(shop, false);
        ghostPoint.localPosition = new Vector3(-1.3f, 1.57f, -1.4f);

        var ambienceSource = AddSource(shop.gameObject, Clip(Folder + "/Audio/shop_ambience_loop.wav"), 0f, 1f, 50f);
        ambienceSource.loop = true;

        // Cashier's view: behind the counter, looking at the customer.
        Camera camera = MakeCamera("Cam Register", W(0.4f, 2.45f, -4.15f), W(0.2f, 1.7f, -1.5f), 60f);
        camera.transform.SetParent(shop, true);

        Set(director, "shopRoot", shop.gameObject);
        Set(director, "registerCamera", camera);
        Set(director, "shopAmbienceSource", ambienceSource);
        SetArray(director, "customers", customers.ToArray());
        Set(director, "customerEntry", entry);
        Set(director, "customerCounter", counterSpot);
        Set(director, "customerExit", exit);
        SetArray(director, "conveyorItems", items.ToArray());
        Set(director, "conveyorStart", conveyorStart);
        Set(director, "conveyorEnd", conveyorEnd);
        Set(director, "ghost", ghost);
        Set(director, "ghostShopPoint", ghostPoint);

        shop.gameObject.SetActive(false);
        return camera;
    }

    // ================= evening: shopping, the way home =================

    /// <summary>Shelf spots for the shopping list, the register as a customer, a cashier and the start point
    /// at the shop door. Returns the checkout camera.</summary>
    private static Camera BuildShopping(MotherShoppingDirector shopping, StoryPlayerRig rig, TMP_FontAsset font)
    {
        Transform shop = shopTransform;
        // BuildShop leaves the shop switched off. TextMeshPro must not be added to an inactive object
        // (its Awake would not run and setting the text throws), so switch it on while building.
        shop.gameObject.SetActive(true);
        Vector3 W(float x, float y, float z) => shop.TransformPoint(new Vector3(x, y, z));
        float mariaHeight = ModelHeight("Assets/woman.fbx", 1.66f);
        if (mariaHeight <= 0.01f)
            mariaHeight = 1.66f;

        Material board = MatTex("Shelf Sign Board", new Color(0.35f, 0.3f, 0.25f), 0.2f, HouseTextures + "wood.png", Vector2.one);
        Material candy = Mat("Candy Stand", new Color(0.55f, 0.24f, 0.22f), 0.3f);
        Box("Candy stand", shop, new Vector3(-2.55f, 0.6f, -2.05f), new Vector3(0.7f, 1.2f, 0.45f), candy);

        var spots = new List<Object>();
        (string label, Vector3 position, Vector3 normal)[] shelves =
        {
            ("BREAD", new Vector3(-2.66f, 1.3f, 0.6f), Vector3.right),
            ("VEGETABLES", new Vector3(2.66f, 1.3f, 1.4f), Vector3.left),
            // Fridges: only the part between the shelf rows (x -2.7 .. 2.7) is reachable.
            ("MILK", new Vector3(-1.95f, 1.3f, 4.98f), Vector3.back),
            ("EGGS", new Vector3(-0.45f, 1.3f, 4.98f), Vector3.back),
            ("MEAT", new Vector3(1.05f, 1.3f, 4.98f), Vector3.back),
            ("SWEETS", new Vector3(-2.55f, 1.25f, -1.8f), Vector3.forward),
        };
        foreach ((string label, Vector3 position, Vector3 normal) in shelves)
        {
            var spotObject = new GameObject("Shopping spot - " + label);
            spotObject.transform.SetParent(shop, false);
            spotObject.transform.localPosition = position;
            spotObject.transform.localRotation = Quaternion.LookRotation(normal);
            var collider = spotObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.0f, 0.8f, 0.14f);
            var spot = spotObject.AddComponent<MotherActionInteractable>();
            Set(spot, "playerRig", rig);
            Set(spot, "focusPoint", spotObject.transform);
            Set(spot, "prompt", "E - " + label[0] + label.Substring(1).ToLowerInvariant());
            Set(spot, "interactionDistance", 2.8f);
            Set(spot, "minFacingDot", 0.85f);
            Set(spot, "frontHalfWidth", 0.6f);
            spots.Add(spot);

            // Price-board style sign above the spot, readable from the aisle.
            GameObject signBoard = Box("Sign " + label, shop, position + Vector3.up * 0.62f + normal * 0.02f, Vector3.one, board, false);
            signBoard.transform.localRotation = Quaternion.LookRotation(normal);
            signBoard.transform.localScale = new Vector3(1.05f, 0.26f, 0.03f);
            var signObject = new GameObject("Sign text " + label, typeof(RectTransform));
            signObject.transform.SetParent(shop, false);
            signObject.transform.localPosition = position + Vector3.up * 0.62f + normal * 0.04f;
            signObject.transform.localRotation = Quaternion.LookRotation(-normal);
            var text = signObject.AddComponent<TextMeshPro>();
            if (font != null) text.font = font;
            text.text = label;
            text.fontSize = 1.6f;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.95f, 0.9f, 0.75f);
            ((RectTransform)signObject.transform).sizeDelta = new Vector2(1.2f, 0.25f);
        }

        var payObject = new GameObject("Shopping spot - PAY");
        payObject.transform.SetParent(shop, false);
        payObject.transform.localPosition = new Vector3(0.9f, 1.5f, -2.42f);
        payObject.transform.localRotation = Quaternion.LookRotation(Vector3.forward);
        var payCollider = payObject.AddComponent<BoxCollider>();
        payCollider.size = new Vector3(1.6f, 0.5f, 0.14f);
        var pay = payObject.AddComponent<MotherActionInteractable>();
        Set(pay, "playerRig", rig);
        Set(pay, "focusPoint", payObject.transform);
        Set(pay, "prompt", "E - Pay and go home");
        Set(pay, "interactionDistance", 3.6f);

        // A colleague now sits at register two.
        const string People = "Assets/_Project/ThirdParty/DenysAlmaral/CityPeople/";
        MotherPose cashier = Character("Cashier (Jana)", People + "Prefabs/city/casual_Female_G.prefab", 1f, mariaHeight * 0.98f);
        if (cashier != null)
        {
            cashier.transform.SetParent(shop, true);
            cashier.transform.SetPositionAndRotation(W(0.45f, 0f, -4.05f), shop.rotation);
            Set(cashier, "initialPose", (int)MotherPosePreset.Standing);
            var palette = AssetDatabase.LoadAssetAtPath<Material>(People + "Materials/people_pal_s7.mat");
            foreach (MonoBehaviour behaviour in cashier.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null && behaviour.GetType().Name == "CityPeople" && palette != null)
                    Set(behaviour, "PaletteOverride", palette);
            cashier.gameObject.SetActive(false);
        }

        Transform start = new GameObject("Shopping start (door)").transform;
        start.SetParent(shop, false);
        start.localPosition = new Vector3(-5.2f, 1.7f, -4.6f);
        start.localRotation = Quaternion.LookRotation(Vector3.forward);

        Camera checkout = MakeCamera("Cam Checkout", W(0.9f, 2.35f, -1.35f), W(0.45f, 2.05f, -4.05f), 55f);
        checkout.transform.SetParent(shop, true);

        SetArray(shopping, "shelfSpots", spots.ToArray());
        Set(shopping, "checkoutSpot", pay);
        Set(shopping, "checkoutCamera", checkout);
        Set(shopping, "cashier", cashier != null ? cashier.gameObject : null);
        Set(shopping, "playerStart", start);
        Set(shopping, "shopRoot", shop.gameObject);

        // While she shops: nobody queues at the till, two other shoppers stand at the shelves, apart.
        var hidden = new List<Object>();
        foreach (MotherPose c in shopCustomers)
            if (c != null)
                hidden.Add(c.gameObject);
        SetArray(shopping, "hideWhileShopping", hidden.ToArray());
        var browsers = new List<Object>();
        var browseSpots = new List<Object>();
        (string who, Vector3 position, Vector3 facing)[] shoppers =
        {
            ("old lady", new Vector3(-4.4f, 0f, 1.2f), Vector3.left),
            ("policewoman", new Vector3(-4.4f, 0f, 4.0f), Vector3.right),
        };
        foreach ((string who, Vector3 position, Vector3 facing) in shoppers)
        {
            MotherPose c = shopCustomers.Find(p => p != null && p.name.Contains(who));
            if (c == null)
                continue;
            Transform spot = new GameObject("Shopper spot - " + who).transform;
            spot.SetParent(shop, false);
            spot.localPosition = position;
            spot.localRotation = Quaternion.LookRotation(facing);
            browsers.Add(c);
            browseSpots.Add(spot);
        }
        SetArray(shopping, "browsers", browsers.ToArray());
        SetArray(shopping, "browseSpots", browseSpots.ToArray());
        shop.gameObject.SetActive(false);
        return checkout;
    }

    /// <summary>The street home: a closed set floating far from the flat. Panel blocks on one side, family houses
    /// behind fences on the other, street lamps, a LUCKY SPINS billboard, and Maria's house at the end.
    /// Built in metres; the root is scaled so people and doors match the flat. Returns the walking camera.</summary>
    private static Camera BuildStreet(MotherWalkHomeDirector walk, TMP_FontAsset font)
    {
        float mariaHeight = ModelHeight("Assets/woman.fbx", 1.66f);
        if (mariaHeight <= 0.01f)
            mariaHeight = 1.66f;
        float scale = Mathf.Clamp(mariaHeight / 1.68f, 0.8f, 2.5f);
        var street = new GameObject(StreetRootName).transform;
        street.position = new Vector3(60f, 120f, 20f);
        street.localScale = Vector3.one * scale;

        Material asphalt = MatTex("Street Asphalt", new Color(0.3f, 0.3f, 0.3f), 0.15f, HouseTextures + "floor_basement.png", new Vector2(3f, 25f));
        Material pavement = MatTex("Street Pavement", new Color(0.75f, 0.72f, 0.65f), 0.1f, HouseTextures + "floor_basement.png", new Vector2(1.5f, 30f));
        Material curbStone = Mat("Street Curb", new Color(0.52f, 0.5f, 0.47f), 0.1f);
        Material grass = Mat("Street Grass", new Color(0.25f, 0.3f, 0.19f), 0.05f);
        Material line = Mat("Street Line", new Color(0.78f, 0.76f, 0.68f), 0.1f);
        Material fenceWood = MatTex("Street Fence Wood", new Color(0.78f, 0.7f, 0.6f), 0.15f, HouseTextures + "wood.png", Vector2.one);
        Material bark = MatTex("Tree Bark", new Color(0.65f, 0.55f, 0.45f), 0.05f, HouseTextures + "wood.png", new Vector2(1f, 2f));
        Material leaves = Mat("Tree Leaves", new Color(0.23f, 0.31f, 0.17f), 0.05f);
        Material roof = MatTex("Roof Tiles", new Color(0.5f, 0.28f, 0.22f), 0.1f, HouseTextures + "floor_basement.png", new Vector2(4f, 2f));
        Material windowLit = Mat("Window Lit", new Color(0.85f, 0.7f, 0.45f), 0.6f, 0f, new Color(1f, 0.72f, 0.38f) * 1.3f);
        Material windowDark = Mat("Window Dark", new Color(0.13f, 0.15f, 0.18f), 0.85f);
        Material doorWood = MatTex("Street Door Wood", new Color(0.6f, 0.45f, 0.33f), 0.2f, HouseTextures + "wood.png", Vector2.one);
        Material lampMetal = Mat("Street Lamp Metal", new Color(0.12f, 0.13f, 0.14f), 0.5f, 0.6f);
        Material lampGlow = Mat("Street Lamp Glow", new Color(1f, 0.85f, 0.6f), 0.5f, 0f, new Color(1f, 0.78f, 0.45f) * 2.2f);
        Material houseWall = MatTex("Maria House Wall", new Color(0.78f, 0.72f, 0.6f), 0.1f, HouseTextures + "floor_basement.png", new Vector2(3f, 1.2f));
        Material billboardMat = Mat("Billboard Glow", new Color(0.3f, 0.08f, 0.35f), 0.4f, 0f, new Color(0.55f, 0.12f, 0.6f) * 1.2f);
        Color[] facadeColors =
        {
            new Color(0.66f, 0.6f, 0.5f), new Color(0.55f, 0.6f, 0.55f), new Color(0.7f, 0.64f, 0.56f),
            new Color(0.58f, 0.54f, 0.56f), new Color(0.64f, 0.56f, 0.45f)
        };
        var facades = new Material[facadeColors.Length];
        for (int i = 0; i < facades.Length; i++)
            facades[i] = MatTex("Street Facade " + i, facadeColors[i], 0.1f, HouseTextures + "floor_basement.png", new Vector2(4f, 3f));
        var rng = new System.Random(11);

        // Ground, road, pavements.
        Box("Ground", street, new Vector3(0f, -0.06f, 25f), new Vector3(140f, 0.1f, 140f), grass);
        Box("Road", street, new Vector3(0f, 0.01f, 18.5f), new Vector3(7f, 0.02f, 61f), asphalt);
        for (float z = -10f; z < 46f; z += 4f)
            Box("Lane mark", street, new Vector3(0f, 0.025f, z + 1f), new Vector3(0.14f, 0.01f, 1.8f), line, false);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(side > 0 ? "Pavement right" : "Pavement left", street, new Vector3(side * 5f, 0.075f, 18.5f), new Vector3(3f, 0.15f, 61f), pavement);
            Box("Curb", street, new Vector3(side * 3.55f, 0.09f, 18.5f), new Vector3(0.12f, 0.18f, 61f), curbStone);
        }
        Box("Pavement end", street, new Vector3(0f, 0.075f, 48.25f), new Vector3(13f, 0.15f, 2.5f), pavement);

        // Left: panel blocks (paneláky) with lit and dark windows.
        float zCursor = -9f;
        int block = 0;
        while (zCursor < 44f)
        {
            float width = 10f + (float)rng.NextDouble() * 4f;
            float height = 3f * (3 + rng.Next(0, 3)) + 0.6f;
            float zc = zCursor + width * 0.5f;
            Box("Panel block " + block, street, new Vector3(-12f, height * 0.5f, zc), new Vector3(10f, height, width), facades[block % facades.Length]);
            for (float wy = 1.7f; wy < height - 1f; wy += 3f)
            {
                for (float wz = zCursor + 1.3f; wz < zCursor + width - 0.8f; wz += 2.4f)
                {
                    bool lit = rng.NextDouble() < 0.4;
                    Box("Window", street, new Vector3(-6.97f, wy, wz), new Vector3(0.06f, 1.3f, 1.2f), lit ? windowLit : windowDark, false);
                }
            }
            Box("Entrance", street, new Vector3(-6.95f, 1.2f, zc), new Vector3(0.1f, 2.4f, 1.6f), doorWood, false);
            zCursor += width + 3f;
            block++;
        }

        // Right: small family houses behind wooden fences, gardens with trees.
        float zHouse = -8f;
        int houseIndex = 0;
        while (zHouse < 40f)
        {
            float width = 8f;
            float zc = zHouse + width * 0.5f;
            Box("House " + houseIndex, street, new Vector3(12f, 2.8f, zc), new Vector3(7f, 5.6f, width), facades[(houseIndex + 2) % facades.Length]);
            GameObject roofA = Box("Roof", street, new Vector3(10.2f, 6.6f, zc), new Vector3(4.4f, 0.2f, width + 0.6f), roof, false);
            roofA.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            GameObject roofB = Box("Roof", street, new Vector3(13.8f, 6.6f, zc), new Vector3(4.4f, 0.2f, width + 0.6f), roof, false);
            roofB.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            foreach (float wz in new[] { zc - 2f, zc + 2f })
                Box("Window", street, new Vector3(8.47f, 3.2f, wz), new Vector3(0.06f, 1.3f, 1.3f), rng.NextDouble() < 0.5 ? windowLit : windowDark, false);
            Box("Door", street, new Vector3(8.47f, 1.1f, zc), new Vector3(0.08f, 2.2f, 1.1f), doorWood, false);
            for (float fz = zHouse; fz < zHouse + width + 3.9f; fz += 0.5f)
                if (Mathf.Abs(fz - zc) > 0.7f)
                    Box("Fence picket", street, new Vector3(6.85f, 0.55f, fz), new Vector3(0.06f, 1.1f, 0.12f), fenceWood, false);
            Box("Fence rail", street, new Vector3(6.88f, 0.75f, zHouse + (width + 4f) * 0.5f), new Vector3(0.05f, 0.08f, width + 4f), fenceWood, false);
            float tz = zHouse + width + 2f;
            Cylinder("Tree trunk", street, new Vector3(8.2f, 1.4f, tz), 0.3f, 2.8f, bark, false);
            GameObject crown = Primitive(PrimitiveType.Sphere, "Tree crown", street, new Vector3(8.2f, 3.6f, tz), new Vector3(2.8f, 3.2f, 2.8f), leaves, false);
            zHouse += width + 4f;
            houseIndex++;
        }

        // Street lamps along her pavement (already on: late afternoon, autumn).
        for (int i = 0; i < 5; i++)
        {
            float z = -4f + i * 11f;
            Cylinder("Lamp post", street, new Vector3(3.85f, 2.5f, z), 0.12f, 5f, lampMetal, false);
            Box("Lamp arm", street, new Vector3(3.4f, 4.95f, z), new Vector3(0.9f, 0.08f, 0.08f), lampMetal, false);
            Box("Lamp head", street, new Vector3(2.95f, 4.85f, z), new Vector3(0.4f, 0.14f, 0.25f), lampGlow, false);
            Light lamp = MakeLight("Street lamp", Vector3.zero, LightType.Point, new Color(1f, 0.8f, 0.55f), 2.2f, 10f * scale);
            lamp.transform.SetParent(street, false);
            lamp.transform.localPosition = new Vector3(2.95f, 4.6f, z);
        }

        // Parked cars on the left kerb.
        Material[] carPaint = { Mat("Car Paint A", new Color(0.45f, 0.2f, 0.18f), 0.6f), Mat("Car Paint B", new Color(0.25f, 0.32f, 0.38f), 0.6f), Mat("Car Paint C", new Color(0.55f, 0.53f, 0.45f), 0.6f) };
        for (int i = 0; i < 3; i++)
        {
            float z = 4f + i * 13f;
            Box("Car body", street, new Vector3(-2.4f, 0.55f, z), new Vector3(1.75f, 0.75f, 4.1f), carPaint[i]);
            Box("Car cabin", street, new Vector3(-2.4f, 1.15f, z - 0.2f), new Vector3(1.6f, 0.55f, 2.2f), windowDark, false);
        }

        // The pull, made visible: the app's billboard on her way.
        foreach (float px in new[] { -6.6f, -4.4f })
            Cylinder("Billboard leg", street, new Vector3(px, 1.8f, 27f), 0.18f, 3.6f, lampMetal, false);
        GameObject billboard = Box("Billboard LUCKY SPINS", street, new Vector3(-5.5f, 4.6f, 27f), new Vector3(5.2f, 2.6f, 0.25f), billboardMat, false);
        billboard.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, 0f, -1f));
        Quaternion readable = Quaternion.LookRotation(new Vector3(-0.35f, 0f, 1f));
        Vector3 boardFront = new Vector3(-5.5f, 4.6f, 27f) + readable * Vector3.back * 0.16f;
        var adObject = new GameObject("Billboard text", typeof(RectTransform));
        adObject.transform.SetParent(street, false);
        adObject.transform.localPosition = boardFront;
        adObject.transform.localRotation = readable;
        var ad = adObject.AddComponent<TextMeshPro>();
        if (font != null) ad.font = font;
        ad.text = "<color=#ffd24a><b>LUCKY SPINS</b></color>\n<size=60%>50 FREE SPINS - tonight only!</size>";
        ad.fontSize = 7f;
        ad.enableWordWrapping = false;
        ad.alignment = TextAlignmentOptions.Center;
        ad.color = Color.white;
        ((RectTransform)adObject.transform).sizeDelta = new Vector2(5f, 2.4f);

        // Maria's house at the end of the street: plain plaster, tiled roof, warm windows - someone is home.
        Transform home = new GameObject("Maria's house").transform;
        home.SetParent(street, false);
        home.localPosition = new Vector3(0f, 0f, 57f);
        Box("Front garden", home, new Vector3(0f, 0.02f, -5.5f), new Vector3(13f, 0.04f, 3f), grass, false);
        Box("Garden path", home, new Vector3(0f, 0.05f, -5.5f), new Vector3(1.4f, 0.04f, 3.2f), pavement, false);
        for (float fx = -6.4f; fx <= 6.4f; fx += 0.5f)
            if (Mathf.Abs(fx) > 0.9f)
                Box("Fence picket", home, new Vector3(fx, 0.55f, -7.4f), new Vector3(0.12f, 1.1f, 0.06f), fenceWood, false);
        foreach (float side in new[] { -1f, 1f })
            Box("Fence rail", home, new Vector3(side * 3.65f, 0.75f, -7.42f), new Vector3(5.5f, 0.08f, 0.05f), fenceWood, false);
        Box("Walls", home, new Vector3(0f, 1.7f, 0f), new Vector3(10f, 3.4f, 8f), houseWall);
        GameObject homeRoofA = Box("Roof front", home, new Vector3(0f, 4.55f, -2.3f), new Vector3(10.8f, 0.22f, 5.6f), roof, false);
        homeRoofA.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
        GameObject homeRoofB = Box("Roof back", home, new Vector3(0f, 4.55f, 2.3f), new Vector3(10.8f, 0.22f, 5.6f), roof, false);
        homeRoofB.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
        foreach (float gx in new[] { -4.96f, 4.96f })
        {
            // Gable triangle: a square turned 45 degrees inside a squashed parent becomes a rhombus;
            // its lower half hides inside the wall.
            Transform gable = new GameObject("Gable").transform;
            gable.SetParent(home, false);
            gable.localPosition = new Vector3(gx, 3.4f, 0f);
            gable.localScale = new Vector3(1f, 2.6f / 4.2f, 1f);
            GameObject gableFace = Box("Gable wall", gable, Vector3.zero, new Vector3(0.1f, 5.94f, 5.94f), houseWall, false);
            gableFace.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
        }
        Box("Front door", home, new Vector3(0f, 1.15f, -4.03f), new Vector3(1.15f, 2.3f, 0.08f), doorWood, false);
        Box("Door step", home, new Vector3(0f, 0.08f, -4.35f), new Vector3(1.8f, 0.16f, 0.7f), curbStone, false);
        Box("Door knob", home, new Vector3(0.42f, 1.1f, -4.09f), new Vector3(0.06f, 0.06f, 0.05f), lampMetal, false);
        foreach (float wx in new[] { -2.9f, 2.9f })
        {
            Box("Window frame", home, new Vector3(wx, 1.8f, -4.03f), new Vector3(1.5f, 1.5f, 0.06f), doorWood, false);
            Box("Window", home, new Vector3(wx, 1.8f, -4.07f), new Vector3(1.3f, 1.3f, 0.04f), windowLit, false);
        }
        Light porch = MakeLight("Porch light", Vector3.zero, LightType.Point, new Color(1f, 0.78f, 0.5f), 2.4f, 6f * scale);
        porch.transform.SetParent(home, false);
        porch.transform.localPosition = new Vector3(0f, 2.8f, -4.6f);
        Box("Porch lamp", home, new Vector3(0f, 2.75f, -4.12f), new Vector3(0.25f, 0.3f, 0.12f), lampGlow, false);

        // Low autumn sun from the end of the street, behind her house.
        Light sun = MakeLight("Street sun", Vector3.zero, LightType.Directional, new Color(1f, 0.74f, 0.5f), 1.1f, 10f);
        sun.transform.SetParent(street, false);
        sun.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.35f, -0.3f, -0.9f));
        sun.shadows = LightShadows.Soft;

        // The path she walks (camera height included): along the right pavement, then up the garden path.
        float eye = 1.58f;
        Vector3[] points =
        {
            new Vector3(5f, 0.15f + eye, -7f), new Vector3(5f, 0.15f + eye, 44.5f), new Vector3(3f, 0.15f + eye, 48f),
            new Vector3(0f, 0.15f + eye, 49.6f), new Vector3(0f, eye, 52.4f)
        };
        var path = new List<Object>();
        for (int i = 0; i < points.Length; i++)
        {
            Transform point = new GameObject("Way home " + i).transform;
            point.SetParent(street, false);
            point.localPosition = points[i];
            path.Add(point);
        }
        Camera camera = MakeCamera("Cam Way Home", Vector3.zero, Vector3.forward, 62f);
        camera.transform.SetParent(street, false);
        camera.transform.localPosition = points[0];
        camera.transform.localRotation = Quaternion.identity;

        SetArray(walk, "path", path.ToArray());
        Set(walk, "walkCamera", camera);
        Set(walk, "streetRoot", street.gameObject);
        street.gameObject.SetActive(false);
        return camera;
    }

    /// <summary>Instantiates a rigged character. With targetHeight &gt; 0 the model is scaled to that
    /// world height (measured from its renderers), otherwise the given scale is used.</summary>
    private static MotherPose Character(string name, string modelPath, float scale, float targetHeight = 0f)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            Debug.LogWarning("Mother setup: model not found at " + modelPath);
            return null;
        }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
        instance.name = name;
        instance.transform.localScale = Vector3.one * scale;
        if (targetHeight > 0f)
        {
            float height = Height(instance);
            if (height > 0.01f)
                instance.transform.localScale = Vector3.one * (scale * targetHeight / height);
        }
        foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
            animator.enabled = false;
        // CityPeople prefabs carry a demo script that plays random clips and adds a click collider.
        foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour != null && behaviour.GetType().Name == "CityPeople")
                Set(behaviour, "AutoPlayAnimations", false);
        }
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (r is SkinnedMeshRenderer skinned)
                skinned.updateWhenOffscreen = true;
        }
        return instance.AddComponent<MotherPose>();
    }

    /// <summary>World height of a model at the given scale (0 if it has no renderers).</summary>
    private static float ModelHeight(string modelPath, float scale)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
            return 0f;
        var temp = (GameObject)PrefabUtility.InstantiatePrefab(model, null);
        temp.transform.localScale = Vector3.one * scale;
        float height = Height(temp);
        Object.DestroyImmediate(temp);
        return height;
    }

    private static float Height(GameObject instance)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
                continue;
            if (!any)
                bounds = r.bounds;
            else
                bounds.Encapsulate(r.bounds);
            any = true;
        }
        return any ? bounds.size.y : 0f;
    }

    private static MotherGhost BuildGhost(List<Transform> all, float floorY)
    {
        SpriteRenderer source = null;
        foreach (Transform t in all)
        {
            if (t != null && t.name == "ghost" && t.TryGetComponent(out SpriteRenderer sr))
            {
                source = sr;
                break;
            }
        }

        GameObject go;
        SpriteRenderer sprite;
        if (source != null)
        {
            go = Object.Instantiate(source.gameObject, root);
            go.name = "Ghost";
            go.SetActive(true);
            sprite = go.GetComponent<SpriteRenderer>();
            foreach (MonoBehaviour behaviour in go.GetComponents<MonoBehaviour>())
                Object.DestroyImmediate(behaviour);
        }
        else
        {
            go = Empty("Ghost");
            sprite = go.AddComponent<SpriteRenderer>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Textures/ghost.png"))
                if (asset is Sprite s)
                    sprite.sprite = s;
        }
        if (sprite == null || sprite.sprite == null)
        {
            Debug.LogWarning("Mother setup: ghost sprite not found.");
            return null;
        }
        float height = sprite.sprite.bounds.size.y;
        go.transform.localScale = Vector3.one * (height > 0.001f ? 2.6f / height : 0.25f);
        go.transform.rotation = Quaternion.identity;

        Light glow = MakeLight("Ghost glow", Vector3.zero, LightType.Point, new Color(0.7f, 0.85f, 1f), 0f, 4.5f);
        glow.transform.SetParent(go.transform, false);
        glow.transform.localPosition = Vector3.zero;

        var ghost = go.AddComponent<MotherGhost>();
        Set(ghost, "sprite", sprite);
        Set(ghost, "glow", glow);
        Set(ghost, "glowIntensity", 2.6f);
        return ghost;
    }

    private static void Thought(GameObject target, StoryPlayerRig rig, string dialoguePath, string prompt)
    {
        if (target == null)
            return;
        if (target.GetComponent<Collider>() == null)
            target.AddComponent<BoxCollider>();
        var thought = target.AddComponent<MotherThoughtInteractable>();
        Set(thought, "playerRig", rig);
        Set(thought, "focusPoint", target.transform);
        Set(thought, "dialogue", AssetDatabase.LoadAssetAtPath<DialogueData>(dialoguePath));
        Set(thought, "prompt", prompt);
        Set(thought, "interactionDistance", 3.8f);
    }

    private static TMP_FontAsset FindProjectFont(List<Transform> all)
    {
        DialogueUI ui = Object.FindObjectOfType<DialogueUI>(true);
        if (ui != null)
        {
            var text = new SerializedObject(ui).FindProperty("dialogueText")?.objectReferenceValue as TMP_Text;
            if (text != null && text.font != null)
                return text.font;
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static Material Mat(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null)
    {
        if (Materials.TryGetValue(name, out Material cached))
            return cached;
        string path = $"{Folder}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(material);
        Materials[name] = material;
        return material;
    }

    /// <summary>A material with one of the house's own textures (Assets/Textures), so new sets share its look.</summary>
    private static Material MatTex(string name, Color color, float smoothness, string texturePath, Vector2 tiling)
    {
        Material material = Mat(name, color, smoothness);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            Debug.LogWarning("Mother setup: texture not found: " + texturePath);
            return material;
        }
        foreach (string property in new[] { "_BaseMap", "_MainTex" })
        {
            if (!material.HasProperty(property))
                continue;
            material.SetTexture(property, texture);
            material.SetTextureScale(property, tiling);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static AudioClip Clip(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null)
            Debug.LogWarning("Mother setup: audio clip not found: " + path);
        return clip;
    }

    private static Object[] ClipsIn(string folder)
    {
        var clips = new List<Object>();
        if (!AssetDatabase.IsValidFolder(folder))
            return clips.ToArray();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
        return clips.ToArray();
    }

    private static DialogueData Dialogue(string name)
    {
        var data = AssetDatabase.LoadAssetAtPath<DialogueData>($"{Folder}/Dialogue/{name}.asset");
        if (data == null)
            Debug.LogWarning("Mother setup: dialogue not found: " + name);
        return data;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    private static void Set(Object target, string property, object value)
    {
        if (target == null)
            return;
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(property);
        if (p == null)
        {
            Debug.LogWarning($"Mother setup: property '{property}' not found on {target.GetType().Name}.");
            return;
        }
        switch (value)
        {
            case null: p.objectReferenceValue = null; break;
            case Object o: p.objectReferenceValue = o; break;
            case bool b: p.boolValue = b; break;
            case int i: p.intValue = i; break;
            case float f: p.floatValue = f; break;
            case string s: p.stringValue = s; break;
            case Vector3 v: p.vector3Value = v; break;
            case Color c: p.colorValue = c; break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(Object target, string property, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(property);
        if (p == null)
        {
            Debug.LogWarning($"Mother setup: array '{property}' not found on {target.GetType().Name}.");
            return;
        }
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
