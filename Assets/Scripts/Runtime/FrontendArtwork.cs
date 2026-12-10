using UnityEngine;

[CreateAssetMenu(menuName = "Shadow of the Fallen/Frontend Artwork")]
public sealed class FrontendArtwork : ScriptableObject
{
    public Sprite adventure, survival, bossRush;
    public Sprite combo, roll, heal, satchel, guardian;
    public static FrontendArtwork Current => Resources.Load<FrontendArtwork>("FrontendArtwork");
}
