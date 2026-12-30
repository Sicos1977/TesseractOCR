//
// GeometryExtensions.cs
//
// Author: Kees van Spelde <sicos2002@hotmail.com>
//
// Copyright 2021-2027 Kees van Spelde
//
// Licensed under the Apache License, Version 2.0 (the "License");
//
// - You may not use this file except in compliance with the License.
// - You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
//
// Adapted from RapidOcrNet by BobLd and RapidOCR contributors; namespace and
// model path changes. See NOTICE.txt for upstream attribution.
//
using System.Buffers;
using SkiaSharp;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Provides geometric operations used for text bounding boxes.
/// </summary>
internal static class GeometryExtensions
{
    #region Ccw
    /// <summary>
    ///     Return true if the points are in counter-clockwise order.
    /// </summary>
    /// <param name="point1">The first point.</param>
    /// <param name="point2">The second point.</param>
    /// <param name="point3">The third point.</param>
    private static bool Ccw(in SKPoint point1, in SKPoint point2, in SKPoint point3)
    {
        return (point2.X - point1.X) * (point3.Y - point1.Y) > (point2.Y - point1.Y) * (point3.X - point1.X);
    }
    #endregion

    /// <summary>
    ///     Orders points by X coordinate and then Y coordinate.
    /// </summary>
    private sealed class PdfPointXyComparer : IComparer<SKPoint>
    {
        #region Fields
        /// <summary>
        ///     The shared point comparer.
        /// </summary>
        public static readonly PdfPointXyComparer Instance = new();
        #endregion

        #region Compare
        /// <summary>
        ///     Compares two points by their X and Y coordinates.
        /// </summary>
        public int Compare(SKPoint p1, SKPoint p2)
        {
            var comp = p1.X.CompareTo(p2.X);
            return comp == 0 ? p1.Y.CompareTo(p2.Y) : comp;
        }
        #endregion
    }

    #region PolarAngle
    /// <summary>
    ///     Calculates the angle from the first point to the second modulo pi.
    /// </summary>
    private static float PolarAngle(SKPoint point1, SKPoint point2)
    {
        // This is used for grouping, we could use Math.Round()
        return MathF.Atan2(point2.Y - point1.Y, point2.X - point1.X) % MathF.PI;
    }
    #endregion

    #region GrahamScan
    /// <summary>
    ///     Algorithm to find the convex hull of the set of points with time complexity O(n log n).
    /// </summary>
    public static IReadOnlyCollection<SKPoint> GrahamScan(SKPoint[] points)
    {
        if (points is null || points.Length == 0)
            throw new ArgumentException("GrahamScan(): points cannot be null and must contain at least one point.",
                nameof(points));

        if (points.Length < 3) return points;

        Array.Sort(points, PdfPointXyComparer.Instance);

        var p0 = points[0];
        var groups = points.Skip(1)
            .GroupBy(p => PolarAngle(p0, p))
            .OrderBy(g => g.Key)
            .ToArray();

        var sortedPoints = ArrayPool<SKPoint>.Shared.Rent(groups.Length);

        try
        {
            for (var i = 0; i < groups.Length; i++)
            {
                var group = groups[i];
                if (group.Count() == 1)
                    sortedPoints[i] = group.First();
                else
                    // if more than one point has the same angle, 
                    // remove all but the one that is farthest from P0
                    sortedPoints[i] = group.MaxBy(p =>
                    {
                        var dx = p.X - p0.X;
                        var dy = p.Y - p0.Y;
                        return dx * dx + dy * dy;
                    });
            }

            if (groups.Length < 2) return [p0, sortedPoints[0]];

            var stack = new Stack<SKPoint>();
            stack.Push(p0);
            stack.Push(sortedPoints[0]);
            stack.Push(sortedPoints[1]);

            for (var i = 2; i < groups.Length; i++)
            {
                var point = sortedPoints[i];
                while (stack.Count > 1 && !Ccw(stack.ElementAt(1), stack.Peek(), in point)) stack.Pop();

                stack.Push(point);
            }

            return stack;
        }
        finally
        {
            ArrayPool<SKPoint>.Shared.Return(sortedPoints);
        }
    }
    #endregion

    #region MinimumAreaRectangle
    /// <summary>
    ///     Algorithm to find the (oriented) minimum area rectangle (MAR) by first finding the convex hull of the points
    ///     and then finding its MAR.
    /// </summary>
    /// <param name="points">The points.</param>
    public static SKPoint[] MinimumAreaRectangle(SKPoint[] points)
    {
        if (points is null || points.Length == 0) throw new ArgumentException("MinimumAreaRectangle(): points cannot be null and must contain at least one point.", nameof(points));

        return ParametricPerpendicularProjection([.. GrahamScan([.. points.Distinct()])]);
    }
    #endregion

