using System;

namespace AirportFlow
{
    public enum AirportCue
    {
        Approach, Clearance, Gate, Touchdown, Service, Departure, Construction, Expansion,
        Reward, Congestion, Record, Relief
    }

    public sealed class AirportCueBudget
    {
        public const int Voices = 4;
        private const float GlobalGap = .16f;
        private readonly float[] last = new float[12];
        private readonly float[] ends = new float[Voices];
        private readonly int[] priorities = new int[Voices];
        private float next;

        public AirportCueBudget() => Reset();

        public void Reset()
        {
            for (int i = 0; i < last.Length; i++) last[i] = float.NegativeInfinity;
            Array.Clear(ends, 0, ends.Length);
            Array.Clear(priorities, 0, priorities.Length);
            next = 0;
        }

        public static int Priority(AirportCue cue) => cue switch
        {
            AirportCue.Record or AirportCue.Expansion or AirportCue.Reward => 3,
            AirportCue.Congestion or AirportCue.Relief or AirportCue.Departure => 2,
            AirportCue.Approach or AirportCue.Touchdown => 0,
            _ => 1
        };

        private static float Cooldown(AirportCue cue) => cue switch
        {
            AirportCue.Approach => 4.5f,
            AirportCue.Congestion => 14f,
            AirportCue.Relief => 10f,
            AirportCue.Expansion or AirportCue.Record => 4f,
            AirportCue.Clearance or AirportCue.Touchdown => 1.35f,
            _ => .8f
        };

        public bool CoolingDown(AirportCue cue, float now) => now - last[(int)cue] < Cooldown(cue);

        public int Acquire(AirportCue cue, float now, float length)
        {
            if (now < next || CoolingDown(cue, now)) return -1;
            int priority = Priority(cue), slot = -1;
            for (int i = 0; i < ends.Length; i++)
            {
                if (ends[i] <= now) { slot = i; break; }
                if (priorities[i] < priority && (slot == -1 || priorities[i] < priorities[slot] ||
                    (priorities[i] == priorities[slot] && ends[i] < ends[slot]))) slot = i;
            }
            if (slot < 0) return -1;
            ends[slot] = now + length;
            priorities[slot] = priority;
            last[(int)cue] = now;
            next = now + GlobalGap;
            return slot;
        }
    }

    public enum TrafficMoodChange { None, Busy, Clear }

    public sealed class TrafficMood
    {
        private float dwell;
        public float Tension { get; private set; }
        public bool Busy { get; private set; }

        public TrafficMoodChange Observe(float unscaledSeconds, float pressure, bool live)
        {
            float target = live ? Math.Max(0, Math.Min(1, pressure)) : 0;
            float weight = 1 - (float)Math.Exp(-unscaledSeconds * (target > Tension ? .38 : .25));
            Tension += (target - Tension) * weight;
            if (!live)
            {
                dwell = 0;
                return TrafficMoodChange.None;
            }
            bool crossed = Busy ? pressure <= .22f : pressure >= .55f;
            dwell = crossed ? dwell + unscaledSeconds : 0;
            if (dwell < (Busy ? 3f : 2f)) return TrafficMoodChange.None;
            Busy = !Busy;
            dwell = 0;
            return Busy ? TrafficMoodChange.Busy : TrafficMoodChange.Clear;
        }
    }
}
