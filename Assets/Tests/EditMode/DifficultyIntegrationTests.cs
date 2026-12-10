using System;using System.IO;using System.Linq;using System.Reflection;using NUnit.Framework;using UnityEngine;
namespace ShadowOfTheFallen.Tests
{
 public sealed class DifficultyIntegrationTests
 {
  Assembly runtime;Type context,survival,rush;string folder;object oldSurvival,oldRush;
  [SetUp]public void Isolate()
  {
   runtime=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="Assembly-CSharp");context=runtime.GetType("RunContext");survival=runtime.GetType("SurvivalRecords");rush=runtime.GetType("BossRushRecords");context.GetMethod("Clear").Invoke(null,null);
   folder=Path.Combine(Directory.GetCurrentDirectory(),"Temp","Phase16-Tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
   oldSurvival=survival.GetProperty("TestFolder").GetValue(null);oldRush=rush.GetProperty("TestFolder").GetValue(null);survival.GetProperty("TestFolder").SetValue(null,folder);rush.GetProperty("TestFolder").SetValue(null,folder);
  }
  [TearDown]public void Restore()
  {context?.GetMethod("Clear").Invoke(null,null);survival?.GetProperty("TestFolder").SetValue(null,oldSurvival);rush?.GetProperty("TestFolder").SetValue(null,oldRush);if(folder!=null&&Directory.Exists(folder))Directory.Delete(folder,true);}
  [TestCase("Adventure","normal")][TestCase("Adventure","hard")][TestCase("Adventure","nightmare")]
  [TestCase("Survival","normal")][TestCase("Survival","hard")][TestCase("Survival","nightmare")]
  [TestCase("BossRush","normal")][TestCase("BossRush","hard")][TestCase("BossRush","nightmare")]
  public void SelectionIsImmutableAndTitleClearsActiveDifficulty(string mode,string id)
  {
   object original=context.GetMethod(mode).Invoke(null,mode=="Adventure"?new object[]{-1,null}:new object[]{"spear",42});
   object selected=context.GetMethod("WithDifficulty").Invoke(original,new object[]{id});Assert.That(context.GetProperty("DifficultyId").GetValue(original),Is.EqualTo("normal"));
   context.GetMethod("Queue").Invoke(null,new[]{selected});Assert.That(CurrentDifficulty(),Is.EqualTo(id));context.GetMethod("Consume").Invoke(null,null);Assert.That(CurrentDifficulty(),Is.EqualTo(id));context.GetMethod("Clear").Invoke(null,null);Assert.That(CurrentDifficulty(),Is.EqualTo("normal"));
  }
  string CurrentDifficulty(){var preset=runtime.GetType("DifficultyRules").GetProperty("Current").GetValue(null);return (string)preset.GetType().GetField("id").GetValue(preset);}
  object SurvivalRun(string id,int score)=>JsonUtility.FromJson("{\"runId\":\""+id+"\",\"weapon\":\"spear\",\"timestamp\":\"2026-12-10T00:00:00Z\",\"score\":"+score+",\"completedWave\":4,\"defeated\":30,\"seconds\":60}",runtime.GetType("SurvivalRecord"));
  object RushRun(string id,string weapon,double seconds)=>JsonUtility.FromJson("{\"runId\":\""+id+"\",\"weapon\":\""+weapon+"\",\"timestamp\":\"2026-12-10T00:00:00Z\",\"seconds\":"+seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"damageTaken\":30,\"guardiansDefeated\":3,\"completed\":true}",runtime.GetType("BossRushRecord"));
  object Submit(Type api,string id,object record){var args=new[]{(object)id,record,null};Assert.That(api.GetMethod("SubmitForDifficulty").Invoke(null,args),Is.True);return args[2];}
  object Read(Type api,string id){var args=new object[]{id,null};Assert.That(api.GetMethod("ReadForDifficulty").Invoke(null,args).ToString(),Is.EqualTo("Ready"));return args[1];}
  [TestCase("hard")][TestCase("nightmare")]
  public void SurvivalBestCannotLeakAcrossDifficulty(string id)
  {
   Submit(survival,"normal",SurvivalRun("historic",999));Submit(survival,id,SurvivalRun("new",30));
   object normal=Read(survival,"normal"),hard=Read(survival,id);object a=normal.GetType().GetField("bestScore").GetValue(normal),b=hard.GetType().GetField("bestScore").GetValue(hard);
   Assert.That(a.GetType().GetField("runId").GetValue(a),Is.EqualTo("historic"));Assert.That(b.GetType().GetField("runId").GetValue(b),Is.EqualTo("new"));
  }
  [TestCase("hard")][TestCase("nightmare")]
  public void RushBestRemainsSeparateByDifficultyAndWeapon(string id)
  {
   Submit(rush,"normal",RushRun("historic","spear",150));Submit(rush,id,RushRun("spear","spear",100));Submit(rush,id,RushRun("sword","greatsword",90));
   object normal=Read(rush,"normal"),hard=Read(rush,id);var n=(Array)normal.GetType().GetField("best").GetValue(normal);var h=(Array)hard.GetType().GetField("best").GetValue(hard);Assert.That(n.Length,Is.EqualTo(1));Assert.That(h.Length,Is.EqualTo(2));Assert.That(n.GetValue(0).GetType().GetField("runId").GetValue(n.GetValue(0)),Is.EqualTo("historic"));
  }
  [TestCase("../escape")][TestCase("Hard")][TestCase(null)]
  public void UnknownCategoryCannotChooseFilesystemPath(string id)
  {var e=Assert.Throws<TargetInvocationException>(()=>survival.GetMethod("PathForDifficulty").Invoke(null,new object[]{id}));Assert.That(e.InnerException,Is.TypeOf<ArgumentException>());Assert.That(Directory.GetFiles(folder).Length,Is.Zero);}
 }
}
