using System.Collections;
using UnityEngine;

/// <summary>Swings an existing door mesh around its hinge edge at runtime.
/// The hinge and opening direction are derived from the renderer bounds, so the door model needs no pivot changes.</summary>
public sealed class MotherDoor : MonoBehaviour
{
    [SerializeField] private Transform door;
    [Tooltip("A point inside the room; the door swings towards it.")]
    [SerializeField] private Transform roomPoint;
    [SerializeField] private float openAngle = 78f;

    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private Vector3 hinge;
    private float direction = 1f;
    private bool initialised;

    public float OpenAmount { get; private set; }

    /// <summary>World position of the hinge edge (valid after Awake).</summary>
    public Vector3 Hinge
    {
        get { Initialise(); return hinge; }
    }

    private void Awake()
    {
        Initialise();
    }

    /// <summary>Instantly sets the door between closed (0) and open (1).</summary>
    public void SetOpen(float amount)
    {
        Initialise();
        if (door == null)
            return;
        OpenAmount = Mathf.Clamp01(amount);
        door.SetPositionAndRotation(closedPosition, closedRotation);
        door.RotateAround(hinge, Vector3.up, direction * openAngle * OpenAmount);
    }

    public IEnumerator Animate(float target, float duration)
    {
        float start = OpenAmount;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            SetOpen(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
        }
        SetOpen(target);
    }

    private void Initialise()
    {
        if (initialised || door == null)
            return;
        initialised = true;
        closedPosition = door.position;
        closedRotation = door.rotation;

        Renderer[] renderers = door.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            hinge = door.position;
            return;
        }
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);

        bool alongX = bounds.size.x >= bounds.size.z;
        Vector3 hingeA = alongX ? new Vector3(bounds.min.x, 0f, bounds.center.z) : new Vector3(bounds.center.x, 0f, bounds.min.z);
        Vector3 hingeB = alongX ? new Vector3(bounds.max.x, 0f, bounds.center.z) : new Vector3(bounds.center.x, 0f, bounds.max.z);
        Vector3 target = roomPoint != null ? roomPoint.position : bounds.center + Vector3.forward;
        target.y = 0f;
        Vector3 centre = new Vector3(bounds.center.x, 0f, bounds.center.z);

        // Pick the hinge edge and swing sign that move the door leaf into the room.
        float best = float.MaxValue;
        foreach (Vector3 candidate in new[] { hingeA, hingeB })
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 swung = candidate + Quaternion.Euler(0f, sign * openAngle, 0f) * (centre - candidate);
                float distance = (swung - target).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    hinge = candidate;
                    direction = sign;
                }
            }
        }
        hinge.y = bounds.center.y;
    }
}
