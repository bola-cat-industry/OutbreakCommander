using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace OutbreakCommander.Audio
{
    /// <summary>
    /// Musik-Playlist und Sprachausgabe.
    /// - Mehrere Stücke aus <see cref="MusicLibrary"/>: jedes läuft 2 Durchgänge, dann 4 s Überblendung zum nächsten.
    ///   Das erste Stück wird sofort erzeugt, die anderen im Hintergrund-Thread (kein längerer Spielstart).
    /// - Sprachansagen (Resources/Audio/Voice/*.wav) ducken die Musik, solange sie laufen.
    /// </summary>
    public partial class SynthAudioManager
    {
        private const int LoopsPerTrack = 2;
        private const float CrossfadeSeconds = 4f;
        private const float MusicBaseGain = 0.40f;

        private AudioSource _musicA;
        private AudioSource _musicB;
        private AudioSource _voiceSource;
        private bool _aIsActive = true;
        private float _musicDuck = 1f;
        private float _voiceDuck = 1f;
        private float _crossfade = 1f; // 1 = aktive Quelle voll
        private int _currentTrack;
        private float _trackTimeLeft;

        private AudioClip[] _trackClips;
        private float[][] _renderedTracks;
        private readonly Dictionary<string, AudioClip> _voiceClips = new Dictionary<string, AudioClip>();
        private readonly Queue<string> _voiceQueue = new Queue<string>();

        private void SetupMusicAndVoice()
        {
            _musicA = CreateMusicSource();
            _musicB = CreateMusicSource();
            _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.spatialBlend = 0f;
            _voiceSource.playOnAwake = false;

            int n = MusicLibrary.Tracks.Length;
            _trackClips = new AudioClip[n];
            _renderedTracks = new float[n][];

            // Erstes Stück sofort, damit der Titelbildschirm Musik hat
            _trackClips[0] = CreateClip(0, MusicLibrary.Render(MusicLibrary.Tracks[0]));
            for (int i = 1; i < n; i++)
            {
                int idx = i;
                Task.Run(() => _renderedTracks[idx] = MusicLibrary.Render(MusicLibrary.Tracks[idx]));
            }

            StartTrack(0, _musicA);
        }

        private AudioSource CreateMusicSource()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            return src;
        }

        private static AudioClip CreateClip(int index, float[] samples)
        {
            var clip = AudioClip.Create($"Music_{MusicLibrary.Tracks[index].Name}", samples.Length, 1, MusicLibrary.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void StartTrack(int index, AudioSource src)
        {
            _currentTrack = index;
            src.clip = _trackClips[index];
            src.Play();
            _trackTimeLeft = src.clip.length * LoopsPerTrack;
        }

        private void Update()
        {
            // Im Hintergrund fertig gewordene Stücke in AudioClips umwandeln (nur im Hauptthread erlaubt)
            for (int i = 0; i < _renderedTracks.Length; i++)
            {
                if (_trackClips[i] == null && _renderedTracks[i] != null)
                {
                    _trackClips[i] = CreateClip(i, _renderedTracks[i]);
                    _renderedTracks[i] = null;
                }
            }

            float dt = Time.unscaledDeltaTime;
            _trackTimeLeft -= dt;
            if (_trackTimeLeft <= 0f && _crossfade >= 1f)
            {
                int next = NextReadyTrack();
                if (next != _currentTrack)
                {
                    _aIsActive = !_aIsActive;
                    StartTrack(next, _aIsActive ? _musicA : _musicB);
                    _crossfade = 0f;
                }
                else
                {
                    _trackTimeLeft = _trackClips[_currentTrack].length;
                }
            }

            if (_crossfade < 1f)
            {
                _crossfade = Mathf.Min(1f, _crossfade + dt / CrossfadeSeconds);
                if (_crossfade >= 1f) (_aIsActive ? _musicB : _musicA).Stop();
            }

            // Sprachansagen: nacheinander abspielen, Musik solange leiser
            if (!_voiceSource.isPlaying && _voiceQueue.Count > 0)
            {
                var clip = LoadVoice(_voiceQueue.Dequeue());
                if (clip != null) _voiceSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * 1.3f));
            }
            float targetVoiceDuck = _voiceSource.isPlaying ? 0.35f : 1f;
            _voiceDuck = Mathf.MoveTowards(_voiceDuck, targetVoiceDuck, dt * 2.5f);

            float baseVol = musicVolume * MusicBaseGain * _musicDuck * _voiceDuck;
            var active = _aIsActive ? _musicA : _musicB;
            var fading = _aIsActive ? _musicB : _musicA;
            active.volume = baseVol * _crossfade;
            fading.volume = baseVol * (1f - _crossfade);
        }

        private int NextReadyTrack()
        {
            int n = _trackClips.Length;
            for (int k = 1; k <= n; k++)
            {
                int idx = (_currentTrack + k) % n;
                if (_trackClips[idx] != null) return idx;
            }
            return _currentTrack;
        }

        /// <summary>Ansagen, die tatsächlich gesprochen werden: „Strategischer Start geortet“.</summary>
        private static readonly HashSet<string> SpokenVoices = new HashSet<string> { "nuke_detected" };

        /// <summary>Sprachansage abspielen (z. B. "nuke_detected"). Gleiche Ansage nicht doppelt einreihen.</summary>
        public void PlayVoice(string id)
        {
            // Nur die wirklich kritische Ansage wird gesprochen; alles andere (Mutationen, Wellen, Nachschub …)
            // steht ohnehin als Banner/Meldung auf dem Bildschirm.
            if (!SpokenVoices.Contains(id)) return;
            if (string.IsNullOrEmpty(id) || !Core.GameSettings.VoiceEnabled || _voiceQueue.Contains(id) || _voiceQueue.Count > 3) return;
            _voiceQueue.Enqueue(id);
        }

        private AudioClip LoadVoice(string id)
        {
            if (_voiceClips.TryGetValue(id, out var clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>($"Audio/Voice/{id}");
            _voiceClips[id] = clip;
            return clip;
        }

        /// <summary>Name des laufenden Stücks (für Anzeige/Diagnose).</summary>
        public string CurrentTrackName => MusicLibrary.Tracks[_currentTrack].Name;
    }
}
