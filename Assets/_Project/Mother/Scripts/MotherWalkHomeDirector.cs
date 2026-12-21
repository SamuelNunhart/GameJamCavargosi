using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Mother's story, Day 1: the way home. Hold W to walk down the street to the house at its end.
/// Three times the phone pulls, each time harder (and harder under stress): tap W to keep walking.
/// If the pull wins, she stops on the pavement and spins - money, and minutes she will not be at the table.</summary>
public sealed class MotherWalkHomeDirector : MonoBehaviour
{
    [Header("Story")]
    [SerializeField] private StoryPlayerRig rig;
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherAmbience ambience;
    [SerializeField] private MotherShopDirector shop;
    [SerializeField] private MotherPhoneUI phone;
    [SerializeField] private MotherDinnerDirector dinner;

    [Header("Street")]
    [SerializeField] private GameObject streetRoot;
    [SerializeField] private GameObject shopRoot;
    [SerializeField] private Camera walkCamera;
    [Tooltip("Path along the pavement to the front door (camera height included).")]
    [SerializeField] private Transform[] path = new Transform[0];
    [SerializeField] private Color streetAmbient = new Color(0.55f, 0.5f, 0.46f);
    [SerializeField] private AudioSource streetAmbienceSource;
    [SerializeField] private AudioClip[] footsteps = new AudioClip[0];

    [Header("Walking")]
    [SerializeField] private Vector2 walkSpeedCalmToPanic = new Vector2(1.9f, 1.1f);
    [SerializeField] private float lookYaw = 55f;
    [SerializeField] private float lookPitch = 25f;
    [SerializeField] private float mouseSensitivity = 2f;

    [Header("The pull")]
    [Tooltip("Where along the path (0..1) the phone pulls.")]
    [SerializeField] private float[] pullAt = { 0.22f, 0.52f, 0.8f };
    [SerializeField] private float pullSeconds = 4.5f;
    [SerializeField] private float pushPerTap = 0.1f;
    [SerializeField] private int[] minutesPerGiveIn = { 15, 20, 25 };

    [Header("Dialogue")]
    [SerializeField] private DialogueData startLine;

    private static readonly string[] PullTexts =
    {
        "Maria, your evening bonus is waiting!",
        "3 FREE SPINS expire in 10 minutes!",
        "Someone on your street just won € 640.",
    };

    private float[] cumulative;
    private float total;
    private float distance;
    private float yaw;
    private float pitch;
    private float stepTimer;
    private float phoneTime;
    private AudioSource stepSource;

    public IEnumerator Run()
    {
        fx.BlackAlpha = 1f;
        if (shopRoot != null)
            shopRoot.SetActive(false);
        if (streetRoot != null)
        {
            streetRoot.SetActive(true);
            foreach (Light light in streetRoot.GetComponentsInChildren<Light>(true))
                light.enabled = true;
        }
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = streetAmbient;
        BuildPath();
        distance = 0f;
        yaw = pitch = 0f;
        PlaceCamera(0f);
        rig.BeginCutscene(walkCamera);
        if (stepSource == null)
        {
            stepSource = gameObject.AddComponent<AudioSource>();
            stepSource.playOnAwake = false;
            stepSource.spatialBlend = 0f;
        }
        if (streetAmbienceSource != null)
        {
            streetAmbienceSource.volume = 0.25f * MotherAmbience.SfxChannel;
            streetAmbienceSource.Play();
        }
        shop.NotificationsEnabled = false;

        fx.ShowTitle("THE WAY HOME", "17:40. The same street as every day.");
        yield return new WaitForSeconds(2.4f);
        yield return fx.HideTitle(0.8f);
        yield return fx.Fade(0f, 1.4f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);
        yield return PlayDialogue(startLine);
        fx.SetObjective("Walk home.", "Hold W to walk.  When the phone pulls, tap W to keep going.\nQ - phone      hold SPACE - breathe");

        int nextPull = 0;
        while (distance < total - 0.05f)
        {
            shop.PhoneTick();
            Look();
            if (!shop.PhoneOpen && nextPull < pullAt.Length && distance >= pullAt[nextPull] * total)
            {
                yield return Pull(nextPull);
                nextPull++;
                continue;
            }
            if (!shop.PhoneOpen && WalkHeld())
                Walk(1f);
            else
                stepTimer = 0f;
            if (shop.PhoneOpen)
            {
                // Opened it herself: every few seconds on the slots are minutes on the pavement.
                phoneTime += Time.deltaTime;
                if (phoneTime >= 4f)
                {
                    phoneTime = 0f;
                    MotherDayState.MinutesLate += 5;
                }
            }
            PlaceCamera(Time.time);
            yield return null;
        }

        // Spins on the way home that she started herself also cost time.
        fx.SetObjective(null, null);
        shop.PhoneOff();
        MotherDayState.AtTable = MotherDayState.MinutesLate < 30;
        yield return fx.Fade(1f, 1.2f);
        if (streetAmbienceSource != null)
            streetAmbienceSource.Stop();
        if (streetRoot != null)
            streetRoot.SetActive(false);
        if (dinner != null)
            yield return dinner.Run();
    }

