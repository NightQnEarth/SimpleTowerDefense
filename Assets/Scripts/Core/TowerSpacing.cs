using System;

namespace SimpleTowerDefense.Core
{
    public static class TowerSpacing
    {
        public const float SpriteHalfWidth = 0.81f;
        public const float SpriteHalfHeight = 0.85f;
        const float Gap = 0.02f;
        const float RoadHalf = 171f / 512f;
        const float RoadEnd = 0.52f;
        const float Mouth = 42f / 256f;

        const int North = 1;
        const int East = 2;
        const int South = 4;
        const int West = 8;

        public static bool Near(Cell a, Cell b)
        {
            int dx = a.X - b.X;
            if (dx < 0)
                dx = -dx;
            int dy = a.Y - b.Y;
            if (dy < 0)
                dy = -dy;
            int reach = dx > dy ? dx : dy;
            return reach <= 1;
        }

        public static bool TryFit(Cell[] path, Cell cell, out Vec2 shift)
        {
            shift = Resolve(path, cell);
            if (Abs(shift.X) > 0.55f || Abs(shift.Y) > 0.55f)
                return false;
            return !Hits(path, cell, shift);
        }

        public static Vec2 PictureShift(Cell[] path, Cell cell)
        {
            Vec2 shift;
            TryFit(path, cell, out shift);
            return shift;
        }

        static Vec2 Resolve(Cell[] path, Cell cell)
        {
            float ox = 0f;
            float oy = 0f;
            for (int n = 0; n < 8; n++)
            {
                bool moved = false;
                if (path != null)
                {
                    for (int i = 0; i < path.Length; i++)
                    {
                        if (PushRoad(path, i, cell, ref ox, ref oy))
                            moved = true;
                    }
                }
                if (!moved)
                    break;
            }

            return new Vec2(ox, oy);
        }

        static bool Hits(Cell[] path, Cell cell, Vec2 shift)
        {
            if (path == null)
                return false;
            float cx = cell.X + 0.5f + shift.X;
            float cy = cell.Y + 0.5f + shift.Y;
            for (int i = 0; i < path.Length; i++)
            {
                Bounds(path, i, 0f, out float left, out float bottom, out float right, out float top);
                if (Overlap(cx, cy, left, bottom, right, top) > 0.001f)
                    return true;
            }

            return false;
        }

        static bool PushRoad(Cell[] path, int index, Cell cell, ref float ox, ref float oy)
        {
            Bounds(path, index, Gap, out float left, out float bottom, out float right, out float top);
            float cx = cell.X + 0.5f + ox;
            float cy = cell.Y + 0.5f + oy;
            float penX = Penetration(cx - SpriteHalfWidth, cx + SpriteHalfWidth, left, right);
            float penY = Penetration(cy - SpriteHalfHeight, cy + SpriteHalfHeight, bottom, top);
            if (penX <= 0f || penY <= 0f)
                return false;
            if (penX < penY)
                ox += cx < (left + right) * 0.5f ? -penX : penX;
            else
                oy += cy < (bottom + top) * 0.5f ? -penY : penY;
            return true;
        }

        static float Overlap(float cx, float cy, float left, float bottom, float right, float top)
        {
            float penX = Penetration(cx - SpriteHalfWidth, cx + SpriteHalfWidth, left, right);
            float penY = Penetration(cy - SpriteHalfHeight, cy + SpriteHalfHeight, bottom, top);
            if (penX <= 0f || penY <= 0f)
                return 0f;
            return penX < penY ? penX : penY;
        }

        static float Penetration(float boxMin, float boxMax, float zoneMin, float zoneMax)
        {
            float pen = Min(boxMax, zoneMax) - Max(boxMin, zoneMin);
            return pen > 0f ? pen : 0f;
        }

