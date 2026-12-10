using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public abstract class DungeonInteractable : MonoBehaviour
{
    public virtual bool Available => isActiveAndEnabled;
    public virtual bool Hold => false;
    public abstract string Prompt(PlayerInventory inventory);
    public abstract void Interact(PlayerInventory inventory);
}