    /// <summary>One pull: the phone buzzes in her pocket and a meter fills; tapping W pushes it back.</summary>
    private IEnumerator Pull(int index)
    {
        float stress01 = MotherDayState.Stress / 100f;
        float rate = 0.16f + 0.34f * stress01 + 0.08f * index;
        float pull = 0.15f + 0.1f * index;
        float duration = pullSeconds + 1.2f * index;
        phone.ShowSlots(false);
        phone.SetCard("LUCKY SPINS", PullTexts[Mathf.Min(index, PullTexts.Length - 1)], "tap W - keep walking", new Color(1f, 0.72f, 0.2f));
        if (!phone.IsShown)
            StartCoroutine(phone.Show("17:" + (44 + index * 4), "Friday"));
        phone.Ding();
        if (ambience != null)
            ambience.Spike(0.3f + 0.2f * index);

        float elapsed = 0f;
        bool gaveIn = false;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            shop.PhoneTick();
            Look();
            pull += rate * Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                pull -= pushPerTap;
            pull = Mathf.Clamp01(pull);
            if (WalkHeld())
                Walk(0.3f);
            PlaceCamera(Time.time, pull * 0.06f);
            fx.SetMeter("THE PHONE PULLS", pull, 1f);
            if (pull >= 1f || shop.PhoneOpen)
            {
                gaveIn = true;
                break;
            }
            yield return null;
        }
        fx.SetMeter("THE PHONE PULLS", 0f, 0f);

        if (gaveIn)
        {
            MotherDayState.WalkGaveIn++;
            MotherDayState.MinutesLate += minutesPerGiveIn[Mathf.Min(index, minutesPerGiveIn.Length - 1)];
            if (!shop.PhoneOpen)
            {
                int spins = 1 + index + (MotherDayState.Stress > 70f ? 1 : 0);
                yield return shop.PhonePull(spins, "Just here on the pavement.\nJust a few.");
            }
            else
            {
                // She opened it herself: wait until she closes it again.
                while (shop.PhoneOpen)
                {
                    shop.PhoneTick();
                    yield return null;
                }
            }
            fx.ShowToast($"She has been standing here for {MotherDayState.MinutesLate} minutes.", 2.6f);
        }
        else
        {
            MotherDayState.WalkResisted++;
            MotherDayState.AddStress(4f);
            if (phone.IsShown)
                StartCoroutine(phone.Hide());
            fx.ShowToast("She puts the phone back in her pocket.", 2.2f);
        }
        yield return new WaitForSeconds(0.4f);
    }

    private static bool WalkHeld() =>
        !AudioSettingsOverlay.IsOpen && (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow));

    private void Walk(float factor)
    {
        // Speeds are in metres; the street set is scaled to the flat's units.
        float unit = streetRoot != null ? streetRoot.transform.lossyScale.x : 1f;
        float speed = Mathf.Lerp(walkSpeedCalmToPanic.x, walkSpeedCalmToPanic.y, MotherDayState.Stress / 100f) * factor * unit;
        distance = Mathf.Min(total, distance + speed * Time.deltaTime);
        stepTimer -= Time.deltaTime * factor;
        if (stepTimer <= 0f)
        {
            stepTimer = 0.55f;
            if (footsteps.Length > 0 && stepSource != null)
                stepSource.PlayOneShot(footsteps[Random.Range(0, footsteps.Length)], 0.35f * MotherAmbience.SfxChannel);
        }
    }

    private void Look()
    {
        if (AudioSettingsOverlay.IsOpen || shop.PhoneOpen)
            return;
        yaw = Mathf.Clamp(yaw + Input.GetAxis("Mouse X") * mouseSensitivity, -lookYaw, lookYaw);
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, -lookPitch, lookPitch);
    }

    private void BuildPath()
    {
        cumulative = new float[path.Length];
        total = 0f;
        for (int i = 1; i < path.Length; i++)
        {
            total += Vector3.Distance(path[i - 1].position, path[i].position);
            cumulative[i] = total;
        }
    }

    private void PlaceCamera(float time, float shake = 0f)
    {
        if (walkCamera == null || path.Length < 2)
            return;
        int segment = 1;
        while (segment < path.Length - 1 && cumulative[segment] < distance)
            segment++;
        float length = cumulative[segment] - cumulative[segment - 1];
        float t = length > 0.001f ? (distance - cumulative[segment - 1]) / length : 1f;
        Vector3 a = path[segment - 1].position;
        Vector3 b = path[segment].position;
        Vector3 position = Vector3.Lerp(a, b, t);
        Vector3 direction = b - a;
        direction.y = 0f;
        // Look a little ahead around corners.
        if (segment < path.Length - 1 && t > 0.6f)
        {
            Vector3 next = path[segment + 1].position - b;
            next.y = 0f;
            direction = Vector3.Slerp(direction.normalized, next.normalized, (t - 0.6f) / 0.4f * 0.5f);
        }
        float unitScale = streetRoot != null ? streetRoot.transform.lossyScale.x : 1f;
        float bob = Mathf.Sin(distance / unitScale * 4.2f) * 0.025f * unitScale;
        Vector3 jitter = shake > 0f ? new Vector3(Mathf.Sin(time * 61f), Mathf.Cos(time * 47f), 0f) * shake : Vector3.zero;
        walkCamera.transform.position = position + Vector3.up * bob + jitter;
        Quaternion heading = Quaternion.LookRotation(direction.sqrMagnitude > 0.0001f ? direction : Vector3.forward);
        walkCamera.transform.rotation = heading * Quaternion.Euler(pitch + shake * 20f, yaw, 0f);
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
