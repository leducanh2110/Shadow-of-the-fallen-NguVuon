using System;using UnityEngine;
public interface IGuardianActor
{
 Health Health {get;} BossProfile Profile {get;} int Phase {get;} bool IsFighting {get;}
 event Action Defeated;
 void Prepare(Health player,ArenaNavigation navigation,Rect bounds,float arrivalInvulnerability=.35f,bool useRoutes=true);
 void Begin();void Abort();
}