        static void Bounds(Cell[] path, int index, float pad, out float left, out float bottom, out float right, out float top)
        {
            Cell road = path[index];
            int piece = PieceAt(path, index);
            if (piece == EastWest)
            {
                Ends(path, index, out float low, out float high);
                float y0 = road.Y + 0.5f + Min(low, high) - RoadHalf;
                float y1 = road.Y + 0.5f + Max(low, high) + RoadHalf;
                left = road.X + 0.5f - RoadEnd - pad;
                right = road.X + 0.5f + RoadEnd + pad;
                bottom = y0 - pad;
                top = y1 + pad;
                return;
            }

            if (piece == NorthSouth)
            {
                Ends(path, index, out float low, out float high);
                float x0 = road.X + 0.5f + Min(low, high) - RoadHalf;
                float x1 = road.X + 0.5f + Max(low, high) + RoadHalf;
                left = x0 - pad;
                right = x1 + pad;
                bottom = road.Y + 0.5f - RoadEnd - pad;
                top = road.Y + 0.5f + RoadEnd + pad;
                return;
            }

            left = road.X - pad;
            bottom = road.Y - pad;
            right = road.X + 1f + pad;
            top = road.Y + 1f + pad;
        }

        static void Ends(Cell[] path, int index, out float low, out float high)
        {
            int piece = PieceAt(path, index);
            bool horizontal = piece == EastWest;
            int start = index;
            while (start > 0 && PieceAt(path, start - 1) == piece)
                start--;
            int end = index;
            while (end < path.Length - 1 && PieceAt(path, end + 1) == piece)
                end++;

            int lowIndex = Coord(path, start, horizontal) <= Coord(path, end, horizontal) ? start : end;
            int highIndex = lowIndex == start ? end : start;
            int lowOut = Outside(path, start, end, lowIndex, horizontal, true);
            int highOut = Outside(path, start, end, highIndex, horizontal, false);
            float offLow = lowOut >= 0 ? Facing(PieceAt(path, lowOut), horizontal, false) : 0f;
            float offHigh = highOut >= 0 ? Facing(PieceAt(path, highOut), horizontal, true) : 0f;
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

            float t0 = (here - lowEdge) / span;
            float t1 = (here + 1f - lowEdge) / span;
            low = offLow + (offHigh - offLow) * t0;
            high = offLow + (offHigh - offLow) * t1;
        }

        static int PieceAt(Cell[] path, int index)
        {
            int mask = 0;
            if (index > 0)
                mask |= Side(path[index - 1].X - path[index].X, path[index - 1].Y - path[index].Y);
            if (index < path.Length - 1)
                mask |= Side(path[index + 1].X - path[index].X, path[index + 1].Y - path[index].Y);
            if (mask == (East | South))
                return South | East;
            if (mask == (South | West))
                return South | West;
            if (mask == (East | North))
                return North | East;
            if (mask == (North | West))
                return North | West;
            if (mask == (North | South) || mask == North || mask == South)
                return NorthSouth;
            return EastWest;
        }

        const int NorthSouth = North | South;
        const int EastWest = East | West;

        static int Outside(Cell[] path, int start, int end, int cellIndex, bool horizontal, bool lowSide)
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

        static int Coord(Cell[] path, int index, bool horizontal)
        {
            return horizontal ? path[index].X : path[index].Y;
        }

        static float Facing(int piece, bool horizontal, bool highEnd)
        {
            int side = horizontal ? (highEnd ? West : East) : (highEnd ? South : North);
            return MouthOf(piece, side);
        }

        static float MouthOf(int piece, int side)
        {
            if (piece == (South | East) && side == South)
                return -Mouth;
            if (piece == (South | East) && side == East)
                return Mouth;
            if (piece == (South | West) && side == South)
                return Mouth;
            if (piece == (South | West) && side == West)
                return Mouth;
            if (piece == (North | East) && side == North)
                return -Mouth;
            if (piece == (North | East) && side == East)
                return -Mouth;
            if (piece == (North | West) && side == North)
                return Mouth;
            if (piece == (North | West) && side == West)
                return -Mouth;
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

        static float Abs(float value)
        {
            return value < 0f ? -value : value;
        }

        static float Min(float a, float b)
        {
            return a < b ? a : b;
        }

        static float Max(float a, float b)
        {
            return a > b ? a : b;
        }
    }
}
