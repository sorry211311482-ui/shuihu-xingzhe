#if UNITY_5_3_OR_NEWER
using UnityEngine;
using Xingzhe.Progression;
using Cue = Xingzhe.Progression.ShiHengSpeech.Cue;

namespace Xingzhe.Arena
{
    public sealed partial class HighwayView
    {
        AudioSource voice;
        AudioClip[] voiceClips;
        Cue spokenCue;

        void BuildSpeechAudio()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.volume = .9f;
            voiceClips = new[]
            {
                null,
                Resources.Load<AudioClip>("ShiHeng/Entrance"),
                Resources.Load<AudioClip>("ShiHeng/HalfHealth"),
                Resources.Load<AudioClip>("ShiHeng/CallAllies"),
                Resources.Load<AudioClip>("ShiHeng/StandAlone")
            };
        }

        void RefreshSpeech()
        {
            var cue = h.LiveBoss() == null ? Cue.None : h.Speech.Current;
            if (cue != spokenCue)
            {
                voice.Stop();
                spokenCue = cue;
                voice.clip = voiceClips[(int)cue];
                if (voice.clip) voice.Play();
            }

            // Match a natural finish even when hitstop slows down the subtitle timer.
            speech.text = cue != Cue.None && (!voice.clip || voice.isPlaying)
                ? "石横   " + h.Speech.Line : "";
        }

        void StopSpeech()
        {
            if (voice)
            {
                voice.Stop();
                voice.clip = null;
            }
            spokenCue = Cue.None;
            if (speech) speech.text = "";
        }
    }
}
#endif
