using System.Collections.Generic;
using UnityEngine;
using Xingzhe.Arena;

namespace Xingzhe.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioCuePlaceholder : MonoBehaviour
    {
        private readonly Dictionary<CombatSound, AudioClip> _clips = new Dictionary<CombatSound, AudioClip>();
        private KuaihuolinEncounter _encounter;
        private AudioSource _source;

        private void Start() => Connect();
        private void OnEnable() => Connect();

        private void Connect()
        {
            if (_encounter != null)
                return;
            var driver = GetComponent<KuaihuolinEncounterDriver>();
            if (driver == null || driver.Encounter == null)
                return;

            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _encounter = driver.Encounter;
            _encounter.Cues.Emitted += Play;
            _encounter.RoundReset += StopClips;
        }

        private void Play(CombatCueEvent cue)
        {
            CombatSound sound = CombatSoundBank.Map(cue.Type);
            if (sound == CombatSound.None || _source == null || !_source.isActiveAndEnabled)
                return;
            if (!_clips.TryGetValue(sound, out AudioClip clip))
            {
                float[] pcm = CombatSoundBank.Render(sound);
                clip = AudioClip.Create(sound.ToString(), pcm.Length, 1, CombatSoundBank.SampleRate, false);
                if (!clip.SetData(pcm, 0))
                {
                    Destroy(clip);
                    return;
                }
                _clips.Add(sound, clip);
            }
            _source.PlayOneShot(clip, 0.48f);
        }

        private void StopClips()
        {
            if (_source != null)
                _source.Stop();
        }

        private void OnDisable()
        {
            if (_encounter == null)
                return;
            _encounter.Cues.Emitted -= Play;
            _encounter.RoundReset -= StopClips;
            _encounter = null;
            StopClips();
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in _clips.Values)
                Destroy(clip);
            _clips.Clear();
        }
    }
}
