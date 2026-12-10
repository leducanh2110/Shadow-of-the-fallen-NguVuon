using UnityEngine;

public sealed class WorldSaveId : MonoBehaviour
{
    [SerializeField] private string id;
    public string Id => id;
    public bool Removed { get; private set; }
    public void Suppress() { Removed = true; gameObject.SetActive(false); }
}
