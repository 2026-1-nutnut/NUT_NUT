using System;
using UnityEngine;

// The resident's footsteps (and the thud of a door he closes) as positional sound, so the squirrel can tell
// where he is by ear. Also raises Stepped for camera "giant" feedback.
[DisallowMultipleComponent, RequireComponent(typeof(NpcBrain))]
public sealed class NpcFootsteps : MonoBehaviour
{
    [SerializeField] private AudioClip[] stepClips = Array.Empty<AudioClip>();
    [SerializeField] private AudioClip[] doorCloseClips = Array.Empty<AudioClip>();
    [SerializeField, Min(0.1f), Tooltip("Metres walked per footstep.")]
    private float strideLength = 0.72f;
    [SerializeField, Range(0f, 1f)] private float walkVolume = 0.55f;
    [SerializeField, Range(0f, 1f)] private float runVolume = 0.95f;
    [SerializeField, Range(0f, 1f)] private float doorVolume = 0.8f;
    [SerializeField, Min(0.1f), Tooltip("Full volume within this distance.")]
    private float minDistance = 2f;
    [SerializeField, Min(1f), Tooltip("Silent beyond this distance.")]
    private float maxDistance = 16f;
    [SerializeField, Min(0.1f), Tooltip("Speed at which steps count as running (louder).")]
    private float runSpeed = 2.4f;

    // position, strength 0..1 (walk ~0.6, run 1)
    public static event Action<Vector3, float> Stepped;

    private NpcBrain brain;
    private AudioSource source;
    private Vector3 lastPosition;
    private float distanceToStep;
    private int lastClip = -1;

    public int StepsPlayed { get; private set; }

    private void Awake()
    {
        brain = GetComponent<NpcBrain>();
        source = RaidAudio.Create3D(gameObject, minDistance, maxDistance);
        lastPosition = transform.position;
        distanceToStep = strideLength * 0.5f;
    }

    private void LateUpdate()
    {
        var position = transform.position;
        var moved = position - lastPosition;
        lastPosition = position;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        // Ignore teleports (bed <-> bedside, snaps) and standing still.
        float flat = new Vector2(moved.x, moved.z).magnitude;
        if (flat > 1f || brain.Posture != NpcPosture.Stand || brain.IsSleeping) return;
        distanceToStep -= flat;
        if (distanceToStep > 0f) return;
        distanceToStep += strideLength;
        bool running = brain.Speed >= runSpeed;
        Play(stepClips, 4f * (running ? runVolume : walkVolume), running ? 1.06f : 1f);
        StepsPlayed++;
        Stepped?.Invoke(position, running ? 1f : 0.6f);
    }

    public void PlayDoorClose() => Play(doorCloseClips, doorVolume, 1f);

    private void Play(AudioClip[] clips, float volume, float pitch)
    {
        if (clips == null || clips.Length == 0 || source == null) return;
        int index = UnityEngine.Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastClip) index = (index + 1) % clips.Length;
        lastClip = index;
        if (clips[index] == null) return;
        source.pitch = pitch * UnityEngine.Random.Range(0.93f, 1.05f);
        source.PlayOneShot(clips[index], volume);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Stepped = null;
}
