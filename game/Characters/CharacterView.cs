namespace Game.Characters;

/// <summary>Who a character is drawn for.</summary>
public enum CharacterView
{
    /// <summary>Another player: the whole body and the held weapon.</summary>
    Other,

    /// <summary>
    /// The own body under the first-person camera: hips and legs only, no torso, head or arms (the viewmodel
    /// draws the arm), no weapon, no shadow.
    /// </summary>
    OwnBody,

    /// <summary>The own body's shadow: the whole body and weapon, unseen, casting only a shadow.</summary>
    OwnShadow,
}
