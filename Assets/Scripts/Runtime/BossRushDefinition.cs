using UnityEngine;
[CreateAssetMenu(menuName="Finalterm/Boss Rush Rules")]
public sealed class BossRushDefinition : ScriptableObject
{
    public GameObject[] guardians;
    public Sprite warning;
    public float preparation=3,intro=1.6f,clearDelay=.7f;
    public int recovery=25;
    public string ruleset="gauntlet-v1";
}
