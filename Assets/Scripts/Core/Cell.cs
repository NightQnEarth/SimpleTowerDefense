using System;
using System.Collections.Generic;

namespace SimpleTowerDefense.Core
{
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Y;

        public Cell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(Cell other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is Cell other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (X * 397) ^ Y;
        }
    }

    public static class GridMap
    {
        public static Vec2 Center(Cell cell)
        {
            return new Vec2(cell.X + 0.5f, cell.Y + 0.5f);
        }

        public static Cell FromPoint(Vec2 point)
        {
            return new Cell((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
        }
    }
}
