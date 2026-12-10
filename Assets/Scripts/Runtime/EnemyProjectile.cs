using System.Collections.Generic;
using UnityEngine;

public sealed class EnemyProjectile : MonoBehaviour
{
    [SerializeField, Min(0.02f)] private float radius = 0.14f;
    [SerializeField] private Transform wake;
    [SerializeField] private bool orientArtwork;
    public static void ClearScene()=>EnemyProjectilePool.Clear();
    private EnemyProjectilePool pool;
    internal EnemyProjectile Template;
    public void Fire(Health owner, Health victim, Collider2D hurtbox, LayerMask solidWalls,
        Vector2 heading, float travelSpeed, float lifetime, int hitDamage)
    {
        var item=EnemyProjectilePool.Acquire(this,owner.transform.position);
        if(item!=null)item.Launch(owner,victim,hurtbox,solidWalls,heading,travelSpeed,lifetime,hitDamage);
    }
    internal void AttachPool(EnemyProjectilePool owner) { pool=owner; }
    private void Recycle() { if(pool!=null)pool.Release(this);else Destroy(gameObject); }
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);
    private Health target;
    private Health source;
    private Collider2D targetCollider;
    private LayerMask walls;
    private Vector2 direction;
    private float speed;
    private float expires;
    private int damage;
    private float nextTail;

    public void Launch(Health owner, Health victim, Collider2D hurtbox, LayerMask solidWalls,
        Vector2 heading, float travelSpeed, float lifetime, int hitDamage)
    {
        nextTail=0;
        source = owner;
        target = victim;
        targetCollider = hurtbox;
        walls = solidWalls;
        direction = heading.normalized;
        speed = travelSpeed;
        damage = hitDamage;
        expires = Time.time + lifetime;
        if (orientArtwork)
            transform.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, direction));
        if (wake != null)
            wake.localPosition = (orientArtwork ? Vector2.left : -direction) * 0.27f;
    }

    private void FixedUpdate()
    {
        if (source == null || !source.isActiveAndEnabled || source.IsDead || target == null || !target.isActiveAndEnabled || target.IsDead || Time.time >= expires)
        {
            Recycle();
            return;
        }

        float step = speed * Time.fixedDeltaTime;
        var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true,
            layerMask = walls.value | (1 << targetCollider.gameObject.layer) };
        // Swept collision keeps fast projectiles honest and resolves the closest wall or player first.
        Physics2D.CircleCast(transform.position, radius, direction, filter, hits, step);
        RaycastHit2D closest = default;
        foreach (var hit in hits)
        {
            if (hit.collider != targetCollider && (walls.value & (1 << hit.collider.gameObject.layer)) == 0)
                continue;
            if (closest.collider == null || hit.distance < closest.distance ||
                (Mathf.Approximately(hit.distance, closest.distance) && hit.collider != targetCollider))
                closest = hit;
        }
        if (closest.collider != null)
        {
            if (closest.collider == targetCollider)
                target.TryTakeDamage(new DamageInfo(damage, direction, 2.4f));
            if(!gameObject.activeSelf)return; // A lethal hit can synchronously clear the run.
            PresentationFx.Burst(closest.point, TrailTint, 5, -direction, 0.82f, 0.4f);
            Recycle();
            return;
        }
        transform.position += (Vector3)(direction * step);
        if (Time.time >= nextTail)
        {
            nextTail = Time.time + 0.09f;
            PresentationFx.Burst(transform.position - (Vector3)direction * 0.21f, TrailTint, 2, -direction, 0.56f, 0.34f);
        }
    }

    private Color TrailTint => orientArtwork ? new Color32(225, 90, 115, 170) : new Color32(175, 129, 239, 150);
}


// The pool root belongs to the current scene. Scene unload destroys active and parked bolts.
internal sealed class EnemyProjectilePool : MonoBehaviour
{
    static EnemyProjectilePool instance;
    readonly Dictionary<EnemyProjectile,Stack<EnemyProjectile>> parked=new Dictionary<EnemyProjectile,Stack<EnemyProjectile>>();
    public static void Clear()
    {
        if(instance==null)return;
        foreach(var projectile in instance.GetComponentsInChildren<EnemyProjectile>(true))
            if(projectile.gameObject.activeSelf)instance.Release(projectile);
    }
    int count;
    const int Limit=24;
    public static EnemyProjectile Acquire(EnemyProjectile prefab,Vector3 position)
    {
        if(instance==null) instance=new GameObject("Enemy projectile pool").AddComponent<EnemyProjectilePool>();
        if(!instance.parked.TryGetValue(prefab,out var free))instance.parked.Add(prefab,free=new Stack<EnemyProjectile>());
        EnemyProjectile item=null;
        while(free.Count>0&&item==null)
        {
            item=free.Pop();if(item==null)instance.count--;
        }
        if(item==null)
        {
            if(instance.count>=Limit)
            {
                // Parked bolts of another template must not starve a later wave or guardian.
                foreach(var bucket in instance.parked)
                {
                    if(bucket.Key==prefab || bucket.Value.Count==0)continue;
                    var unused=bucket.Value.Pop();instance.count--;
                    if(unused!=null)Destroy(unused.gameObject);
                    break;
                }
                if(instance.count>=Limit)return null; // Every allocated bolt is currently active.
            }
            item=Instantiate(prefab,instance.transform);item.Template=prefab;item.AttachPool(instance);instance.count++;
        }
        item.transform.SetPositionAndRotation(position,Quaternion.identity);item.gameObject.SetActive(true);return item;
    }
    public void Release(EnemyProjectile item)
    {
        if(!item.gameObject.activeSelf)return;
        item.gameObject.SetActive(false);parked[item.Template].Push(item);
    }
}
