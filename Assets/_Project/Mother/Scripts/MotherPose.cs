using System.Collections.Generic;
using UnityEngine;

public enum MotherPosePreset
{
    Rest,
    Standing,
    StandingCountingCoins,
    Sitting,
    SittingSlumped,
    LyingAsleep
}

/// <summary>Poses the project's rigged CityPeople characters (bip bones) without animation clips.
/// Bone directions are given in the character's own frame (x = outward, y = up, z = forward), so the
/// result does not depend on the bones' local axes. Poses can be blended for simple cutscene acting.</summary>
public sealed class MotherPose : MonoBehaviour
{
    [SerializeField] private MotherPosePreset initialPose = MotherPosePreset.Standing;
    [Tooltip("LyingAsleep only: world direction in which one arm hangs off the couch.")]
    [SerializeField] private Vector3 hangDirection = Vector3.back;
    [Tooltip("Degrees of chest movement while breathing; 0 disables it.")]
    [SerializeField] private float breathDegrees;
    [SerializeField] private float breathsPerMinute = 11f;
    [Tooltip("Steps per second of the simple procedural walk (see WalkAmount).")]
    [SerializeField] private float walkStepsPerSecond = 1.6f;
    [SerializeField] private float walkStride = 24f;

    private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    private Transform[] poseBones = new Transform[0];
    private Quaternion[] rest;
    private Quaternion[] from;
    private Quaternion[] to;
    private float blend = 1f;
    private float blendDuration;
    private Vector3 upLocal = Vector3.up;
    private Vector3 forwardLocal = Vector3.forward;
    private Vector3 rightLocal = Vector3.right;
    private bool cached;

    public MotherPosePreset Current { get; private set; }

    public Vector3 WorldRight => transform.TransformDirection(rightLocal);
    public Vector3 WorldForward => transform.TransformDirection(forwardLocal);

    /// <summary>0 = standing still, 1 = full walk cycle layered over the current pose (legs and right arm).</summary>
    public float WalkAmount { get; set; }

    private void Awake()
    {
        Cache();
        Apply(initialPose);
    }

    /// <summary>Instantly switches to a pose (call after moving the character).</summary>
    public void Apply(MotherPosePreset preset)
    {
        Cache();
        to = Compute(preset);
        from = to;
        blend = 1f;
        Current = preset;
        Write(to);
    }

    /// <summary>Blends from the current pose to another one.</summary>
    public void BlendTo(MotherPosePreset preset, float duration)
    {
        Cache();
        Quaternion[] start = Capture();
        to = Compute(preset);
        from = start;
        Write(start);
        blendDuration = Mathf.Max(0.01f, duration);
        blend = 0f;
        Current = preset;
    }

    /// <summary>World position of a bone, e.g. "bip Pelvis" or "bip Head".</summary>
    public Vector3 BonePosition(string boneName)
    {
        Cache();
        return bones.TryGetValue(boneName, out Transform bone) ? bone.position : transform.position;
    }

    public Transform Bone(string boneName)
    {
        Cache();
        return bones.TryGetValue(boneName, out Transform bone) ? bone : null;
    }

    private void LateUpdate()
    {
        if (to == null)
            return;

        if (blend < 1f)
        {
            blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime / blendDuration);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            for (int i = 0; i < poseBones.Length; i++)
                poseBones[i].localRotation = Quaternion.Slerp(from[i], to[i], t);
        }
        else
        {
            Write(to);
        }

        if (WalkAmount > 0.001f)
            ApplyWalk();

