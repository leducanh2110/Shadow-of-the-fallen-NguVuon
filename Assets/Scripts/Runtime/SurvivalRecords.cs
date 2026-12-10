using System;
using System.IO;
using System.Text;
using UnityEngine;

[Serializable]
public sealed class SurvivalRecord
{
    public string runId, weapon, timestamp;
    public int score, completedWave, defeated;
    public float seconds;
}
[Serializable]
public sealed class SurvivalRecordFile
{
    public int version;
    public string ruleset, difficulty;
    public SurvivalRecord bestScore, bestWave;
}
public static class SurvivalRecords
{
    public enum Status { Empty, Ready, Recovered, Corrupt }
    public static string TestFolder { get; set; }
    public static string Folder => TestFolder ?? Path.Combine(GameStorage.Root,"Records");
    public static string FilePath => Path.Combine(Folder,"survival-v1.json");
    public static string PathForDifficulty(string id)
    {if(!DifficultyRules.Valid(id))throw new ArgumentException("Unknown difficulty");return id=="normal"?FilePath:Path.Combine(Folder,id,"survival-v1.json");}
    public static Status Read(out SurvivalRecordFile records) => ReadForDifficulty("normal",out records);
    public static Status ReadForDifficulty(string id,out SurvivalRecordFile records)
    {
        string path=PathForDifficulty(id);
        if(TryRead(path,id,out records))return Status.Ready;
        if(TryRead(path+".bak",id,out records))return Status.Recovered;
        records=new SurvivalRecordFile{version=1,ruleset="forsaken-v1",difficulty=id};return File.Exists(path)||File.Exists(path+".bak")?Status.Corrupt:Status.Empty;
    }
    static bool Valid(SurvivalRecord r) => r!=null && !string.IsNullOrEmpty(r.runId) && r.runId.Length<=64 &&
        RunContext.ValidWeapon(r.weapon) && r.score>=0 && r.completedWave>=0 && r.defeated>=0 &&
        !float.IsNaN(r.seconds) && !float.IsInfinity(r.seconds) && r.seconds>=0 && r.seconds<=1000000000f &&
        DateTimeOffset.TryParse(r.timestamp,out _);
    static bool TryRead(string path,string id,out SurvivalRecordFile records)
    {
        records=null;
        try
        {
            if(!File.Exists(path)||new FileInfo(path).Length>65536)return false;
            var data=JsonUtility.FromJson<SurvivalRecordFile>(File.ReadAllText(path));
            if(data==null||data.version!=1||data.ruleset!="forsaken-v1"||(id=="normal"?!string.IsNullOrEmpty(data.difficulty)&&data.difficulty!="normal":data.difficulty!=id)||!Valid(data.bestScore)||!Valid(data.bestWave))return false;
            data.difficulty=id;records=data;return true;
        }
        catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is ArgumentException){return false;}
    }
    public static int Compare(SurvivalRecord a,SurvivalRecord b,bool byWave)
    {
        if(b==null)return 1;
        int c=(byWave?a.completedWave:a.score).CompareTo(byWave?b.completedWave:b.score);if(c!=0)return c;
        c=(byWave?a.score:a.completedWave).CompareTo(byWave?b.score:b.completedWave);if(c!=0)return c;
        c=a.defeated.CompareTo(b.defeated);return c!=0?c:b.seconds.CompareTo(a.seconds);
    }
    public static bool Submit(SurvivalRecord run,out SurvivalRecordFile records) => SubmitForDifficulty("normal",run,out records);
    public static bool SubmitForDifficulty(string id,SurvivalRecord run,out SurvivalRecordFile records)
    {
        ReadForDifficulty(id,out records);if(!Valid(run))return false;
        bool changed=false;
        if(Compare(run,records.bestScore,false)>0){records.bestScore=run;changed=true;}
        if(Compare(run,records.bestWave,true)>0){records.bestWave=run;changed=true;}
        if(!changed)return true;
        string path=PathForDifficulty(id),pending=path+".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var stream=new FileStream(pending,FileMode.Create,FileAccess.Write,FileShare.None))
            {var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(records,true));stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(File.Exists(path))File.Replace(pending,path,TryRead(path,id,out _)?path+".bak":null);
            else File.Move(pending,path);
            return true;
        }
        catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is NotSupportedException){ReadForDifficulty(id,out records);return false;}
    }
}
