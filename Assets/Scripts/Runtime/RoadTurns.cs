using SimpleTowerDefense.Core;
using UnityEngine;

namespace SimpleTowerDefense.Game
{
    public enum RoadPiece
    {
        NorthSouth,
        EastWest,
        SouthEast,
        SouthWest,
        NorthEast,
        NorthWest
    }

    public static class RoadTurns
    {
        public const float MouthShift = 42f / 256f;
        public const float HalfWidth = 171f / 512f;
        public const float EndOverlap = 0.52f;

        const int North = 1;
        const int East = 2;
        const int South = 4;
        const int West = 8;

        public static int Cross(int inX, int inY, int outX, int outY)
        {
            return outX * inY - outY * inX;
        }

        public static RoadPiece PieceAt(Cell[] path, int index)
        {
            int mask = 0;
            if (index > 0)
                mask |= Side(path[index - 1].X - path[index].X, path[index - 1].Y - path[index].Y);
            if (index < path.Length - 1)
                mask |= Side(path[index + 1].X - path[index].X, path[index + 1].Y - path[index].Y);
            if (mask == (East | South))
                return RoadPiece.SouthEast;
            if (mask == (South | West))
                return RoadPiece.SouthWest;
            if (mask == (East | North))
                return RoadPiece.NorthEast;
            if (mask == (North | West))
                return RoadPiece.NorthWest;
            if (mask == (North | South) || mask == North || mask == South)
                return RoadPiece.NorthSouth;
            return RoadPiece.EastWest;
        }

        public static bool IsStraight(RoadPiece piece)
        {
            return piece == RoadPiece.NorthSouth || piece == RoadPiece.EastWest;
        }

        public static float ArcRadius
        {
            get { return 0.5f + MouthShift; }
        }

        public static Vec2 Along(Cell[] path, float distance)
        {
            if (path == null || path.Length == 0)
                return new Vec2();
            if (path.Length == 1 || distance <= 0f)
                return CellPoint(path, 0, 0.5f);
            float end = path.Length - 1f;
            if (distance >= end)
                return CellPoint(path, path.Length - 1, 0.5f);
            int segment = (int)Mathf.Floor(distance);
            return OnRoad(path, segment, distance - segment);
        }

        public static float FootLift(float spriteHeight)
        {
            return Mathf.Max(0f, spriteHeight * 0.5f - HalfWidth);
        }

        public static Vec2 PlaceWalker(Cell[] path, float distance, float spriteHeight)
        {
            Vec2 on = Along(path, distance);
            float lift = FootLift(spriteHeight) * HorizontalShare(path, distance);
            return new Vec2(on.X, on.Y + lift);
        }

        public static float HorizontalShare(Cell[] path, float distance)
        {
            float aheadDistance = distance + 0.05f;
            float behindDistance = distance - 0.05f;
            if (behindDistance < 0f)
                behindDistance = 0f;
            Vec2 ahead = Along(path, aheadDistance);
            Vec2 behind = Along(path, behindDistance);
            float dx = Mathf.Abs(ahead.X - behind.X);
            float dy = Mathf.Abs(ahead.Y - behind.Y);
            float sum = dx + dy;
            if (sum <= 0.0001f)
                return 1f;
            return dx / sum;
        }

        public static Vec2 PlaceOnRoad(Cell[] path, Vec2 sim)
        {
            float distance = DistanceOf(path, sim);
            if (distance < 0f)
                return sim;
            return Along(path, distance);
        }

        public static float DistanceOf(Cell[] path, Vec2 sim)
        {
            if (path == null || path.Length == 0)
                return -1f;
            if (path.Length == 1)
                return 0f;

            float best = float.MaxValue;
            int bestSegment = 0;
            float bestT = 0f;
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vec2 a = GridMap.Center(path[i]);
                Vec2 b = GridMap.Center(path[i + 1]);
                float dx = b.X - a.X;
                float dy = b.Y - a.Y;
                float len2 = dx * dx + dy * dy;
                float t = len2 <= 0.00001f ? 0f : ((sim.X - a.X) * dx + (sim.Y - a.Y) * dy) / len2;
                float clamped = Mathf.Clamp01(t);
                float px = a.X + dx * clamped;
                float py = a.Y + dy * clamped;
                float dist2 = (sim.X - px) * (sim.X - px) + (sim.Y - py) * (sim.Y - py);
                if (dist2 < best)
                {
                    best = dist2;
                    bestSegment = i;
                    bestT = clamped;
                }
            }

