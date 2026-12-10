using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.Text;using UnityEngine;using UnityEngine.SceneManagement;using UnityEngine.Profiling;using Unity.Profiling;

// Opt-in file diagnostics only; no gameplay commands, debug UI, cheats or altered game rules.
public sealed class ReleasePerformance : MonoBehaviour
{
    struct Sample{public double t,ms,cpu,main,render,gpu;public long allocated,managed,native,draws;public int scene,mode,hp,wave,actors,guardian,active;}
    [Serializable]sealed class Metadata
    {public string unity,version,product,company,os,cpu,gpu,graphics;public int cores,ramMiB,vramMiB,width,height,samples;public bool development,frameTimingEnabled;public double seconds;public string note="Non-development standalone. Unscaled rendered frame intervals include menus/transitions. Opt-in timing/recorder/memory sampling overhead is included; CSV is formatted after collection.";}
    readonly List<Sample> samples=new List<Sample>(36000);readonly FrameTiming[] timing=new FrameTiming[1];ProfilerRecorder drawCalls;
    string output;double start,duration;long allocatedBefore;bool closed;Func<long> allocated;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Install()
    {
        if(Application.isEditor)return;string path=GameStorage.Argument("--performance-log");if(string.IsNullOrEmpty(path))return;
        if(!Path.IsPathRooted(path)){Debug.LogWarning("--performance-log requires an absolute file path");return;}
        var host=new GameObject("Performance capture");DontDestroyOnLoad(host);host.AddComponent<ReleasePerformance>().Begin(Path.GetFullPath(path));
    }
    void Begin(string path)
    {
        output=path;duration=120;double parsed;if(double.TryParse(GameStorage.Argument("--performance-seconds"),NumberStyles.Float,CultureInfo.InvariantCulture,out parsed))duration=Math.Max(5,Math.Min(1800,parsed));
        start=Time.realtimeSinceStartupAsDouble;
        var getter=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread");if(getter!=null)allocated=(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),getter);allocatedBefore=allocated!=null?allocated():0;
        drawCalls=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
    }
    void LateUpdate()
    {
        if(closed||output==null)return;FrameTimingManager.CaptureFrameTimings();bool has=FrameTimingManager.GetLatestTimings(1,timing)>0;
        var s=GameSession.Active;var inv=s==null?null:s.CurrentInventory;var health=inv==null?null:inv.GetComponent<Health>();long now=allocated!=null?allocated():0;
        samples.Add(new Sample{t=Time.realtimeSinceStartupAsDouble-start,ms=Time.unscaledDeltaTime*1000,cpu=has?timing[0].cpuFrameTime:-1,main=has?timing[0].cpuMainThreadFrameTime:-1,render=has?timing[0].cpuRenderThreadFrameTime:-1,gpu=has?timing[0].gpuFrameTime:-1,allocated=allocated!=null?Math.Max(0,now-allocatedBefore):-1,managed=Profiler.GetMonoUsedSizeLong(),native=Profiler.GetTotalAllocatedMemoryLong(),draws=drawCalls.Valid&&drawCalls.Count>0?drawCalls.LastValue:-1,scene=SceneManager.GetActiveScene().buildIndex,mode=s==null?-1:(int)s.Mode,hp=health==null?-1:health.Current,wave=s?.Survival?.Wave??0,actors=s?.Survival?.LiveActors??0,guardian=s?.BossRush?.Encounter??0,active=s!=null&&!s.IsLoading&&!s.Paused&&Time.timeScale>0&&!InventoryScreen.BlocksWorld?1:0});allocatedBefore=now;
        if(Time.realtimeSinceStartupAsDouble-start>=duration){Close();Destroy(gameObject);}
    }
    void OnApplicationQuit()=>Close();void OnDestroy()=>Close();
    void Close()
    {
        if(closed||output==null)return;closed=true;if(drawCalls.Valid)drawCalls.Dispose();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));var csv=new StringBuilder(samples.Count*120);csv.AppendLine("seconds,frame_ms,cpu_ms,main_ms,render_ms,gpu_ms,allocated_bytes,managed_bytes,native_bytes,draw_calls,scene,mode,hp,wave,actors,guardian,active");
            foreach(var s in samples)csv.AppendFormat(CultureInfo.InvariantCulture,"{0:F5},{1:F4},{2:F4},{3:F4},{4:F4},{5:F4},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16}\n",s.t,s.ms,s.cpu,s.main,s.render,s.gpu,s.allocated,s.managed,s.native,s.draws,s.scene,s.mode,s.hp,s.wave,s.actors,s.guardian,s.active);
            File.WriteAllText(output,csv.ToString());File.WriteAllText(output+".json",JsonUtility.ToJson(new Metadata{unity=Application.unityVersion,version=Application.version,product=Application.productName,company=Application.companyName,os=SystemInfo.operatingSystem,cpu=SystemInfo.processorType,gpu=SystemInfo.graphicsDeviceName,graphics=SystemInfo.graphicsDeviceVersion,cores=SystemInfo.processorCount,ramMiB=SystemInfo.systemMemorySize,vramMiB=SystemInfo.graphicsMemorySize,width=Screen.width,height=Screen.height,samples=samples.Count,seconds=Time.realtimeSinceStartupAsDouble-start,development=Debug.isDebugBuild,frameTimingEnabled=FrameTimingManager.IsFeatureEnabled()},true));
        }
        catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){Debug.LogWarning("Performance capture could not be written: "+e.Message);}
    }
}
