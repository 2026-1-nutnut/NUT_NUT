using UnityEngine;

// How wary a house resident (person, dog) is of the squirrel right now. ThreatHud reads this to draw the
// "?" / "!" over their head and an arrow at the screen edge when they are off screen.
public enum ThreatLevel
{
    None,     // not paying attention
    Curious,  // "?": something caught their eye or ear
    Alert,    // "!": they know the squirrel is there
}

public interface IThreatSource
{
    bool ThreatActive { get; }
    ThreatLevel ThreatLevel { get; }
    // 0..1 how full the "?" is (sight suspicion building up). Ignored for Alert.
    float ThreatFill { get; }
    // World point the icon floats over (above the head).
    Vector3 ThreatAnchor { get; }
}
