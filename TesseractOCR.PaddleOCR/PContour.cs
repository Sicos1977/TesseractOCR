//
// PContour.cs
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
// See https://github.com/BobLd/PContourNet

using System.Runtime.InteropServices;
using SkiaSharp;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Finds and simplifies contours in binary images.
/// </summary>
internal static class PContour
{
    #region Consts
    /// <summary>
    ///     Number of neighboring pixels examined when following a contour.
    /// </summary>
    private const int NPixelNeighbor = 8;
    #endregion

    #region NeighborIdToIndex
    /// <summary>
    ///     Give pixel neighborhood counter-clockwise ID's for easier access with findContour algorithm.
    /// </summary>
    private static void NeighborIdToIndex(int i, int j, int id, out int x, out int y)
    {
        switch (id)
        {
            case 0:
                x = i;
                y = j + 1;
                return;
            case 1:
                x = i - 1;
                y = j + 1;
                return;
            case 2:
                x = i - 1;
                y = j;
                return;
            case 3:
                x = i - 1;
                y = j - 1;
                return;
            case 4:
                x = i;
                y = j - 1;
                return;
            case 5:
                x = i + 1;
                y = j - 1;
                return;
            case 6:
                x = i + 1;
                y = j;
                return;
            case 7:
                x = i + 1;
                y = j + 1;
                return;
            default:
                throw new ArgumentOutOfRangeException($"Could not find position for id '{id}'. Value should be between 0 and 7 inclusive.", nameof(id));
        }
    }
    #endregion

    #region NeighborIndexToId
    /// <summary>
    ///     Maps a neighboring pixel coordinate to its neighborhood identifier.
    /// </summary>
    private static int NeighborIndexToId(int i0, int j0, int i, int j)
    {
        var di = i - i0;
        var dj = j - j0;
        if (di == 0 && dj == 1) return 0;

        if (di == -1 && dj == 1) return 1;

        if (di == -1 && dj == 0) return 2;

        if (di == -1 && dj == -1) return 3;

        if (di == 0 && dj == -1) return 4;

        if (di == 1 && dj == -1) return 5;

        if (di == 1 && dj == 0) return 6;

        if (di == 1 && dj == 1) return 7;

        return -1;
    }
    #endregion

    #region CcwNon0
    /// <summary>
    ///     First counter clockwise non-zero element in neighborhood.
    /// </summary>
    private static bool CcwNon0(ReadOnlySpan<int> f, int w, int i0, int j0, int i, int j, int offset, out int x, out int y)
    {
        var id = NeighborIndexToId(i0, j0, i, j);
        for (var k = 0; k < NPixelNeighbor; k++)
        {
            var kk = (k + id + offset + NPixelNeighbor * 2) % NPixelNeighbor;

            NeighborIdToIndex(i0, j0, kk, out var i1, out var j1);
            if (f[i1 * w + j1] == 0) continue;
            x = i1;
            y = j1;
            return true;
        }

        x = -1;
        y = -1;
        return false;
    }
    #endregion

    #region CwNon0
    /// <summary>
    ///     First clockwise non-zero element in neighborhood.
    /// </summary>
    private static bool CwNon0(ReadOnlySpan<int> f, int w, int i0, int j0, int i, int j, int offset, out int x, out int y)
    {
        var id = NeighborIndexToId(i0, j0, i, j);
        for (var k = 0; k < NPixelNeighbor; k++)
        {
            var kk = (-k + id - offset + NPixelNeighbor * 2) % NPixelNeighbor;
            NeighborIdToIndex(i0, j0, kk, out var i1, out var j1);
            if (f[i1 * w + j1] == 0) continue;
            x = i1;
            y = j1;
                return true;
        }

        x = -1;
        y = -1;
        return false;
    }
    #endregion

    /// <summary>
    ///     Data structure for a contour, encodes vertices as well as hierarchical relationship to other contours.
    /// </summary>
    internal sealed class Contour
    {
        #region Fields and Properties
        /// <summary>
        ///     Vertices.
        /// </summary>
        internal List<SKPoint>? Points;

