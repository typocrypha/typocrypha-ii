using UnityEngine;
using System;
using System.IO;
using System.Collections;
using FMODUnity;
using FMOD.Studio;
// using System.Collections.Generic;
// using System.Linq;
// using UnityEngine.Audio;
// using UnityEngine.SceneManagement;

/// <summary>
/// Management of audio assets by filename.
/// Also allows simple playback.
/// </summary>
/// <example>
/// <c>AudioManager.instance["clip name"]</c>
/// </example>
public class AudioManager : MonoBehaviour
{
    public static AudioManager instance = null; // Global static instance.
    [SerializeField] private StudioEventEmitter bgmEmitter; // FMOD event emitter for bgm
    [SerializeField] private AudioSource sfx; // Audio source for playing simple sfx.
    [SerializeField] private AudioSource[] textBlips; // Audio sources for playing text blip sfx. Number or sources should be divisible by 2
    [SerializeField] AudioClipBundle sfxBundle; // Better bundle containing sfx clips.
    [SerializeField] private FMODEvents eventManager; // FMOD event reference utility

    private EventInstance bgmEventInstance;

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);

            bgmEventInstance = RuntimeManager.CreateInstance(bgmEmitter.EventReference);
            bgmEventInstance.start();
            bgmEmitter.Play();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Converts between seconds and FMOD AHDSR envelope scale
    /// [0,1] seconds -> [0,1] ahdsr value
    /// (1,10] seconds -> (1,2] ahdsr value
    /// </summary>
    /// <param name="seconds"></param>
    /// <returns> AHDSR param value between 0 and 2 </returns>
    private static float ScaleToFMOD(float seconds)
    {
        if (seconds < 0f || seconds > 10f) throw new ArgumentOutOfRangeException();
        return (seconds <= 1f) ? seconds : (seconds / 10f) + 1f;
    }

    /// <summary>
    /// Play BGM track via FMOD
    /// </summary>
    /// <param name="trackName"> BGM parameter label</param>
    /// <param name="attack"> Fade in time between 0 and 10 seconds. </param>
    public void PlayBGM(string trackName, float attack = 0f)
    {
        bgmEventInstance.setParameterByName("Attack", ScaleToFMOD(attack));
        bgmEventInstance.setParameterByName("Release", ScaleToFMOD(0f));
        bgmEventInstance.setParameterByNameWithLabel("BGM", trackName);
        bgmEventInstance.getPlaybackState(out var state);
        if (state != PLAYBACK_STATE.PLAYING) bgmEventInstance.start();
    }

    /// <summary>
    /// Stop BGM track via FMOD
    /// </summary>
    /// <param name="release"> Fade out time between 0 and 10 seconds. </param>
    public void StopBGM(float release = 0f)
    {
        bgmEventInstance.setParameterByName("Release", ScaleToFMOD(release));
        bgmEventInstance.setParameterByNameWithLabel("BGM", "Stop");
    }

    public void PauseBGM(bool pause)
    {
        bgmEventInstance.setPaused(pause);
    }

    public void CrossfadeBGM(string FMODEventPath, float attack = 1f, float release = 1f)
    {
        bgmEventInstance.setParameterByName("Attack", ScaleToFMOD(attack));
        bgmEventInstance.setParameterByName("Release", ScaleToFMOD(release));
        bgmEventInstance.setParameterByNameWithLabel("BGM", FMODEventPath);
    }

    /// <summary>
    /// Plays an sfx once.
    /// </summary>
    /// <param name="clip">Clip to play.</param>
    public void PlaySFX(AudioClip clip)
    {
        if (clip == null) return;
        Debug.Log("PlaySFX by audio clip will be deprecated soon.");
        PlaySFX(FMODEvents.ClipToRef(clip));
    }

    public void PlaySFX(EventReference reference)
    {
        RuntimeManager.PlayOneShot(reference);
    }

    /// <summary>
    /// Plays an sfx once.
    /// </summary>
    /// <param name="clipName">Name of clip in sfx asset bundle to play.</param>
    public void PlaySFX(string clipName)
    {
        PlaySFX(FMODEvents.NameToRef(clipName));
    }

    public void PlayTextScrollSfx(AudioClip clip)
    {
        foreach(var source in textBlips)
        {
            if (!source.isPlaying)
            {
                source.PlayOneShot(clip);
                return;
            }
        }
        textBlips[0].PlayOneShot(clip);
    }
}