    #region ParametricPerpendicularProjection
    /// <summary>
    ///     Algorithm to find a minimal bounding rectangle (MBR) such that the MBR corresponds to a rectangle
    ///     with smallest possible area completely enclosing the polygon.
    ///     <para>From 'A Fast Algorithm for Generating a Minimal Bounding Rectangle' by Lennert D. Den Boer.</para>
    /// </summary>
    /// <param name="polygon">
    ///     Polygon P is assumed to be both simple and convex, and to contain no duplicate (coincident) vertices.
    ///     The vertices of P are assumed to be in strict cyclic sequential order, either clockwise or
    ///     counter-clockwise relative to the origin P0.
    /// </param>
    private static SKPoint[] ParametricPerpendicularProjection(ReadOnlySpan<SKPoint> polygon)
    {
        if (polygon.Length == 0) throw new ArgumentException("ParametricPerpendicularProjection(): polygon cannot be null and must contain at least one point.", nameof(polygon));

        if (polygon.Length == 1) return [polygon[0], polygon[0]];

        if (polygon.Length == 2) return [polygon[0], polygon[1]];

        Span<float> mrb = stackalloc float[8];

        var amin = float.PositiveInfinity;
        var j = 1;
        var k = 0;

        var qx = float.NaN;
        var qy = float.NaN;
        var r0X = float.NaN;
        var r0Y = float.NaN;
        var r1X = float.NaN;
        var r1Y = float.NaN;

        while (true)
        {
            var pk = polygon[k];
            var pj = polygon[j];

            var vX = pj.X - pk.X;
            var vY = pj.Y - pk.Y;
            var r = 1.0f / (vX * vX + vY * vY);

            float tmin = 1;
            float tmax = 0;
            float smax = 0;
            var l = -1;
            float uX;
            float uY;

            for (j = 0; j < polygon.Length; j++)
            {
                pj = polygon[j];
                uX = pj.X - pk.X;
                uY = pj.Y - pk.Y;
                var t = (uX * vX + uY * vY) * r;

                var ptX = t * vX + pk.X;
                var ptY = t * vY + pk.Y;
                uX = ptX - pj.X;
                uY = ptY - pj.Y;

                var s = uX * uX + uY * uY;

                if (t < tmin)
                {
                    tmin = t;
                    r0X = ptX;
                    r0Y = ptY;
                }

                if (t > tmax)
                {
                    tmax = t;
                    r1X = ptX;
                    r1Y = ptY;
                }

                if (s > smax)
                {
                    smax = s;
                    qx = ptX;
                    qy = ptY;
                    l = j;
                }
            }

            if (l != -1)
            {
                var pl = polygon[l];
                var plMinusQx = pl.X - qx;
                var plMinusQy = pl.Y - qy;

                var r2X = r1X + plMinusQx;
                var r2Y = r1Y + plMinusQy;

                var r3X = r0X + plMinusQx;
                var r3Y = r0Y + plMinusQy;

                uX = r1X - r0X;
                uY = r1Y - r0Y;

                var a = (uX * uX + uY * uY) * smax;

                if (a < amin)
                {
                    amin = a;

                    mrb[0] = r0X;
                    mrb[1] = r0Y;
                    mrb[2] = r1X;
                    mrb[3] = r1Y;
                    mrb[4] = r2X;
                    mrb[5] = r2Y;
                    mrb[6] = r3X;
                    mrb[7] = r3Y;
                }
            }

            k++;
            j = k + 1;

            if (j == polygon.Length) j = 0;
            if (k == polygon.Length) break;
        }

        return
        [
            new SKPoint(mrb[4], mrb[5]),
            new SKPoint(mrb[6], mrb[7]),
            new SKPoint(mrb[2], mrb[3]),
            new SKPoint(mrb[0], mrb[1])
        ];
    }
    #endregion

    #region GetSize
    /// <summary>
    ///     Calculates the width and height of a four-point rectangle.
    /// </summary>
    /// <param name="points">The rectangle vertices.</param>
    /// <param name="width"><see cref="float.NaN" /> if not valid.</param>
    /// <param name="height"><see cref="float.NaN" /> if not valid.</param>
    public static void GetSize(SKPoint[] points, out float width, out float height)
    {
        if (points.Length < 4)
        {
            width = float.NaN;
            height = float.NaN;
            return;
        }
            
        var topLeft = points[0];
        var bottomLeft = points[2];
        var bottomRight = points[3];

        width = MathF.Sqrt((bottomLeft.X - bottomRight.X) * (bottomLeft.X - bottomRight.X) + (bottomLeft.Y - bottomRight.Y) * (bottomLeft.Y - bottomRight.Y));
        height = MathF.Sqrt((bottomLeft.X - topLeft.X) * (bottomLeft.X - topLeft.X) + (bottomLeft.Y - topLeft.Y) * (bottomLeft.Y - topLeft.Y));
    }
    #endregion
}