        /// <summary>
        ///     Unique ID, starts from 2.
        /// </summary>
        public int Id;

        /// <summary>
        ///     ID of parent contour, 0 means top-level contour.
        /// </summary>
        public int Parent;

        /// <summary>
        ///     Is this contour a hole (as opposed to outline).
        /// </summary>
        public bool IsHole;
        #endregion

        #region GetSpan
        /// <summary>
        ///     Vertices.
        /// </summary>
        public Span<SKPoint> GetSpan()
        {
            ArgumentNullException.ThrowIfNull(Points);

            return CollectionsMarshal.AsSpan(Points);
        }
        #endregion
    }

    #region FindContours
    /// <summary>
    ///     Find contours in a binary image.
    ///     <para>
    ///         Implements Suzuki, S. and Abe, K.
    ///         Topological Structural Analysis of Digitized Binary Images by Border Following.
    ///     </para>
    ///     See source code for step-by-step correspondence to the paper's algorithm description.
    /// </summary>
    /// <param name="f">
    ///     The bitmap, stored in 1-dimensional row-major form.
    ///     0=background,
    ///     1=foreground, will be modified by the function to hold semantic information.
    /// </param>
    /// <param name="w">Width of the bitmap.</param>
    /// <param name="h">Height of the bitmap.</param>
    /// <returns>An array of contours found in the image.</returns>
    public static IReadOnlyList<Contour> FindContours(Span<int> f, int w, int h)
    {
        // Topological Structural Analysis of Digitized Binary Images by Border Following.
        // Suzuki, S. and Abe, K., CVGIP 30 1, pp 32-46 (1985)
        var nbd = 1;

        var contours = new List<Contour>();

        // Without loss of generality, we assume that 0-pixels fill the frame 
        // of a binary picture
        for (var i = 1; i < h - 1; i++)
        {
            f[i * w] = 0;
            f[i * w + w - 1] = 0;
        }

        for (var i = 0; i < w; i++)
        {
            f[i] = 0;
            f[w * h - 1 - i] = 0;
        }

        // Scan the picture with a TV raster and perform the following steps 
        // for each pixel such that fij # 0. Every time we begin to scan a 
        // new row of the picture, reset LNBD to 1.
        for (var i = 1; i < h - 1; i++)
        {
            var lnbd = 1;

            for (var j = 1; j < w - 1; j++)
            {

                int i2, j2;

                switch (f[i * w + j])
                {
                    case 0:
                        continue;
                    // (a) If fij = 1 and fi, j-1 = 0, then decide that the pixel 
                    // (i, j) is the border following starting point of an outer 
                    // border, increment NBD, and (i2, j2) <- (i, j - 1).
                    case 1 when f[i * w + (j - 1)] == 0:
                        nbd++;
                        i2 = i;
                        j2 = j - 1;

                        // (b) Else if fij >= 1 and fi,j+1 = 0, then decide that the 
                        // pixel (i, j) is the border following starting point of a 
                        // hole border, increment NBD, (i2, j2) <- (i, j + 1), and 
                        // LNBD + fij in case fij > 1.  
                        break;
                    case >= 1 when f[i * w + j + 1] == 0:
                    {
                        nbd++;
                        i2 = i;
                        j2 = j + 1;
                        if (f[i * w + j] > 1) lnbd = f[i * w + j];
                        break;
                    }
                    default:
                    {
                        // (c) Otherwise, go to (4).
                        // (4) If fij != 1, then LNBD <- |fij| and resume the raster
                        // scan from pixel (i,j+1). The algorithm terminates when the
                        // scan reaches the lower right corner of the picture
                        if (f[i * w + j] != 1) lnbd = Math.Abs(f[i * w + j]);

                        continue;
                    }
                }

                // (2) Depending on the types of the newly found border 
                // and the border with the sequential number LNBD 
                // (i.e., the last border met on the current row), 
                // decide the parent of the current border as shown in Table 1.
                // TABLE 1
                // Decision Rule for the Parent Border of the Newly Found Border B
                // ----------------------------------------------------------------
                // Type of border B'
                // \    with the sequential
                //     \     number LNBD
                // Type of B \                Outer border         Hole border
                // ---------------------------------------------------------------     
                // Outer border               The parent border    The border B'
                //                            of the border B'
                //
                // Hole border                The border B'      The parent border
                //                                               of the border B'
                // ----------------------------------------------------------------

                var b = new Contour
                {
                    IsHole = j2 == j + 1,
                    Id = nbd,
                    Points =
                    [
                        new SKPoint(j, i)
                    ]
                };

                contours.Add(b);

                var b0 = new Contour();
                foreach (var c in contours)
                    if (c.Id == lnbd)
                    {
                        b0 = c;
                        break;
                    }

                if (b0.IsHole)
                    b.Parent = b.IsHole ? b0.Parent : lnbd;
                else
                    b.Parent = b.IsHole ? lnbd : b0.Parent;

                // (3) From the starting point (i, j), follow the detected border: 
                // this is done by the following substeps (3.1) through (3.5).

                // (3.1) Starting from (i2, j2), look around clockwise the pixels 
                // in the neighborhood of (i, j) and tind a nonzero pixel. 
                // Let (i1, j1) be the first found nonzero pixel. If no nonzero 
                // pixel is found, assign -NBD to fij and go to (4).

                if (!CwNon0(f, w, i, j, i2, j2, 0, out var i1, out var j1))
                {
                    f[i * w + j] = -nbd;
                    // go to (4)
                    if (f[i * w + j] != 1) lnbd = Math.Abs(f[i * w + j]);

                    continue;
                }

                // (3.2) (i2, j2) <- (i1, j1) ad (i3,j3) <- (i, j).
                i2 = i1;
                j2 = j1;
                var i3 = i;
                var j3 = j;

                while (true)
                {
                    // (3.3) Starting from the next element of the pixel (i2, j2) 
                    // in the counterclockwise order, examine counterclockwise 
                    // the pixels in the neighborhood of the current pixel (i3, j3) 
                    // to find a nonzero pixel and let the first one be (i4, j4).

                    if (!CcwNon0(f, w, i3, j3, i2, j2, 1, out var i4, out var j4)) throw new Exception("Could not find first counter clockwise non-zero element in neighborhood.");

                    contours[^1].Points!.Add(new SKPoint(j4, i4));

                    // (a) If the pixel (i3, j3 + 1) is a O-pixel examined in the
                    // substep (3.3) then fi3, j3 <-  -NBD.
                    if (f[i3 * w + j3 + 1] == 0)
                    {
                        f[i3 * w + j3] = -nbd;

                        // (b) If the pixel (i3, j3 + 1) is not a O-pixel examined 
                        // in the substep (3.3) and fi3,j3 = 1, then fi3,j3 <- NBD.
                    }
                    else if (f[i3 * w + j3] == 1)
                    {
                        f[i3 * w + j3] = nbd;
                    }

                    // (3.5) If (i4, j4) = (i, j) and (i3, j3) = (i1, j1) 
                    // (coming back to the starting point), then go to (4);
                    if (i4 == i && j4 == j && i3 == i1 && j3 == j1)
                    {
                        if (f[i * w + j] != 1) lnbd = Math.Abs(f[i * w + j]);

                        break;

                        // otherwise, (i2, j2) + (i3, j3),(i3, j3) + (i4, j4), 
                        // and go back to (3.3).
                    }
                    else
                    {
                        i2 = i3;
                        j2 = j3;
                        i3 = i4;
                        j3 = j4;
                    }
                }
            }
        }

        return contours;
    }
    #endregion

