using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportFlow
{
    [DisallowMultipleComponent]
    public sealed class AirportSoundscape : MonoBehaviour
    {
        private const string Path = "AirportFlow/Audio/";
        private const string Preferences = "airport-flow.audio.";
        private readonly AudioSource[] beds = new AudioSource[4];
        private readonly AudioSource[] voices = new AudioSource[AirportCueBudget.Voices];
        private readonly AudioClip[] cues = new AudioClip[12];
        private readonly List<(AirportCue cue, float at)> pending = new List<(AirportCue, float)>(8);
        private readonly AirportCueBudget budget = new AirportCueBudget();
        private bool live, duck, active, interrupted, musicStarted, ambienceStarted, held, initialized;
        private float pressure, traffic, duckLevel = 1f;
        private volatile bool deviceChanged;
        private TrafficMood mood = new TrafficMood();

        public bool Music { get; private set; }
        public bool Effects { get; private set; }
        public bool Ambience { get; private set; }
        public float Tension => mood.Tension;
        public event Action<TrafficMoodChange> MoodChanged;
        public bool SystemInterrupted
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return AirportFlowAudioIsInterrupted() == 1;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            Music = PlayerPrefs.GetInt(Preferences + "music", 1) != 0;
            Effects = PlayerPrefs.GetInt(Preferences + "effects", 1) != 0;
            Ambience = PlayerPrefs.GetInt(Preferences + "ambience", 1) != 0;
            string[] names = { "Music", "Tension", "Airfield", "Engine" };
            for (int i = 0; i < names.Length; i++) beds[i] = Source(names[i]);
            for (int i = 0; i < voices.Length; i++) voices[i] = Source(null);
            for (int i = 0; i < cues.Length; i++) cues[i] = Clip(((AirportCue)i).ToString());
            initialized = true;
            AudioSettings.OnAudioConfigurationChanged += Reconfigure;
#if UNITY_IOS && !UNITY_EDITOR
            AirportFlowAudioObserve();
#endif
        }

        private static AudioClip Clip(string name)
        {
            var clip = Resources.Load<AudioClip>(Path + name);
            if (!clip) Debug.LogWarning("Airport Flow audio clip missing: " + name);
            return clip;
        }

        private AudioSource Source(string bed)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0;
            source.priority = bed == null ? 150 : 110;
            if (bed != null)
            {
                source.loop = true;
                source.clip = Clip(bed);
            }
            return source;
        }

        public void SetOperationalState(bool applicationActive, bool simulationLive, bool modal, float load, float moving)
        {
            active = applicationActive;
            live = simulationLive;
            duck = modal;
            pressure = load;
            traffic = moving;
        }

        public void ResetMood()
        {
            mood = new TrafficMood();
            pressure = traffic = 0;
            ClearEffects();
        }

        public void Suspend()
        {
            active = false;
            Hold();
        }

        public void RequestAudio()
        {
#if UNITY_IOS && !UNITY_EDITOR
            AirportFlowAudioRequestResume();
#endif
        }

        public void Queue(AirportCue cue)
        {
            if (!initialized || !active || interrupted || !Effects || !cues[(int)cue]) return;
            float now = Time.unscaledTime;
            if (budget.CoolingDown(cue, now)) return;
            foreach (var item in pending) if (item.cue == cue) return;
            if (pending.Count == 8)
            {
                int least = 0;
                for (int i = 1; i < pending.Count; i++)
                    if (AirportCueBudget.Priority(pending[i].cue) < AirportCueBudget.Priority(pending[least].cue)) least = i;
                if (AirportCueBudget.Priority(cue) <= AirportCueBudget.Priority(pending[least].cue)) return;
                pending.RemoveAt(least);
            }
            pending.Add((cue, now));
        }

        private void ClearEffects()
        {
            pending.Clear();
            budget.Reset();
            foreach (var source in voices) if (source) source.Stop();
        }

        private void Hold()
        {
            if (held) return;
            held = true;
            if (musicStarted) { beds[0].Pause(); beds[1].Pause(); }
            if (ambienceStarted) { beds[2].Pause(); beds[3].Pause(); }
            ClearEffects();
        }

        private void Reconfigure(bool changed)
        {
            if (changed) deviceChanged = true;
        }

        private void Update()
        {
#if UNITY_IOS && !UNITY_EDITOR
            interrupted = AirportFlowAudioIsInterrupted() != 0;
#endif
            if (!active || interrupted) { Hold(); return; }
            if (deviceChanged)
            {
                deviceChanged = false;
                foreach (var bed in beds) bed.Stop();
                musicStarted = ambienceStarted = false;
                ClearEffects();
            }
            if (Music) AdvancePair(0, ref musicStarted);
            if (Ambience) AdvancePair(2, ref ambienceStarted);
            held = false;

            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            var change = mood.Observe(dt, pressure, live);
            if (change != TrafficMoodChange.None)
            {
                Queue(change == TrafficMoodChange.Busy ? AirportCue.Congestion : AirportCue.Relief);
                MoodChanged?.Invoke(change);
            }
            duckLevel = Ease(duckLevel, duck ? .62f : 1, 2.5f * dt);
            Mix(0, Music ? .50f * duckLevel : 0, dt);
            Mix(1, Music ? .40f * mood.Tension * duckLevel : 0, dt);
            Mix(2, Ambience ? .32f * duckLevel : 0, dt);
            Mix(3, Ambience && live ? traffic * .43f * duckLevel : 0, dt);
            if (Effects) DispatchCue();
        }

        private void AdvancePair(int first, ref bool started)
        {
            if (!started)
            {
                double at = AudioSettings.dspTime + .10;
                for (int i = first; i < first + 2; i++) if (beds[i].clip) beds[i].PlayScheduled(at);
                started = true;
            }
            else if (held)
            {
                for (int i = first; i < first + 2; i++) if (beds[i].clip) beds[i].UnPause();
            }
        }

        private static float Ease(float current, float target, float rate) =>
            Mathf.Lerp(current, target, 1 - Mathf.Exp(-rate));

        private void Mix(int index, float goal, float dt)
        {
            var bed = beds[index];
            bed.volume = Ease(bed.volume, goal, dt * (goal == 0 ? 13f : 2.8f));
        }

        private void DispatchCue()
        {
            float now = Time.unscaledTime;
            for (int i = pending.Count - 1; i >= 0; i--)
                if (now - pending[i].at > 1.35f || budget.CoolingDown(pending[i].cue, now)) pending.RemoveAt(i);
            if (pending.Count == 0) return;
            int pick = 0;
            for (int i = 1; i < pending.Count; i++)
                if (AirportCueBudget.Priority(pending[i].cue) > AirportCueBudget.Priority(pending[pick].cue)) pick = i;
            var cue = pending[pick].cue;
            var clip = cues[(int)cue];
            int slot = budget.Acquire(cue, now, clip.length);
            if (slot < 0) return;
            pending.RemoveAt(pick);
            var voice = voices[slot];
            voice.Stop();
            voice.clip = clip;
            voice.volume = (cue == AirportCue.Approach ? .26f : cue == AirportCue.Congestion ? .35f : .49f) * duckLevel;
            voice.Play();
        }

        public void ToggleMusic()
        {
            Music = !Music;
            if (!Music) StopPair(0, ref musicStarted);
            Save("music", Music);
            RequestAudio();
        }

        public void ToggleAmbience()
        {
            Ambience = !Ambience;
            if (!Ambience) StopPair(2, ref ambienceStarted);
            Save("ambience", Ambience);
            RequestAudio();
        }

        private void StopPair(int first, ref bool started)
        {
            for (int i = first; i < first + 2; i++)
            {
                beds[i].volume = 0;
                beds[i].Stop();
            }
            started = false;
        }

        public void ToggleEffects()
        {
            Effects = !Effects;
            if (!Effects) ClearEffects();
            Save("effects", Effects);
            RequestAudio();
        }

        private static void Save(string name, bool value)
        {
            PlayerPrefs.SetInt(Preferences + name, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= Reconfigure;
#if UNITY_IOS && !UNITY_EDITOR
            AirportFlowAudioStopObserving();
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void AirportFlowAudioObserve();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void AirportFlowAudioStopObserving();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int AirportFlowAudioIsInterrupted();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void AirportFlowAudioRequestResume();
#endif
    }
}
