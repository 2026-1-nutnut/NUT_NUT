using UnityEngine;

// What ThreatHud shows over the resident:
//   "!" (Alert)   just spotted, chasing, grabbing or holding the squirrel
//   "?" (Curious) sight suspicion building up (fills with Suspicion), listening to a sound, or checking a noise /
//                 the last place he saw the squirrel
public sealed partial class NpcBrain : IThreatSource
{
    public bool ThreatActive => isActiveAndEnabled && Machine != null;

    public ThreatLevel ThreatLevel
    {
        get
        {
            if (Machine == null || IsSleeping) return ThreatLevel.None;
            var current = Machine.Current;
            if (simTime < spottedUntil || current is ChaseState || current is AttackState || current is HoldState)
                return ThreatLevel.Alert;
            if (IsWatching || simTime < soundWarningUntil || IsPausingForAttention ||
                current is InvestigateState || current is SearchState)
                return ThreatLevel.Curious;
            return ThreatLevel.None;
        }
    }

    // While he is still making up his mind about what he sees, the "?" fills up; for sounds and searches it is full.
    public float ThreatFill => IsWatching ? Mathf.Clamp01(visibility) : 1f;

    public Vector3 ThreatAnchor =>
        (animationBridge != null ? animationBridge.EyePosition : transform.position + Vector3.up * 1.55f) +
        Vector3.up * 0.45f;
}
