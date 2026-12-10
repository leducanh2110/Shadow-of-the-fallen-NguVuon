using UnityEngine;
[CreateAssetMenu(menuName="Finalterm/Cinder Eye")]
public sealed class CinderEyeProfile:ScriptableObject
{
 public BossProfile display;
 public int maximumHealth=650,fanDamage=14,brandDamage=22,rakeDamage=26;
 public float movement=1.2f,fanTell=.85f,brandTell=.95f,rakeTell=1f,fanRecovery=1.1f,brandRecovery=1.2f,rakeRecovery=1.4f;
 public float brandRadius=1.4f,rakeLength=8,rakeWidth=1,boltSpeed=6,boltLifetime=1.5f;
}
