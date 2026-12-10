using UnityEngine;

public sealed class SaveCheckpoint : MonoBehaviour
{
    [SerializeField] private string id;
    public string Id => id;
}
