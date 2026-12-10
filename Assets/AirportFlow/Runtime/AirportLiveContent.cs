using System;

namespace AirportFlow
{
    [Serializable]
    internal sealed class AirportLiveContent
    {
        internal const int MaxBytes = 8192;
        internal const int Schema = 1;

        public int schema, revision;
        public float[] flightIntervals, mediumRates;
        public float firstEventAt, eventInterval;

        internal static readonly AirportLiveContent BuiltIn = new AirportLiveContent
        {
            schema = Schema,
            revision = 0,
            flightIntervals = new[] { 30f, 23f, 18f, 12.5f },
            mediumRates = new[] { 0f, .24f, .38f, .48f },
            firstEventAt = 145f,
            eventInterval = 105f
        };

        internal bool IsValid()
        {
            if (schema != Schema || revision < 1 || flightIntervals?.Length != 4 || mediumRates?.Length != 4 ||
                !InRange(firstEventAt, 120f, 300f) || !InRange(eventInterval, 90f, 240f) || mediumRates[0] != 0f)
                return false;

            for (int stage = 0; stage < 4; stage++)
            {
                float minInterval = stage == 0 ? 25f : 10f;
                if (!InRange(flightIntervals[stage], minInterval, 60f) || !InRange(mediumRates[stage], 0f, .7f))
                    return false;
                if (stage > 0 && (flightIntervals[stage] > flightIntervals[stage - 1] ||
                    mediumRates[stage] < mediumRates[stage - 1]))
                    return false;
            }
            return true;
        }

        private static bool InRange(float value, float min, float max) => value >= min && value <= max;
    }
}
