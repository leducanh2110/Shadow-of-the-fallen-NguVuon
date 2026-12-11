using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class RunMenus
{
    [SerializeField] private Sprite introStone, introHero, introFlame;
    [SerializeField] private Sprite[] introStrike;
    [SerializeField] private AudioClip introSlash;
    private static bool introClaimed;
    private const float IntroDuration = 7.4f;
    private CanvasGroup introOverlay;
    private RectTransform introMenu;
    private AudioSource introMusic;
    private float introMusicGain;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStartupIntro() => introClaimed = false;

    private void BeginStartupIntro()
    {
        if (introClaimed) return;
        introClaimed = true;
        // Optional cinematic assets never prevent the existing menu from opening.
        if (introStone == null || introHero == null) return;
        busy = true;
        introMenu = page;
        introMenu.gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
        foreach (var music in FindObjectsByType<MusicGain>(FindObjectsSortMode.None))
        {
            if (music.gameObject.scene != gameObject.scene) continue;
            introMusic = music.GetComponent<AudioSource>();
            introMusicGain = introMusic.volume;
            introMusic.volume = 0;
            break;
        }
        StartCoroutine(GuardStartupIntro());
    }

    private IEnumerator GuardStartupIntro()
    {
        var sequence = StartupSequence();
        try
        {
            while (true)
            {
                bool next;
                try { next = sequence.MoveNext(); }
                catch (Exception error)
                {
                    Debug.LogWarning("Startup intro returned to menu: " + error.Message);
                    break;
                }
                if (!next) break;
                yield return sequence.Current;
            }
        }
        finally
        {
            (sequence as IDisposable)?.Dispose();
            FinishStartupIntro();
        }
    }

    private void FinishStartupIntro()
    {
        if (introOverlay != null) Destroy(introOverlay.gameObject);
        if (introMusic != null)
        {
            introMusic.volume = introMusicGain;
            introMusic.GetComponent<MusicGain>()?.Refresh();
        }
        if (introMenu != null)
        {
            introMenu.gameObject.SetActive(true);
            if (reveal != null) reveal.alpha = 1;
        }
        busy = false;
        Select(0);
    }

    private static bool IntroSkipPressed()
    {
        var key = Keyboard.current;
        var mouse = Mouse.current;
        return key != null && (key.escapeKey.isPressed || key.spaceKey.isPressed ||
            key.enterKey.isPressed || key.numpadEnterKey.isPressed) ||
            mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
    }

    private IEnumerator StartupSequence()
    {
        var stage = Box(root, "Startup Cinematic", Vector2.zero, Vector2.zero, Color.black, Vector2.zero);
        stage.anchorMax = Vector2.one;
        stage.GetComponent<Image>().raycastTarget = true;
        introOverlay = stage.gameObject.AddComponent<CanvasGroup>();
        var scene = Box(stage, "Dungeon Tableau", new Vector2(352, 204), Vector2.zero, new Color32(15, 17, 27, 255));
        var atmosphere = scene.gameObject.AddComponent<CanvasGroup>();
        // Reuse the campaign stone slice, retaining its native sixteen-pixel grid.
        for (int y = 0; y < 13; y++)
        for (int x = 0; x < 22; x++)
        {
            var tile = Box(scene, "Stone", new Vector2(16, 16), new Vector2(-168 + x * 16, -96 + y * 16),
                y > 6 ? new Color(.30f, .33f, .42f, 1) : new Color(.19f, .23f, .30f, 1));
            tile.GetComponent<Image>().sprite = introStone;
        }
        // A recessed gate and paired columns establish the dungeon threshold.
        Box(scene, "Gate Recess", new Vector2(66, 104), new Vector2(0, 32), new Color32(7, 10, 18, 255));
        for (int side = -1; side <= 1; side += 2)
        {
            Box(scene, "Gate Pillar", new Vector2(10, 104), new Vector2(side * 38, 32), new Color32(41, 42, 54, 255));
            for (int y = 0; y < 6; y++) Box(scene, "Pillar Joint", new Vector2(12, 1), new Vector2(side * 38, -16 + y * 16), new Color32(16, 19, 29, 255));
        }
        for (int i = -2; i <= 2; i++) Box(scene, "Gate Iron", new Vector2(2, 84), new Vector2(i * 11, 36), new Color32(26, 30, 40, 255));
        Box(scene, "Threshold", new Vector2(92, 3), new Vector2(0, -21), new Color32(59, 57, 65, 255));
        var lamps = new Image[2];
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -67 : 67;
            for (int k = 3; k > 0; k--) Box(scene, "Torchlight", new Vector2(12 + k * 10, 20 + k * 8), new Vector2(x, 18), new Color(1, .48f, .18f, .025f));
            Box(scene, "Torch Bracket", new Vector2(3, 12), new Vector2(x, 12), new Color32(85, 65, 54, 255));
            var flame = Box(scene, "Shrine Flame", new Vector2(12, 16), new Vector2(x, 22), Color.white);
            lamps[i] = flame.GetComponent<Image>(); lamps[i].sprite = introFlame;
        }
        var shadow = Box(scene, "Warden Shadow", new Vector2(24, 3), new Vector2(0, -39), new Color(0, 0, 0, .5f));
        var hero = Box(scene, "Warden Silhouette", new Vector2(introHero.rect.width * 2, introHero.rect.height * 2), new Vector2(0, -24), Color.black);
        var heroImage = hero.GetComponent<Image>(); heroImage.sprite = introHero;
        var mists = new RectTransform[5];
        for (int i = 0; i < mists.Length; i++)
            mists[i] = Box(scene, "Ground Mist", new Vector2(74 + i * 9, 1 + i % 2), new Vector2(-140 + i * 67, -51 + i * 6), new Color(.43f, .61f, .66f, .065f));
        var embers = new RectTransform[18];
        for (int i = 0; i < embers.Length; i++)
            embers[i] = Box(scene, "Ember", new Vector2(1, i % 4 == 0 ? 2 : 1), Vector2.zero, new Color(1, .61f, .30f, .3f + i % 3 * .12f));
        var slash = Box(scene, "Sword Glint", new Vector2(1, 1), new Vector2(8, -23), new Color(.73f, 1, .91f, 0));
        var titleRoot = Box(stage, "Title Reveal", new Vector2(310, 56), new Vector2(0, 20), Color.clear);
        var titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
        TextAt(titleRoot, "Cinematic Wordmark", new Vector2(308, 42), new Vector2(0, 6), 16, Bone, UiTextRole.Title).text = "SHADOW OF\nTHE FALLEN";
        Box(stage, "Top Letterbox", new Vector2(1000, 12), Vector2.zero, Color.black, new Vector2(.5f, 1));
        Box(stage, "Bottom Letterbox", new Vector2(1000, 12), Vector2.zero, Color.black, new Vector2(.5f, 0));
        var hint = TextAt(stage, "Skip Hint", new Vector2(310, 12), new Vector2(0, -76), 8, new Color(.65f, .65f, .68f, 1));
        hint.text = "ESC / SPACE / ENTER / CLICK TO SKIP";
        var black = Box(stage, "Opening Black", Vector2.zero, Vector2.zero, Color.black, Vector2.zero);
        black.anchorMax = Vector2.one;
        bool sounded = false, skipped = false;
        float started = Time.realtimeSinceStartup;
        while (true)
        {
            float t = Time.realtimeSinceStartup - started;
            if (t >= IntroDuration) break;
            if (t > .15f && IntroSkipPressed()) { skipped = true; break; }
            float opening = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, 1.9f, t));
            black.GetComponent<Image>().color = new Color(0, 0, 0, 1 - opening);
            atmosphere.alpha = 1 - .64f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.7f, 4.7f, t));
            scene.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(-4, 2, t / IntroDuration)));
            float character = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.9f, 3f, t));
            heroImage.color = Color.Lerp(new Color(.025f, .035f, .05f, 0), new Color(.38f, .49f, .52f, 1), character);
            if (t >= 3.3f && t < 3.7f && introStrike != null && introStrike.Length > 0)
                heroImage.sprite = introStrike[Mathf.Min(introStrike.Length - 1, (int)((t - 3.3f) * 10))];
            else heroImage.sprite = introHero;
            float glint = Mathf.Clamp01(1 - Mathf.Abs(t - 3.55f) / .18f);
            glint = glint * glint * (3f - 2f * glint);
            slash.sizeDelta = new Vector2(Mathf.Round(34 * glint), 1);
            // Keep the sword accent atmospheric instead of a near-white flash.
            slash.GetComponent<Image>().color = new Color(.2f, .42f, .38f,
                GameOptions.Current.reduceFlashes ? 0 : glint * .32f);
            if (!sounded && t >= 3.35f) { sounded = true; if (introSlash != null) menuAudio.PlayOneShot(introSlash, GameOptions.Sfx(.18f)); }
            titleGroup.alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.8f, 4.7f, t));
            titleRoot.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(17, 20, titleGroup.alpha)));
            hint.alpha = Mathf.Clamp01((t - 1.1f) * 2);
            for (int i = 0; i < embers.Length; i++)
            {
                float life = Mathf.Repeat(t * (6 + i % 4) + i * 7, 68);
                embers[i].anchoredPosition = new Vector2(Mathf.Round((i % 2 == 0 ? -67 : 67) + Mathf.Sin(t + i) * (3 + i % 6)), Mathf.Round(22 + life));
            }
            for (int i = 0; i < mists.Length; i++) mists[i].anchoredPosition = new Vector2(Mathf.Round(-140 + i * 67 + Mathf.Sin(t * .23f + i) * 12), -51 + i * 6);
            for (int i = 0; i < lamps.Length; i++) lamps[i].color = new Color(1, .85f + Mathf.Sin(t * 8 + i) * .1f, .65f, .8f);
            if (introMusic != null) introMusic.volume = introMusicGain * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.3f, 6.5f, t));
            if (introMenu != null && t >= 6.5f) introMenu.gameObject.SetActive(true);
            introOverlay.alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6.5f, IntroDuration, t));
            yield return null;
        }
        if (skipped)
        {
            if (introMenu != null) introMenu.gameObject.SetActive(true);
            float alpha = introOverlay.alpha;
            float gain = introMusic != null ? introMusic.volume : 0;
            for (float t = 0; t < .25f; t += Time.unscaledDeltaTime)
            {
                introOverlay.alpha = Mathf.Lerp(alpha, 0, t / .25f);
                if (introMusic != null) introMusic.volume = Mathf.Lerp(gain, introMusicGain, t / .25f);
                yield return null;
            }
        }
        // Consume the skip input before restoring normal menu keyboard handling.
        yield return null;
    }
}