            if (best > 0.0001f)
                return -1f;
            return bestSegment + bestT;
        }

        public static Vec2 OnRoad(Cell[] path, int segment, float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0.5f)
                return CellPoint(path, segment, 0.5f + t);
            return CellPoint(path, segment + 1, t - 0.5f);
        }

        public static Vec2 CellPoint(Cell[] path, int index, float u)
        {
            u = Mathf.Clamp01(u);
            if (path == null || index < 0 || index >= path.Length)
                return new Vec2();

            Cell cell = path[index];
            RoadPiece piece = PieceAt(path, index);
            if (IsStraight(piece))
                return StraightPoint(path, index, u);

            int incoming = TravelSide(path, index, false);
            int outgoing = TravelSide(path, index, true);
            Vec2 center = ArcCenter(piece, cell);
            Vec2 from = MouthPoint(piece, cell, incoming);
            Vec2 to = MouthPoint(piece, cell, outgoing);
            float a0 = Mathf.Atan2(from.Y - center.Y, from.X - center.X);
            float a1 = Mathf.Atan2(to.Y - center.Y, to.X - center.X);
            float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float angle = a0 + delta * u;
            float radius = ArcRadius;
            return new Vec2(center.X + Mathf.Cos(angle) * radius, center.Y + Mathf.Sin(angle) * radius);
        }

        public static Vec2 ArcCenter(RoadPiece piece, Cell cell)
        {
            if (piece == RoadPiece.SouthEast)
                return new Vec2(cell.X + 1f, cell.Y);
            if (piece == RoadPiece.SouthWest)
                return new Vec2(cell.X, cell.Y);
            if (piece == RoadPiece.NorthEast)
                return new Vec2(cell.X + 1f, cell.Y + 1f);
            return new Vec2(cell.X, cell.Y + 1f);
        }

        static Vec2 StraightPoint(Cell[] path, int index, float u)
        {
            Cell cell = path[index];
            StraightEnds(path, index, out float low, out float high);
            int incoming = TravelSide(path, index, false);
            float geo = Mathf.Lerp(EdgeGeo(incoming), EdgeGeo(Opposite(incoming)), u);
            float offset = Mathf.Lerp(low, high, geo);
            if (PieceAt(path, index) == RoadPiece.EastWest)
            {
                float x = incoming == West ? cell.X + u : cell.X + 1f - u;
                return new Vec2(x, cell.Y + 0.5f + offset);
            }

            float y = incoming == South ? cell.Y + u : cell.Y + 1f - u;
            return new Vec2(cell.X + 0.5f + offset, y);
        }

        static float EdgeGeo(int side)
        {
            return side == East || side == North ? 1f : 0f;
        }

        static int TravelSide(Cell[] path, int index, bool outgoing)
        {
            if (outgoing)
            {
                if (index < path.Length - 1)
                    return Side(path[index + 1].X - path[index].X, path[index + 1].Y - path[index].Y);
                return Side(path[index].X - path[index - 1].X, path[index].Y - path[index - 1].Y);
            }

            if (index > 0)
                return Side(path[index - 1].X - path[index].X, path[index - 1].Y - path[index].Y);
            return Opposite(Side(path[index + 1].X - path[index].X, path[index + 1].Y - path[index].Y));
        }

        static int Opposite(int side)
        {
            if (side == North)
                return South;
            if (side == South)
                return North;
            if (side == East)
                return West;
            return East;
        }

        static Vec2 MouthPoint(RoadPiece piece, Cell cell, int side)
        {
            float shift = Mouth(piece, side);
            if (side == North)
                return new Vec2(cell.X + 0.5f + shift, cell.Y + 1f);
            if (side == South)
                return new Vec2(cell.X + 0.5f + shift, cell.Y);
            if (side == East)
                return new Vec2(cell.X + 1f, cell.Y + 0.5f + shift);
            return new Vec2(cell.X, cell.Y + 0.5f + shift);
        }

        public static void StraightEnds(Cell[] path, int index, out float low, out float high)
        {
            low = 0f;
            high = 0f;
            if (path == null || index < 0 || index >= path.Length)
                return;

            RoadPiece piece = PieceAt(path, index);
            bool horizontal = piece == RoadPiece.EastWest;
            int start = index;
            while (start > 0 && PieceAt(path, start - 1) == piece)
                start--;
            int end = index;
            while (end < path.Length - 1 && PieceAt(path, end + 1) == piece)
                end++;

            int lowIndex = Coord(path, start, horizontal) <= Coord(path, end, horizontal) ? start : end;
            int highIndex = lowIndex == start ? end : start;
            int lowOut = Neighbor(path, start, end, lowIndex, horizontal, true);
            int highOut = Neighbor(path, start, end, highIndex, horizontal, false);
            float offLow = lowOut >= 0 ? FacingMouth(PieceAt(path, lowOut), horizontal, false) : 0f;
            float offHigh = highOut >= 0 ? FacingMouth(PieceAt(path, highOut), horizontal, true) : 0f;
            if (lowOut < 0)
                offLow = offHigh;
            if (highOut < 0)
                offHigh = offLow;

            float lowEdge = Coord(path, lowIndex, horizontal);
            float highEdge = Coord(path, highIndex, horizontal) + 1f;
            float span = highEdge - lowEdge;
            float here = Coord(path, index, horizontal);
            if (span <= 0.001f)
            {
                low = offLow;
                high = offHigh;
                return;
            }

            low = Mathf.Lerp(offLow, offHigh, (here - lowEdge) / span);
            high = Mathf.Lerp(offLow, offHigh, (here + 1f - lowEdge) / span);
        }

        static int Coord(Cell[] path, int index, bool horizontal)
        {
            return horizontal ? path[index].X : path[index].Y;
        }

        static int Neighbor(Cell[] path, int start, int end, int cellIndex, bool horizontal, bool lowSide)
        {
            int here = Coord(path, cellIndex, horizontal);
            int before = start - 1;
            int after = end + 1;
            if (Matches(path, before, horizontal, here, lowSide))
                return before;
            if (Matches(path, after, horizontal, here, lowSide))
                return after;
            return -1;
        }

        static bool Matches(Cell[] path, int candidate, bool horizontal, int here, bool lowSide)
        {
            if (candidate < 0 || candidate >= path.Length)
                return false;
            int delta = Coord(path, candidate, horizontal) - here;
            return lowSide ? delta == -1 : delta == 1;
        }

        static float FacingMouth(RoadPiece piece, bool horizontal, bool highEnd)
        {
            int side = horizontal ? (highEnd ? West : East) : (highEnd ? South : North);
            return Mouth(piece, side);
        }

        static float Mouth(RoadPiece piece, int side)
        {
            float k = MouthShift;
            if (piece == RoadPiece.SouthEast && side == South)
                return -k;
            if (piece == RoadPiece.SouthEast && side == East)
                return k;
            if (piece == RoadPiece.SouthWest && side == South)
                return k;
            if (piece == RoadPiece.SouthWest && side == West)
                return k;
            if (piece == RoadPiece.NorthEast && side == North)
                return -k;
            if (piece == RoadPiece.NorthEast && side == East)
                return -k;
            if (piece == RoadPiece.NorthWest && side == North)
                return k;
            if (piece == RoadPiece.NorthWest && side == West)
                return -k;
            return 0f;
        }

        static int Side(int dx, int dy)
        {
            if (dy > 0)
                return North;
            if (dx > 0)
                return East;
            if (dy < 0)
                return South;
            if (dx < 0)
                return West;
            return 0;
        }
    }
}
