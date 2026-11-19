using System;
using UnityEngine;

// Shared types for the house NPC (daily-life routine). See NpcBrain for the overview.

public enum NpcNeed
{
    Hunger,   // kitchen: cook, fridge, eat, coffee
    Bladder,  // bathroom: toilet
    Energy,   // bed, sofa nap, reading
    Fun,      // TV, window, tools, toys
    Hygiene,  // wash hands / face
    Chores    // laundry, tidying, papers, wardrobe, checking the front door
}

// How the NPC's body is posed while doing an activity; drives the animator later.
public enum NpcPosture
{
    Stand,
    Sit,
    Lie
}

// What the NPC does with a door after walking through it.
public enum DoorPolicy
{
    LeaveOpen,
    Close,
    Chance   // close with the room's probability (scaled by the NPC's tidiness)
}

[Serializable]
public struct NeedEffect
{
    public NpcNeed need;
    [Tooltip("Points restored per second while doing the activity (needs range 0-100).")]
    public float perSecond;

    public NeedEffect(NpcNeed need, float perSecond)
    {
        this.need = need;
        this.perSecond = perSecond;
    }
}
