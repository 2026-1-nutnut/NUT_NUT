using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-50), DisallowMultipleComponent]
public sealed class MansionNpcDirector : MonoBehaviour
{
    [Serializable]
    private sealed class ResidentLink
    {
        [SerializeField] private NpcBrain npc;
        [SerializeField, Tooltip("Optional Sleep ActivitySpot reserved for this NPC when the scene starts.")]
        private ActivitySpot bed;

        private const float RoomPrioritySeconds = 90f;
        private readonly Dictionary<RoomZone, float> lastCompletedInRoom = new Dictionary<RoomZone, float>();
        private MansionResident resident;
        private float boundAt;
        private NpcActivityEffects activityEffects;
        private AudioSource voiceSource;

        internal NpcBrain Brain { get; private set; }

        internal void Connect(MansionResident role, Scene scene, Func<ActivitySpot, NpcActivityEffectPreset> findEffect,
            float headIndicatorLift, Sprite headIconBackground)
        {
            if (npc == null || npc.gameObject.scene != scene || npc.RoutineWeight != null)
                return;

            resident = role;
            Brain = npc;
            boundAt = npc.SimTime;
            npc.RoutineWeight = Weight;
            npc.RoutineBed = bed;
            npc.RoutineDoorPolicy = MansionNpcRoutine.DoorAfterPassage;
            npc.StartWithRoutineActivity = role is MansionResident.Grandfather or MansionResident.Grandmother;
            if (Application.isPlaying && npc.StartWithRoutineActivity)
            {
                voiceSource = npc.gameObject.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
                voiceSource.spatialBlend = 0f;
                voiceSource.pitch = role == MansionResident.Grandmother ? 1.18f : 1f;
                SettingsAudioGain.Bind(voiceSource, SettingsAudioChannel.Sfx);
                npc.ResidentVoiceSource = voiceSource;
            }
            npc.OnActivityPresentationEnded += OnActivityEnded;
            activityEffects = npc.GetComponentInChildren<NpcActivityEffects>(true);
            if (activityEffects == null) activityEffects = npc.gameObject.AddComponent<NpcActivityEffects>();
            activityEffects.FallbackEffect = findEffect;
            activityEffects.HeadIndicatorLift = headIndicatorLift;
            activityEffects.HeadIconBackground = headIconBackground;
        }

        internal void Disconnect()
        {
            if (Brain != null)
            {
                Brain.OnActivityPresentationEnded -= OnActivityEnded;
                Brain.RoutineWeight = null;
                Brain.RoutineBed = null;
                Brain.RoutineDoorPolicy = null;
                Brain.StartWithRoutineActivity = false;
                if (Brain.ResidentVoiceSource == voiceSource) Brain.ResidentVoiceSource = null;
            }
            if (voiceSource != null)
            {
                SettingsAudioGain.Unbind(voiceSource);
                voiceSource.Stop();
                UnityEngine.Object.Destroy(voiceSource);
            }
            voiceSource = null;
            if (activityEffects != null)
            {
                activityEffects.FallbackEffect = null;
                activityEffects.HeadIndicatorLift = 0f;
                activityEffects.HeadIconBackground = null;
            }
            activityEffects = null;
            Brain = null;
            lastCompletedInRoom.Clear();
        }

        private float Weight(ActivitySpot spot)
        {
            if (!MansionNpcRoutine.Allows(resident, spot)) return 0f;

            float lastVisit = lastCompletedInRoom.TryGetValue(spot.Room, out float last) ? last : boundAt;
            float elapsed = Brain.SimTime - lastVisit;
            return 1f + 4f * Mathf.Clamp01(elapsed / RoomPrioritySeconds);
        }

        private void OnActivityEnded(ActivitySpot spot, bool completed)
        {
            if (completed && spot != null && spot.Room != null)
                lastCompletedInRoom[spot.Room] = Brain.SimTime;
        }
    }

    [SerializeField] private ResidentLink grandfather = new ResidentLink();
    [SerializeField] private ResidentLink grandmother = new ResidentLink();
    [SerializeField] private ResidentLink son = new ResidentLink();
    [SerializeField] private NpcActivityEffectPreset[] activityEffectPresets = Array.Empty<NpcActivityEffectPreset>();
    [SerializeField, Min(0f), Tooltip("Additional height in metres for residence activity signs above the head.")]
    private float headIndicatorLift = 0.3f;
    [SerializeField] private Sprite headIconBackground;

    private readonly Dictionary<string, NpcActivityEffectPreset> effectsByActivity =
        new Dictionary<string, NpcActivityEffectPreset>(StringComparer.Ordinal);
    private readonly Dictionary<string, NpcActivityEffectPreset> effectsByAnimation =
        new Dictionary<string, NpcActivityEffectPreset>(StringComparer.Ordinal);

    internal NpcBrain BrainFor(MansionResident role) => role switch
    {
        MansionResident.Grandfather => grandfather.Brain,
        MansionResident.Grandmother => grandmother.Brain,
        MansionResident.Son => son.Brain,
        _ => null
    };

    internal bool HasRoutineSpots(MansionResident role)
    {
        var house = HouseNavigation.Current;
        if (house == null || !house.IsBuilt || house.gameObject.scene != gameObject.scene) return false;

        foreach (var spot in house.Spots)
            if (spot != null && spot.ActivityId != "Sleep" && MansionNpcRoutine.Allows(role, spot))
                return true;
        return false;
    }

    private void OnEnable()
    {
        foreach (var preset in activityEffectPresets)
        {
            if (preset == null || (preset.Prefab == null && preset.Icon == null)) continue;
            foreach (string id in preset.ActivityIds)
                if (!string.IsNullOrEmpty(id)) effectsByActivity.TryAdd(id, preset);
            if (!string.IsNullOrEmpty(preset.AnimationKey)) effectsByAnimation.TryAdd(preset.AnimationKey, preset);
        }

        grandfather.Connect(MansionResident.Grandfather, gameObject.scene, FindEffect, headIndicatorLift, headIconBackground);
        grandmother.Connect(MansionResident.Grandmother, gameObject.scene, FindEffect, headIndicatorLift, headIconBackground);
        son.Connect(MansionResident.Son, gameObject.scene, FindEffect, headIndicatorLift, headIconBackground);
        if (Application.isPlaying && (grandfather.Brain != null || grandmother.Brain != null))
            RaidSfx.EnsureInScene(gameObject.scene);
    }

    private void OnDisable()
    {
        grandfather.Disconnect();
        grandmother.Disconnect();
        son.Disconnect();
        effectsByActivity.Clear();
        effectsByAnimation.Clear();
    }

    private NpcActivityEffectPreset FindEffect(ActivitySpot spot)
    {
        if (!string.IsNullOrEmpty(spot.ActivityId) && effectsByActivity.TryGetValue(spot.ActivityId, out var matched))
            return matched;
        return !string.IsNullOrEmpty(spot.AnimationKey) &&
            effectsByAnimation.TryGetValue(spot.AnimationKey, out matched) ? matched : null;
    }
}
