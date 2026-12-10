using System;using System.IO;using System.Linq;using System.Text;using UnityEngine;
[Serializable]public sealed class BossRushRecord
{
 public string runId,weapon,timestamp;
 public double seconds;
 public int damageTaken,guardiansDefeated;
 public bool completed;
}
[Serializable]public sealed class BossRushRecordFile
{
 public int version;public string ruleset,difficulty;
 public BossRushRecord[] best;
}
public static class BossRushRecords
{
 public enum Status { Empty,Ready,Recovered,Corrupt }
 public static string TestFolder {get;set;}
 public static string FilePath=>Path.Combine(TestFolder??Path.Combine(GameStorage.Root,"Records"),"boss-rush-v1.json");
 public static string PathForDifficulty(string id)
 {if(!DifficultyRules.Valid(id))throw new ArgumentException("Unknown difficulty");return id=="normal"?FilePath:Path.Combine(Path.GetDirectoryName(FilePath),id,"boss-rush-v1.json");}
 static BossRushRecordFile Empty(string id)=>new BossRushRecordFile{version=1,ruleset="gauntlet-v1",difficulty=id,best=Array.Empty<BossRushRecord>()};
 static bool Valid(BossRushRecord r)=>r!=null&&r.completed&&r.guardiansDefeated==3&&RunContext.ValidWeapon(r.weapon)&&!string.IsNullOrEmpty(r.runId)&&r.runId.Length<=64&&DateTimeOffset.TryParse(r.timestamp,out _)&&r.damageTaken>=0&&!double.IsNaN(r.seconds)&&!double.IsInfinity(r.seconds)&&r.seconds>0&&r.seconds<=86400;
 static bool TryRead(string path,string id,out BossRushRecordFile data)
 {
  data=null;try
  {
   if(!File.Exists(path)||new FileInfo(path).Length>65536)return false;
   var d=JsonUtility.FromJson<BossRushRecordFile>(File.ReadAllText(path));
   if(d==null||d.version!=1||d.ruleset!="gauntlet-v1"||(id=="normal"?d.difficulty!="default"&&d.difficulty!="normal":d.difficulty!=id)||d.best==null||d.best.Length>6||!Array.TrueForAll(d.best,Valid)||d.best.Select(r=>r.weapon).Distinct().Count()!=d.best.Length)return false;
   d.difficulty=id;data=d;return true;
  }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException){return false;}
 }
 public static Status Read(out BossRushRecordFile data)=>ReadForDifficulty("normal",out data);
 public static Status ReadForDifficulty(string id,out BossRushRecordFile data)
 {string path=PathForDifficulty(id);if(TryRead(path,id,out data))return Status.Ready;if(TryRead(path+".bak",id,out data))return Status.Recovered;data=Empty(id);return File.Exists(path)||File.Exists(path+".bak")?Status.Corrupt:Status.Empty;}
 public static int Compare(BossRushRecord a,BossRushRecord b)
 {if(b==null)return 1;int c=Math.Round(b.seconds,3).CompareTo(Math.Round(a.seconds,3));return c!=0?c:b.damageTaken.CompareTo(a.damageTaken);}
 public static BossRushRecord ForWeapon(BossRushRecordFile data,string weapon)=>data?.best?.FirstOrDefault(r=>r.weapon==weapon);
 public static bool Submit(BossRushRecord run,out BossRushRecordFile data)=>SubmitForDifficulty("normal",run,out data);
 public static bool SubmitForDifficulty(string id,BossRushRecord run,out BossRushRecordFile data)
 {
  ReadForDifficulty(id,out data);if(!Valid(run))return false;
  run.seconds=Math.Round(run.seconds,3);if(run.seconds<=0)return false;
  var old=ForWeapon(data,run.weapon);if(Compare(run,old)<=0)return true;
  run.seconds=Math.Round(run.seconds,3);data.best=data.best.Where(r=>r.weapon!=run.weapon).Concat(new[]{run}).ToArray();string path=PathForDifficulty(id);
  try
  {
   Directory.CreateDirectory(Path.GetDirectoryName(path));using(var stream=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None))
   {var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(data,true));stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
   if(File.Exists(path))File.Replace(path+".tmp",path,TryRead(path,id,out _)?path+".bak":null);else File.Move(path+".tmp",path);return true;
  }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is NotSupportedException){ReadForDifficulty(id,out data);return false;}
 }
}
