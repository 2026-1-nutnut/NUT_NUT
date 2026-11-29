using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RaidRoomFluorescentLights : MonoBehaviour
{
    [Serializable]
    private sealed class RoomFluorescent
    {
        public RoomZone room;
        public Light[] lights = Array.Empty<Light>();
        public MeshRenderer[] fixtures = Array.Empty<MeshRenderer>();
        public bool IsOn { get; private set; }

        public void ReadInitialState()
        {
            IsOn = Array.Exists(lights, light => light != null && light.enabled);
        }

        public void SetOn(bool on, Material litMaterial, Material unlitMaterial)
        {
            IsOn = on;
            foreach (var light in lights)
                if (light != null) light.enabled = on;

            if (litMaterial == null || unlitMaterial == null) return;
            var lampMaterial = on ? litMaterial : unlitMaterial;
            foreach (var fixture in fixtures)
            {
                if (fixture == null) continue;
                var materials = fixture.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] == litMaterial || materials[i] == unlitMaterial)
                        materials[i] = lampMaterial;
                fixture.sharedMaterials = materials;
            }
        }
    }

    [SerializeField] private List<RoomFluorescent> roomFluorescents = new List<RoomFluorescent>();
    [SerializeField] private Material fluorescentLitMaterial;
    [SerializeField] private Material fluorescentUnlitMaterial;
    [SerializeField, Range(0f, 1f)] private float switchOnAtActivityChance = 0.7f;
    [SerializeField, Range(0f, 1f)] private float switchOffOnExitChance = 0.6f;

    private readonly List<NpcBrain> residents = new List<NpcBrain>();
    private readonly Dictionary<RoomZone, RoomFluorescent> fluorescentByRoom = new Dictionary<RoomZone, RoomFluorescent>();
    private readonly Dictionary<NpcBrain, RoomFluorescent> fluorescentVisits = new Dictionary<NpcBrain, RoomFluorescent>();

    private void Awake()
    {
        foreach (var fluorescent in roomFluorescents)
        {
            if (fluorescent.room == null || fluorescent.room.IsHall) continue;
            if (fluorescentByRoom.TryAdd(fluorescent.room, fluorescent))
                fluorescent.ReadInitialState();
        }
    }

    private void Start()
    {
        foreach (var resident in FindObjectsByType<NpcBrain>(FindObjectsSortMode.None))
            if (resident.gameObject.scene == gameObject.scene) residents.Add(resident);
    }

    private void OnDisable() => fluorescentVisits.Clear();

    private void LateUpdate()
    {
        if (fluorescentByRoom.Count == 0) return;
        foreach (var npc in residents)
        {
            var activityRoom = npc != null && !npc.IsSleeping ? npc.PresentationActivity?.Room : null;
            if (fluorescentVisits.TryGetValue(npc, out var previous))
            {
                // Keep the same decision through chained activities and idle time in the room.
                if (npc != null && npc.isActiveAndEnabled &&
                    (activityRoom == previous.room || previous.room.Contains(npc.transform.position))) continue;

                fluorescentVisits.Remove(npc);
                if (previous.IsOn && !fluorescentVisits.ContainsValue(previous) &&
                    UnityEngine.Random.value < switchOffOnExitChance)
                    previous.SetOn(false, fluorescentLitMaterial, fluorescentUnlitMaterial);
            }

            if (activityRoom == null || !fluorescentByRoom.TryGetValue(activityRoom, out var current)) continue;
            bool occupied = fluorescentVisits.ContainsValue(current);
            fluorescentVisits.Add(npc, current);
            if (!occupied && !current.IsOn && UnityEngine.Random.value < switchOnAtActivityChance)
                current.SetOn(true, fluorescentLitMaterial, fluorescentUnlitMaterial);
        }
    }
}
