using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class GameOptions
{
    private const string Key = "shadow.options.v1";
    private static GameOptions current;
    public int master = 80, music = 75, effects = 90;
    public int width = 1280, height = 720;
    public bool fullscreen, vsync = true, reduceFlashes;
    public int shake = 100;
    public static GameOptions Current
    {
        get
        {
            if (current != null) return current;
            try { current = GameStorage.ProfileDirectory!=null?GameStorage.ReadOptions():JsonUtility.FromJson<GameOptions>(PlayerPrefs.GetString(Key, "")); }
            catch (ArgumentException) { }
            current ??= new GameOptions();
            current.Normalize();
            return current;
        }
    }

    public static float Master => Current.master / 100f;
    public static float Sfx(float gain = 1f) => gain * Current.effects / 100f;
    public GameOptions Copy() => (GameOptions)MemberwiseClone();

    public void Apply()
    {
        Normalize();
        current = Copy();
        if(GameStorage.ProfileDirectory!=null)
        {
            try{GameStorage.WriteOptions(this);}
            catch(Exception e)when(e is System.IO.IOException||e is UnauthorizedAccessException){Debug.LogWarning("Settings could not be saved: "+e.Message);}
        }
        else{PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));PlayerPrefs.Save();}
        ApplyRuntime(true);
    }

    public static void ApplyRuntime(bool display)
    {
        var choice = Current;
        AudioListener.volume = Master;
        QualitySettings.vSyncCount = choice.vsync ? 1 : 0;
        Application.targetFrameRate = choice.vsync ? -1 : 60;
        foreach (var track in UnityEngine.Object.FindObjectsByType<MusicGain>(FindObjectsSortMode.None)) track.Refresh();
        if (display) Screen.SetResolution(choice.width, choice.height,
            choice.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    public static List<Vector2Int> Resolutions()
    {
        var sizes = new List<Vector2Int>();
        var monitor = Screen.currentResolution;
        void Add(int w, int h)
        {
            if (w < 640 || h < 360 || w > monitor.width || h > monitor.height) return;
            var mode = new Vector2Int(w, h);
            if (!sizes.Contains(mode)) sizes.Add(mode);
        }
        Add(1280, 720); Add(1600, 900); Add(1920, 1080);
        foreach (var mode in Screen.resolutions) Add(mode.width, mode.height);
        if (sizes.Count == 0) sizes.Add(new Vector2Int(Mathf.Max(320, monitor.width), Mathf.Max(180, monitor.height)));
        sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return sizes;
    }

    private void Normalize()
    {
        master = Mathf.Clamp(master, 0, 100);
        music = Mathf.Clamp(music, 0, 100);
        effects = Mathf.Clamp(effects, 0, 100);
        shake = Mathf.Clamp(shake, 0, 100);
        var options = Resolutions();
        if (!options.Contains(new Vector2Int(width, height)))
        {
            var fallback = options.Contains(new Vector2Int(1280, 720)) ? new Vector2Int(1280, 720) : options[0];
            width = fallback.x;
            height = fallback.y;
        }
    }
}
