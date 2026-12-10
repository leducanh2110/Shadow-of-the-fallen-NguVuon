using System;using System.Collections.Generic;using UnityEngine;
[RequireComponent(typeof(Health),typeof(Rigidbody2D))]
public sealed class CinderEyeBrain:MonoBehaviour,IGuardianActor
{
 public enum Mode { Intro,Approach,Windup,Active,Recovery,Shift,Dead }
 public enum Move { Fan,Brandfall,EyeRake }
 [SerializeField] CinderEyeProfile tuning;
 [SerializeField] SpriteRenderer art;
 [SerializeField] Sprite[] idle,walk,hit;
 [SerializeField] Sprite circle;
 [SerializeField] EnemyProjectile bolt;
 [SerializeField] AudioClip castCue,phaseCue;
 readonly List<Vector2> route=new List<Vector2>(32);
 readonly SpriteRenderer[] tells=new SpriteRenderer[3];
 readonly Vector2[] points=new Vector2[2];readonly bool[] spent=new bool[2];
 Health own,victim;Collider2D hurtbox;Rigidbody2D body;ArenaNavigation nav;Rect arena;AudioSource audioSource;
 Sprite pixel;Vector2 aim,origin,routeGoal;float began,nextRoute,lineLength;int sequence,waypoint,brands;bool running;
 public Health Health=>own;public BossProfile Profile=>tuning.display;public int Phase {get;private set;}=1;
 public Mode State {get;private set;}=Mode.Intro;public Move Attack {get;private set;}
 public bool IsFighting=>running&&!own.IsDead&&State!=Mode.Intro;
 public event Action Defeated;
 float Elapsed=>Time.time-began;
 void Awake()
 {
  var difficulty=DifficultyRules.Current;tuning=Instantiate(tuning);
  tuning.maximumHealth=Mathf.RoundToInt(tuning.maximumHealth*difficulty.HealthScale(DifficultyRules.Mode));
  tuning.fanDamage=difficulty.Damage(tuning.fanDamage);tuning.brandDamage=difficulty.Damage(tuning.brandDamage);tuning.rakeDamage=difficulty.Damage(tuning.rakeDamage);
  tuning.fanTell=difficulty.Tell(tuning.fanTell);tuning.brandTell=difficulty.Tell(tuning.brandTell);tuning.rakeTell=difficulty.Tell(tuning.rakeTell);
  tuning.fanRecovery=difficulty.Recovery(tuning.fanRecovery);tuning.brandRecovery=difficulty.Recovery(tuning.brandRecovery);tuning.rakeRecovery=difficulty.Recovery(tuning.rakeRecovery);
  own=GetComponent<Health>();body=GetComponent<Rigidbody2D>();audioSource=GetComponent<AudioSource>();own.SetBaseMaximum(tuning.maximumHealth);
  own.Damaged+=OnHurt;own.Died+=OnDeath;
  pixel=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f,1);
  for(int i=0;i<3;i++){tells[i]=new GameObject("Cinder telegraph "+i).AddComponent<SpriteRenderer>();tells[i].transform.SetParent(transform);tells[i].sortingOrder=-2;tells[i].enabled=false;}
 }
 public void Prepare(Health player,ArenaNavigation navigation,Rect bounds,float arrivalInvulnerability=.35f,bool useRoutes=true)
 {victim=player;hurtbox=player.GetComponent<Collider2D>();nav=navigation;arena=bounds;own.GrantInvulnerability(arrivalInvulnerability);}
 public void Begin(){running=true;Enter(Mode.Approach);}
 void Enter(Mode state){State=state;began=Time.time;body.linearVelocity=Vector2.zero;}
 void FixedUpdate()
 {
  if(!running||own.IsDead||victim==null||victim.IsDead){if(running)Abort();return;}
  if(State==Mode.Windup&&Attack==Move.Fan)aim=((Vector2)hurtbox.bounds.center-body.position).normalized;
  if(State==Mode.Approach)
  {
   var delta=(Vector2)victim.transform.position-body.position;
   if(delta.magnitude<=7&&nav.HasSight(body.position,victim.transform.position))StartAttack();else Approach();
  }
  else if(State==Mode.Windup && Elapsed>=TellTime())
  {
   // Fan locks its aim when the full tell completes; ground/line attacks were locked at tell start.
   if(Attack==Move.Fan){aim=((Vector2)hurtbox.bounds.center-body.position).normalized;foreach(float angle in new[]{-18f,0,18f})bolt.Fire(own,victim,hurtbox,nav.SolidWalls,Quaternion.Euler(0,0,angle)*aim,tuning.boltSpeed,tuning.boltLifetime,tuning.fanDamage);ClearTells();Enter(Mode.Recovery);}
   else Enter(Mode.Active);
   if(audioSource!=null&&castCue!=null)audioSource.PlayOneShot(castCue,GameOptions.Sfx(.45f));
  }
  else if(State==Mode.Active)
  {
   if(Attack==Move.Brandfall)
   {
    for(int i=0;i<brands;i++)if(!spent[i]&&Elapsed>=i*.35f)
    {spent[i]=true;HitCircle(points[i],tuning.brandRadius,tuning.brandDamage);if(!running||!gameObject.activeInHierarchy)return;PresentationFx.Ring(points[i],Profile.warningTint,tuning.brandRadius,12);tells[i].enabled=false;}
    if(Elapsed>=(brands-1)*.35f+.1f){ClearTells();Enter(Mode.Recovery);}
   }
   else
   {
    if(!spent[0])
    {Vector2 target=hurtbox.bounds.center;Vector2 near=origin+aim*Mathf.Clamp(Vector2.Dot(target-origin,aim),0,lineLength);if(((Vector2)hurtbox.ClosestPoint(near)-near).sqrMagnitude<=tuning.rakeWidth*tuning.rakeWidth*.25f&&nav.HasSight(origin,target)){spent[0]=true;victim.TryTakeDamage(new DamageInfo(tuning.rakeDamage,aim,2));if(!running)return;}}
    if(Elapsed>=.25f){ClearTells();Enter(Mode.Recovery);}
   }
  }
  else if(State==Mode.Recovery && Elapsed>=RecoveryTime())Enter(Mode.Approach);
  else if(State==Mode.Shift && Elapsed>=1)Enter(Mode.Approach);
 }
 void Approach()
 {
  Vector2 point=victim.transform.position;
  if(nav.CanMove(body.position,point))aim=(point-body.position).normalized;
  else
  {
   if(Time.time>=nextRoute&&(waypoint>=route.Count||(point-routeGoal).sqrMagnitude>.75f)){nav.BuildRoute(body.position,point,route);waypoint=0;routeGoal=point;nextRoute=Time.time+.45f;}
   while(waypoint<route.Count&&(route[waypoint]-body.position).sqrMagnitude<.08f)waypoint++;
   if(waypoint>=route.Count)return;aim=(route[waypoint]-body.position).normalized;
  }
  Vector2 step=aim*tuning.movement*Time.fixedDeltaTime;
  if(nav.CanMove(body.position,body.position+step))body.MovePosition(body.position+step);
 }
 float TellTime()=>Attack==Move.Fan?tuning.fanTell:Attack==Move.Brandfall?tuning.brandTell:tuning.rakeTell;
 float RecoveryTime()=>Attack==Move.Fan?tuning.fanRecovery:Attack==Move.Brandfall?tuning.brandRecovery:tuning.rakeRecovery;
 void StartAttack()
 {
  ClearTells();
  Move[] pattern=Phase==1?new[]{Move.Fan,Move.Brandfall}:Phase==2?new[]{Move.Fan,Move.EyeRake,Move.Brandfall}:new[]{Move.Brandfall,Move.Fan,Move.EyeRake};
  Attack=pattern[sequence++%pattern.Length];origin=body.position;aim=((Vector2)hurtbox.bounds.center-origin).normalized;if(aim.sqrMagnitude<.01f)aim=Vector2.down;
  spent[0]=spent[1]=false;brands=Attack==Move.Brandfall&&Phase==3?2:1;
  if(Attack==Move.Brandfall)
  {
   points[0]=SafeBrand(victim.transform.position);points[1]=SafeBrand(points[0]+new Vector2(2,0));
   if((points[1]-points[0]).sqrMagnitude<.1f)brands=1;
  }
  var wall=Physics2D.Raycast(origin,aim,tuning.rakeLength,nav.SolidWalls);lineLength=wall.collider==null?tuning.rakeLength:wall.distance;
  Enter(Mode.Windup);
 }
 Vector2 SafeBrand(Vector2 point)
 {
  point=new Vector2(Mathf.Clamp(point.x,arena.xMin+tuning.brandRadius,arena.xMax-tuning.brandRadius),Mathf.Clamp(point.y,arena.yMin+tuning.brandRadius,arena.yMax-tuning.brandRadius));
  if(Physics2D.OverlapCircle(point,tuning.brandRadius,nav.SolidWalls)==null)return PresentationFx.Snap(point);
  // Deterministic nearby floor alternatives; never put a mark inside a pillar.
  foreach(var delta in new[]{Vector2.down*2,Vector2.up*2,Vector2.left*2,Vector2.right*2})
  {var p=point+delta;if(arena.Contains(p)&&Physics2D.OverlapCircle(p,tuning.brandRadius,nav.SolidWalls)==null)return PresentationFx.Snap(p);}
  for(float x=arena.xMin+tuning.brandRadius;x<arena.xMax-tuning.brandRadius;x+=2)for(float y=arena.yMin+tuning.brandRadius;y<arena.yMax-tuning.brandRadius;y+=2)
  {Vector2 p=new Vector2(x,y);if(Physics2D.OverlapCircle(p,tuning.brandRadius,nav.SolidWalls)==null)return PresentationFx.Snap(p);}
  return arena.center;
 }
 void HitCircle(Vector2 point,float radius,int damage)
 {
  if(((Vector2)hurtbox.ClosestPoint(point)-point).sqrMagnitude<=radius*radius && nav.HasSight(point,hurtbox.bounds.center))victim.TryTakeDamage(new DamageInfo(damage,(Vector2)hurtbox.bounds.center-point,2));
 }
 void LateUpdate()
 {
  if(art==null)return;var frames=State==Mode.Shift||State==Mode.Dead?hit:State==Mode.Approach?walk:idle;
  if(frames.Length>0)art.sprite=frames[Mathf.FloorToInt(Mathf.Max(0,Elapsed)*10)%frames.Length];
  art.color=Phase==1?Color.white:Color.Lerp(Color.white,Profile.rageTint,GameOptions.Current.reduceFlashes?.15f:.3f);
  if(State!=Mode.Windup&&State!=Mode.Active)return;
  for(int i=0;i<(Attack==Move.Brandfall?brands:Attack==Move.Fan?3:1);i++)
  {
   var s=tells[i];if(State==Mode.Active&&spent[i]){s.enabled=false;continue;}s.enabled=true;
   s.color=Profile.warningTint;var color=s.color;color.a=State==Mode.Active?.8f:Mathf.Lerp(.35f,.8f,Mathf.Clamp01(Elapsed/TellTime()));s.color=color;
   if(Attack==Move.Brandfall){s.sprite=circle;s.transform.position=points[i];s.transform.rotation=Quaternion.identity;s.transform.localScale=Vector3.one*(tuning.brandRadius*2/circle.bounds.size.x);}
   else {float length=Attack==Move.Fan?4:lineLength;float width=Attack==Move.Fan?.1875f:tuning.rakeWidth;s.sprite=pixel;Vector2 direction=Attack==Move.Fan?(Vector2)(Quaternion.Euler(0,0,(i-1)*18)*aim):aim;s.transform.position=PresentationFx.Snap(origin+direction*length*.5f);s.transform.rotation=Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.right,direction));s.transform.localScale=new Vector3(length,width,1);}
  }
 }
 void OnHurt(DamageInfo hitInfo)
 {
  if(!running||own.IsDead)return;int next=own.Current<=own.Maximum*Profile.thresholds[1]?3:own.Current<=own.Maximum*Profile.thresholds[0]?2:1;
  if(next==Phase)return;Phase=next;sequence=0;ClearTells();own.GrantInvulnerability(.8f);Enter(Mode.Shift);
  if(audioSource!=null&&phaseCue!=null)audioSource.PlayOneShot(phaseCue,GameOptions.Sfx(.5f));
 }
 void OnDeath(){if(!running)return;running=false;ClearTells();Enter(Mode.Dead);body.simulated=false;PresentationFx.Ring(body.position,Profile.rageTint,1.4f,16);Defeated?.Invoke();}
 void ClearTells(){foreach(var s in tells)if(s!=null)s.enabled=false;}
 public void Abort(){running=false;ClearTells();if(body!=null)body.linearVelocity=Vector2.zero;}
 void OnDestroy(){Destroy(tuning);if(own!=null){own.Damaged-=OnHurt;own.Died-=OnDeath;}if(pixel!=null)Destroy(pixel);}
}
