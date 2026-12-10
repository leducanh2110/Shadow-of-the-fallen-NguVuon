using UnityEngine;

// Visual-only wall details: no colliders, world-save IDs, loot or room dependencies.
public sealed class DungeonAccents : MonoBehaviour
{
    [SerializeField] private Transform[] hangings;
    [SerializeField] private SpriteRenderer[] inscriptions;
    private Vector3[] anchors;
    private Color[] colors;
    private void Start()
    {
        anchors=new Vector3[hangings.Length];colors=new Color[inscriptions.Length];
        for(int i=0;i<anchors.Length;i++)anchors[i]=hangings[i].localPosition;
        for(int i=0;i<colors.Length;i++)colors[i]=inscriptions[i].color;
    }
    private void LateUpdate()
    {
        bool reduced=GameOptions.Current.reduceFlashes;
        for(int i=0;i<hangings.Length;i++)
        {
            // One reference pixel of wind, behind the wall line, frozen during pause.
            float sway=reduced?0:Mathf.Round(Mathf.Sin(Time.time*.8f+i*1.7f))/16f;
            hangings[i].localPosition=anchors[i]+Vector3.right*sway;
        }
        for(int i=0;i<inscriptions.Length;i++)
        {
            var c=colors[i];c.a*=reduced?1:.90f+.10f*Mathf.Sin(Time.time*.65f+i);
            inscriptions[i].color=c;
        }
    }
}
