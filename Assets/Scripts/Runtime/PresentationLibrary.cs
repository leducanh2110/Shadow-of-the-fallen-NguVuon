using UnityEngine;

[CreateAssetMenu(menuName = "Shadow of the Fallen/Presentation")]
public sealed class PresentationLibrary : ScriptableObject
{
    public Sprite mote;
    public SpriteBurst guardianTrail;
    public AudioClip stepA, stepB, roll, heal, saved, defeat, victory, slimeFall, batFall, skullFall;

    private static PresentationLibrary loaded;
    public static PresentationLibrary Current =>
        loaded != null ? loaded : loaded = Resources.Load<PresentationLibrary>("DungeonPresentation");
}
