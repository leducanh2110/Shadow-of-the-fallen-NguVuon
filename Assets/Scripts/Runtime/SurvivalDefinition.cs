using System;
using UnityEngine;

[CreateAssetMenu(menuName="Finalterm/Survival Rules")]
public sealed class SurvivalDefinition : ScriptableObject
{
    [Serializable] public sealed class Enemy
    {
        public EnemyBrain prefab;
        [Min(1)] public int unlockWave=1, cost=1, score=10;
    }
    public Enemy[] enemies;
    public BossBrain[] guardians;
    public Sprite warning,eliteMark;
    [Min(1)]public int maximumConcurrent=8, maximumBatch=2, maximumBudget=24;
    [Min(.1f)]public float preparation=4, warningSeconds=1.05f, spawnInterval=1.25f;
    public int Budget(int wave) => Mathf.Min(maximumBudget,Mathf.CeilToInt(Math.Min(maximumBudget,2L+wave+wave/3L)*DifficultyRules.Current.survivalBudget));
    public int Concurrent(int wave) => (int)Math.Min(maximumConcurrent,3L+wave/3L);
    public float Interval(int wave) => Mathf.Max(.65f,spawnInterval-(wave-1)*.025f);
    public bool GuardianWave(int wave)=>wave>0 && wave%10==0;
    public bool EliteWave(int wave)=>wave>0 && wave%5==0 && !GuardianWave(wave);
    public int WaveBonus(int wave)=>(int)Math.Min(int.MaxValue,25L+25L*wave);
}