    #region PointDistanceToSegment
    /// <summary>
    ///     Calculates the shortest distance from a point to a line segment.
    /// </summary>
    private static float PointDistanceToSegment(SKPoint p, SKPoint p0, SKPoint p1)
    {
        // https://stackoverflow.com/a/6853926
        var x = p.X;
        var y = p.Y;
        var x1 = p0.X;
        var y1 = p0.Y;
        var x2 = p1.X;
        var y2 = p1.Y;
        var a = x - x1;
        var b = y - y1;
        var c = x2 - x1;
        var d = y2 - y1;
        var dot = a * c + b * d;
        var lenSq = c * c + d * d;
        float param = -1;
        if (lenSq != 0) param = dot / lenSq;

        float xx;
        float yy;
        if (param < 0)
        {
            xx = x1;
            yy = y1;
        }
        else if (param > 1)
        {
            xx = x2;
            yy = y2;
        }
        else
        {
            xx = x1 + param * c;
            yy = y1 + param * d;
        }

        var dx = x - xx;
        var dy = y - yy;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
    #endregion

    #region ApproxPolySimple
    /// <summary>
    ///     Simplify contour by removing definitely extraneous vertices, without modifying shape of the contour.
    /// </summary>
    /// <param name="polyline">The vertices.</param>
    /// <returns>A simplified copy.</returns>
    // ReSharper disable once UnusedMember.Global
    public static ReadOnlySpan<SKPoint> ApproxPolySimple(ReadOnlySpan<SKPoint> polyline)
    {
        const float epsilon = 0.1f;
        if (polyline.Length <= 2) return polyline;

        var p = 0;
        Span<SKPoint> ret = new SKPoint[polyline.Length];
        ret[p++] = polyline[0];

        for (var i = 1; i < polyline.Length - 1; i++)
        {
            var d = PointDistanceToSegment(polyline[i], polyline[i - 1], polyline[i + 1]);
            if (d > epsilon) ret[p++] = polyline[i];
        }

        ret[p++] = polyline[^1];
        return ret.Slice(0, p);
    }
    #endregion

    #region ApproxPolyDp
    /// <summary>
    ///     Simplify contour using Douglas Peucker algorithm.
    ///     <para>
    ///         Implements David Douglas and Thomas Peucker, "Algorithms for the reduction of the number of points required to
    ///         represent a digitized line or its caricature",
    ///         The Canadian Cartographer 10(2), 112–122 (1973)
    ///     </para>
    /// </summary>
    /// <param name="polyline">The vertices.</param>
    /// <param name="epsilon">Maximum allowed error.</param>
    /// <returns>A simplified copy.</returns>
    public static ReadOnlySpan<SKPoint> ApproxPolyDp(ReadOnlySpan<SKPoint> polyline, float epsilon)
    {
        // https://en.wikipedia.org/wiki/Ramer–Douglas–Peucker_algorithm
        // David Douglas & Thomas Peucker, 
        // "Algorithms for the reduction of the number of points required to 
        // represent a digitized line or its caricature", 
        // The Canadian Cartographer 10(2), 112–122 (1973)

        if (polyline.Length <= 2) return polyline;

        var first = polyline[0];
        var last = polyline[^1];

        float dMax = 0;
        var argmax = -1;
        for (var i = 1; i < polyline.Length - 1; i++)
        {
            var d = PointDistanceToSegment(polyline[i], first, last);
            if (d > dMax)
            {
                dMax = d;
                argmax = i;
            }
        }

        var p = 0;
        Span<SKPoint> ret = new SKPoint[polyline.Length];

        if (dMax > epsilon)
        {
            var l = ApproxPolyDp(polyline[..(argmax + 1)], epsilon);
            foreach (var point in l[..^1]) ret[p++] = point;

            var r = ApproxPolyDp(polyline[(argmax)..], epsilon);
            foreach (var point in r) ret[p++] = point;
        }
        else
        {
            ret[p++] = first;
            ret[p++] = last;
        }

        return ret.Slice(0, p);
    }
    #endregion
}