        if (breathDegrees > 0f && bones.TryGetValue("bip Spine1", out Transform chest))
        {
            float phase = Mathf.Sin(Time.time * breathsPerMinute / 60f * Mathf.PI * 2f);
            chest.rotation = Quaternion.AngleAxis(phase * breathDegrees, transform.TransformDirection(rightLocal)) * chest.rotation;
        }
    }

    private void ApplyWalk()
    {
        float phase = Time.time * walkStepsPerSecond * Mathf.PI;
        float swing = Mathf.Sin(phase) * walkStride * WalkAmount * Mathf.Deg2Rad;
        WalkLeg("L", swing, phase);
        WalkLeg("R", -swing, phase + Mathf.PI);
        // Right arm swings against the right leg; the left hand keeps counting coins.
        Point("bip R UpperArm", "bip R Forearm", new Vector3(0.12f, -Mathf.Cos(swing * 0.6f), Mathf.Sin(swing * 0.6f)));
        Point("bip R Forearm", "bip R Hand", new Vector3(0.05f, -Mathf.Cos(swing * 0.6f + 0.25f), Mathf.Sin(swing * 0.6f + 0.25f)));
    }

    /// <summary>Thigh swings forward/back; the knee bends while the leg travels forward.</summary>
    private void WalkLeg(string side, float angle, float phase)
    {
        float bend = Mathf.Max(0f, Mathf.Cos(phase)) * 0.55f * WalkAmount;
        Point($"bip {side} Thigh", $"bip {side} Calf", Side(side, new Vector3(0.06f, -Mathf.Cos(angle), Mathf.Sin(angle))));
        Point($"bip {side} Calf", $"bip {side} Foot", Side(side, new Vector3(0.03f, -Mathf.Cos(angle - bend), Mathf.Sin(angle - bend))));
    }

    private void Cache()
    {
        if (cached)
            return;
        cached = true;

        var list = new List<Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("bip"))
                continue;
            bones[t.name] = t;
            list.Add(t);
        }
        poseBones = list.ToArray();
        rest = Capture();

        // Derive the character frame from the rest pose instead of trusting import axes.
        Vector3 pelvis = Local("bip Pelvis");
        Vector3 head = Local("bip Head");
        if (head != pelvis)
            upLocal = (head - pelvis).normalized;
        Vector3 across = Local("bip R UpperArm") - Local("bip L UpperArm");
        if (across.sqrMagnitude > 0.0001f)
            rightLocal = Vector3.ProjectOnPlane(across, upLocal).normalized;
        Vector3 toes = Local("bip L Toe0") - Local("bip L Foot");
        Vector3 guess = Vector3.Cross(rightLocal, upLocal);
        if (toes.sqrMagnitude > 0.0001f && Vector3.Dot(Vector3.ProjectOnPlane(toes, upLocal), guess) < 0f)
            guess = -guess;
        forwardLocal = guess.normalized;
    }

    private Vector3 Local(string boneName)
    {
        return bones.TryGetValue(boneName, out Transform bone) ? transform.InverseTransformPoint(bone.position) : Vector3.zero;
    }

    private Quaternion[] Capture()
    {
        var result = new Quaternion[poseBones.Length];
        for (int i = 0; i < poseBones.Length; i++)
            result[i] = poseBones[i].localRotation;
        return result;
    }

    private void Write(Quaternion[] rotations)
    {
        for (int i = 0; i < poseBones.Length; i++)
            poseBones[i].localRotation = rotations[i];
    }

    private Quaternion[] Compute(MotherPosePreset preset)
    {
        Write(rest);
        switch (preset)
        {
            case MotherPosePreset.Standing:
                Arm("L", new Vector3(0.12f, -1f, 0.04f), new Vector3(0.05f, -1f, 0.12f));
                Arm("R", new Vector3(0.12f, -1f, 0.04f), new Vector3(0.05f, -1f, 0.12f));
                break;
            case MotherPosePreset.StandingCountingCoins:
                Arm("L", new Vector3(0.1f, -1f, 0.12f), new Vector3(-0.3f, -0.25f, 1f));
                Arm("R", new Vector3(0.14f, -1f, 0.02f), new Vector3(0.06f, -1f, 0.1f));
                Point("bip Neck", "bip Head", new Vector3(0f, 1f, 0.35f));
                break;
            case MotherPosePreset.Sitting:
                Legs(new Vector3(0.1f, -0.1f, 1f), new Vector3(0.04f, -1f, 0.06f));
                Point("bip Spine", "bip Spine1", new Vector3(0f, 1f, 0.1f));
                Arm("L", new Vector3(0.18f, -0.75f, 0.6f), new Vector3(-0.45f, -0.1f, 1f));
                Arm("R", new Vector3(0.18f, -0.75f, 0.6f), new Vector3(-0.45f, -0.1f, 1f));
                break;
            case MotherPosePreset.SittingSlumped:
                Legs(new Vector3(0.1f, -0.1f, 1f), new Vector3(0.04f, -1f, 0.06f));
                Point("bip Spine", "bip Spine1", new Vector3(0f, 0.85f, 0.55f));
                Point("bip Spine1", "bip Neck", new Vector3(0f, 0.6f, 0.8f));
                Point("bip Neck", "bip Head", new Vector3(0f, 0.35f, 0.95f));
                // Nod explicitly: the head_end direction alone does not guarantee the face turns down.
                Tilt("bip Neck", 20f);
                Tilt("bip Head", 55f);
                Arm("L", new Vector3(0.35f, -0.35f, 0.85f), new Vector3(-0.9f, 0.05f, 0.4f));
                Arm("R", new Vector3(0.35f, -0.4f, 0.85f), new Vector3(-0.9f, 0.1f, 0.35f));
                break;
            case MotherPosePreset.LyingAsleep:
                Lying();
                break;
        }
        return Capture();
    }

    private void Lying()
    {
        // One arm across the belly, the other one hanging off the couch; one knee bent.
        string hangSide = "R";
        Vector3 rightWorld = transform.TransformDirection(rightLocal);
        if (Vector3.Dot(rightWorld, hangDirection.normalized) < 0f)
            hangSide = "L";
        string restSide = hangSide == "R" ? "L" : "R";

        Arm(restSide, new Vector3(0.25f, -1f, 0.3f), new Vector3(-0.85f, 0.15f, 0.25f));
        Vector3 hang = hangDirection.normalized;
        PointWorld($"bip {hangSide} UpperArm", $"bip {hangSide} Forearm", hang * 0.6f + Vector3.down * 0.8f);
        PointWorld($"bip {hangSide} Forearm", $"bip {hangSide} Hand", Vector3.down + hang * 0.15f);

        Leg("L", new Vector3(0.06f, -1f, 0.08f), new Vector3(0f, -1f, -0.04f));
        Leg("R", new Vector3(0.08f, -0.7f, 0.7f), new Vector3(0.04f, -1f, -0.5f));
    }

    private void Arm(string side, Vector3 upper, Vector3 fore)
    {
        Point($"bip {side} UpperArm", $"bip {side} Forearm", Side(side, upper));
        Point($"bip {side} Forearm", $"bip {side} Hand", Side(side, fore));
    }

    private void Legs(Vector3 thigh, Vector3 calf)
    {
        Leg("L", thigh, calf);
        Leg("R", thigh, calf);
    }

    private void Leg(string side, Vector3 thigh, Vector3 calf)
    {
        Point($"bip {side} Thigh", $"bip {side} Calf", Side(side, thigh));
        Point($"bip {side} Calf", $"bip {side} Foot", Side(side, calf));
    }

    private static Vector3 Side(string side, Vector3 direction)
    {
        // x is "outward": positive x goes to the character's left for L bones and to its right for R bones.
        return side == "L" ? new Vector3(-direction.x, direction.y, direction.z) : direction;
    }

    private void Point(string boneName, string childName, Vector3 frameDirection)
    {
        Vector3 local = rightLocal * frameDirection.x + upLocal * frameDirection.y + forwardLocal * frameDirection.z;
        PointWorld(boneName, childName, transform.TransformDirection(local));
    }

    /// <summary>Pitches a bone forward (positive = chin down) around the character's right axis.</summary>
    private void Tilt(string boneName, float degrees)
    {
        if (bones.TryGetValue(boneName, out Transform bone))
            bone.rotation = Quaternion.AngleAxis(degrees, transform.TransformDirection(rightLocal)) * bone.rotation;
    }

    private void PointWorld(string boneName, string childName, Vector3 worldDirection)
    {
        if (!bones.TryGetValue(boneName, out Transform bone) || !bones.TryGetValue(childName, out Transform child))
            return;
        Vector3 current = child.position - bone.position;
        if (current.sqrMagnitude < 0.000001f || worldDirection.sqrMagnitude < 0.000001f)
            return;
        bone.rotation = Quaternion.FromToRotation(current.normalized, worldDirection.normalized) * bone.rotation;
    }
}
