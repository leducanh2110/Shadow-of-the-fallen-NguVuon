using System;using System.IO;using UnityEngine;

// Optional portable player profile. Without the flag, all original paths/preferences remain unchanged.
public static class GameStorage
{
    static bool initialized;static string profile;
    public static string Argument(string name)
    {var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]==name)return args[i+1];return null;}
    public static string ResolveProfile(string value)
    {if(string.IsNullOrWhiteSpace(value))return null;if(!Path.IsPathRooted(value))throw new ArgumentException("--profile-dir requires an absolute directory");return Path.GetFullPath(value);}
    public static string ProfileDirectory
    {get{if(!initialized){var path=ResolveProfile(Argument("--profile-dir"));profile=path;initialized=true;}return profile;}}
    public static string Root=>ProfileDirectory??Application.persistentDataPath;
    public static GameOptions ReadOptions()
    {
        foreach(string suffix in new[]{"",".bak"})try
        {string p=Path.Combine(ProfileDirectory,"options.json")+suffix;if(File.Exists(p)&&new FileInfo(p).Length<=65536){var value=JsonUtility.FromJson<GameOptions>(File.ReadAllText(p));if(value!=null)return value;}}
        catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException){}
        return null;
    }
    public static void WriteOptions(GameOptions options)
    {
        string path=Path.Combine(ProfileDirectory,"options.json");Directory.CreateDirectory(ProfileDirectory);
        using(var stream=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None))
        {byte[] bytes=System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(options,true));stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
        if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
    }
}
