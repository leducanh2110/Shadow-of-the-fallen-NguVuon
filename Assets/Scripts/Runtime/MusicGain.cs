using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class MusicGain : MonoBehaviour
{
    private AudioSource source;
    private float baseVolume;
    private float envelope = 1;
    private Coroutine change;
    private AudioClip nextTrack;
    private void Awake()
    {
        source = GetComponent<AudioSource>();
        baseVolume = source.volume;
        Refresh();
    }

    public void Refresh()
    {
        if (source != null) source.volume = baseVolume * envelope * GameOptions.Current.music / 100f;
    }

    public void SwitchTo(AudioClip clip)
    {
        if (clip == null || nextTrack == clip || (change == null && source.clip == clip)) return;
        if (change != null) StopCoroutine(change);
        if (source.clip == clip && envelope >= 1)
        {
            change = null;
            nextTrack = null;
            return;
        }
        nextTrack = clip;
        change = StartCoroutine(Swap());
    }

    private IEnumerator Swap()
    {
        if (source.clip != nextTrack)
        {
            while (envelope > 0)
            {
                envelope = Mathf.MoveTowards(envelope, 0, Time.unscaledDeltaTime * 5f);
                Refresh();
                yield return null;
            }
            source.clip = nextTrack;
            source.Play();
        }
        while (envelope < 1)
        {
            envelope = Mathf.MoveTowards(envelope, 1, Time.unscaledDeltaTime * 3.7f);
            Refresh();
            yield return null;
        }
        nextTrack = null;
        change = null;
    }
}
