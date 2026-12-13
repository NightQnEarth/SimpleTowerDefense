using System;

namespace SimpleTowerDefense.Core
{
    public sealed class PolylinePath
    {
        readonly Vec2[] _points;
        readonly float[] _distanceAtPoint;

        public float Length { get; }

        public PolylinePath(Vec2[] points)
        {
            if (points == null || points.Length < 2)
                throw new ArgumentException("A path needs at least two points.");

            _points = (Vec2[])points.Clone();
            _distanceAtPoint = new float[points.Length];
            float length = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                length += Vec2.Distance(points[i - 1], points[i]);
                _distanceAtPoint[i] = length;
            }

            Length = length;
        }

        public Vec2 GetPosition(float distance)
        {
            if (distance <= 0f)
                return _points[0];
            if (distance >= Length)
                return _points[_points.Length - 1];

            for (int i = 1; i < _distanceAtPoint.Length; i++)
            {
                if (distance > _distanceAtPoint[i])
                    continue;

                float span = _distanceAtPoint[i] - _distanceAtPoint[i - 1];
                float t = span <= 0.00001f ? 0f : (distance - _distanceAtPoint[i - 1]) / span;
                return Vec2.Lerp(_points[i - 1], _points[i], t);
            }

            return _points[_points.Length - 1];
        }

        public Vec2 GetDirection(float distance)
        {
            if (Length <= 0.00001f)
                return new Vec2(1f, 0f);

            float ahead = distance >= Length ? Length : distance + 0.05f;
            float behind = ahead - 0.05f;
            if (behind < 0f)
                behind = 0f;
            Vec2 a = GetPosition(behind);
            Vec2 b = GetPosition(ahead);
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float mag = (float)Math.Sqrt(dx * dx + dy * dy);
            if (mag <= 0.00001f)
                return new Vec2(1f, 0f);
            return new Vec2(dx / mag, dy / mag);
        }
    }
}
