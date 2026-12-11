using System;

namespace AirportFlow
{
    internal readonly struct AirfieldPoint
    {
        internal readonly float X, Y;
        internal AirfieldPoint(float x, float y) { X = x; Y = y; }
        internal static AirfieldPoint Lerp(AirfieldPoint a, AirfieldPoint b, float t) =>
            new AirfieldPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

        internal float DistanceSquared(AirfieldPoint other)
        {
            float x = X - other.X, y = Y - other.Y;
            return x * x + y * y;
        }
    }

    internal sealed partial class AirportGeography
    {
        internal readonly string Field, MainLabel, AuxLabel;
        internal readonly AirfieldPoint MainStart, MainEnd, AuxStart, AuxEnd;
        private readonly AirfieldPoint[] positions = new AirfieldPoint[AirportModel.Columns * AirportModel.Rows];
        private readonly float metresPerUnit;

        private AirportGeography(string field, string main, string auxiliary, float metresPerUnit,
            AirfieldPoint mainStart, AirfieldPoint mainEnd, AirfieldPoint auxStart, AirfieldPoint auxEnd, AirfieldPoint apron)
        {
            Field = field;
            MainLabel = main;
            AuxLabel = auxiliary;
            MainStart = mainStart;
            MainEnd = mainEnd;
            AuxStart = auxStart;
            AuxEnd = auxEnd;
            this.metresPerUnit = metresPerUnit;
            float dx = MainEnd.X - MainStart.X, dy = MainEnd.Y - MainStart.Y;
            float length = (float)Math.Sqrt(MainStart.DistanceSquared(MainEnd));
            var innerApron = new AirfieldPoint(apron.X - dy / length * .46f, apron.Y + dx / length * .46f);

            for (int y = 0; y < AirportModel.Rows; y++)
            for (int x = 0; x < AirportModel.Columns; x++)
            {
                float across = (x - 12.5f) / 15f;
                var runway = AirfieldPoint.Lerp(MainStart, MainEnd, across + .5f);
                var gateRow = new AirfieldPoint(innerApron.X + dx * across * .65f, innerApron.Y + dy * across * .65f);
                positions[AirportModel.Node(x, y)] = AirfieldPoint.Lerp(gateRow, runway, (y - 5) / 5f);
            }

            // The dedicated departure connector follows the secondary strip, including the long Polderbaan transfer.
            int accessColumn = AirportModel.X(AirportModel.AuxEntry);
            var junction = positions[AirportModel.Node(accessColumn, 7)];
            for (int y = 1; y < 7; y++)
                positions[AirportModel.Node(accessColumn, y)] = AirfieldPoint.Lerp(AuxStart, junction, (y - 1) / 6f);
        }

        internal AirfieldPoint At(int node) => positions[node];

        internal int Snap(float x, float y)
        {
            var point = new AirfieldPoint(x, y);
            float nearest = .48f * .48f;
            int selected = -1;
            for (int node = 0; node < positions.Length; node++)
            {
                if ((AirportModel.X(node) < 3 || AirportModel.X(node) > 22 ||
                    AirportModel.Y(node) < 2 || AirportModel.Y(node) > 9) && !AirportModel.RunwayNode(node)) continue;
                float distance = positions[node].DistanceSquared(point);
                if (distance >= nearest) continue;
                nearest = distance;
                selected = node;
            }
            return selected;
        }

        // Time is scaled for play while preserving the relative length of taxi segments.
        internal float TaxiLength(int from, int to)
        {
            float metres = (float)Math.Sqrt(At(from).DistanceSquared(At(to))) * metresPerUnit;
            return .65f + Math.Min(2.8f, metres / 480f);
        }
    }
}
