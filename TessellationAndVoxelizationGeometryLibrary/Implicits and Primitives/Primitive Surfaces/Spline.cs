using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TVGL
{
    /// <summary>Exact tensor-product spline geometry and the UV trims carried by an imported face.</summary>
    public sealed class SplineSurfaceData
    {
        public int DegreeU { get; set; }
        public int DegreeV { get; set; }
        public int ControlPointCountU { get; set; }
        public int ControlPointCountV { get; set; }

        /// <summary>Control points indexed by u * ControlPointCountV + v.</summary>
        public Vector3[] ControlPoints { get; set; }

        /// <summary>Weights in control point order. A null array denotes unit weights.</summary>
        public double[] Weights { get; set; }

        /// <summary>Full U knot vector, including repeats and any periodic extension.</summary>
        public double[] KnotsU { get; set; }
        /// <summary>Full V knot vector, including repeats and any periodic extension.</summary>
        public double[] KnotsV { get; set; }
        public bool IsPeriodicU { get; set; }
        public bool IsPeriodicV { get; set; }

        /// <summary>Active parameter bounds of the underlying surface in its UV coordinates.</summary>
        public double UMin { get; set; }
        public double UMax { get; set; }
        public double VMin { get; set; }
        public double VMax { get; set; }

        /// <summary>True when the face orientation reverses the UV normal.</summary>
        public bool Reversed { get; set; }
        public string SourceSurfaceType { get; set; }
        public string SourceFaceId { get; set; }
        public string TrimSource { get; set; }

        /// <summary>Native CAD modeling resolution in current coordinate units; null when unavailable or invalidated by a non-similarity transform.</summary>
        public double? NativeTolerance { get; set; }

        /// <summary>Ordered exact UV loops. Null denotes unavailable or incomplete trims. An empty array denotes an untrimmed face.</summary>
        public SplineTrimLoop[] TrimLoops { get; set; }

        internal SplineSurfaceData Copy()
        {
            var copy = (SplineSurfaceData)MemberwiseClone();
            copy.ControlPoints = (Vector3[])ControlPoints?.Clone();
            copy.Weights = (double[])Weights?.Clone();
            copy.KnotsU = (double[])KnotsU?.Clone();
            copy.KnotsV = (double[])KnotsV?.Clone();
            copy.TrimLoops = TrimLoops?.Select(loop => loop?.Copy()).ToArray();
            return copy;
        }
    }

    /// <summary>A source trim wire in edge traversal order.</summary>
    public sealed class SplineTrimLoop
    {
        public bool IsOuter { get; set; }
        public SplineTrimCurve[] Curves { get; set; }

        internal SplineTrimLoop Copy()
        {
            return new SplineTrimLoop { IsOuter = IsOuter, Curves = Curves?.Select(curve => curve?.Copy()).ToArray() };
        }
    }

    /// <summary>An exact rational or polynomial spline edge in the surface's UV coordinates.</summary>
    public sealed class SplineTrimCurve
    {
        public int Degree { get; set; }
        public Vector2[] ControlPoints { get; set; }
        public double[] Weights { get; set; }
        public double[] Knots { get; set; }
        public bool IsPeriodic { get; set; }
        public double StartParameter { get; set; }
        public double EndParameter { get; set; }
        /// <summary>The native edge start parameter when the exact UV curve has been reparameterized.</summary>
        public double? SourceStartParameter { get; set; }
        /// <summary>The native edge end parameter when the exact UV curve has been reparameterized.</summary>
        public double? SourceEndParameter { get; set; }
        public bool Reversed { get; set; }

        /// <summary>Evaluates the curve in UV at its spline parameter. Reversed describes edge traversal.</summary>
        public Vector2 EvaluatePosition(double parameter)
        {
            if (!IsValid() || !SplineBasis.TryClampToBounds(StartParameter, EndParameter, ref parameter))
                return Vector2.Null;
            Span<double> basis = Degree < 64 ? stackalloc double[Degree + 1] : new double[Degree + 1];
            if (!SplineBasis.TryEvaluate(Knots, Degree, ControlPoints.Length, IsPeriodic, parameter, 0,
                    basis, out var first)) return Vector2.Null;

            var origin = ControlPoints[first];
            var position = Vector2.Zero;
            var sum = 0.0;
            var weightScale = SplineBasis.MaxWeight(Weights, first, Degree + 1);
            for (var i = 0; i <= Degree; i++)
            {
                var factor = basis[i] * ((Weights?[first + i] ?? 1) / weightScale);
                position += factor * (ControlPoints[first + i] - origin);
                sum += factor;
            }
            position = origin + position / sum;
            return SplineBasis.IsFinite(position) ? position : Vector2.Null;
        }

        internal bool IsValid()
        {
            if (ControlPoints == null || !ControlPoints.All(SplineBasis.IsFinite)
                || !SplineBasis.ValidWeights(Weights, ControlPoints.Length)
                || !SplineBasis.ValidAxis(Knots, Degree, ControlPoints.Length)
                || !double.IsFinite(StartParameter) || !double.IsFinite(EndParameter) || StartParameter > EndParameter)
                return false;

            var start = StartParameter;
            var end = EndParameter;
            return IsPeriodic || (SplineBasis.TryClampToBounds(Knots[Degree], Knots[ControlPoints.Length], ref start)
                && SplineBasis.TryClampToBounds(Knots[Degree], Knots[ControlPoints.Length], ref end));
        }

        internal SplineTrimCurve Copy()
        {
            var copy = (SplineTrimCurve)MemberwiseClone();
            copy.ControlPoints = (Vector2[])ControlPoints?.Clone();
            copy.Weights = (double[])Weights?.Clone();
            copy.Knots = (double[])Knots?.Clone();
            return copy;
        }
    }

    /// <summary>A spline surface with exact UV evaluation and a tessellation for spatial queries.</summary>
    public sealed class Spline : UnknownRegion
    {
        private SplineSurfaceData geometry;

        /// <summary>Returns a snapshot of the surface geometry and source trims.</summary>
        public SplineSurfaceData Geometry => geometry.Copy();

        public override string KeyString => "Spline" + GetCommonKeyDetails();

        [JsonConstructor]
        private Spline(SplineSurfaceData geometry) : this(geometry, null) { }

        public Spline(SplineSurfaceData geometry, IEnumerable<TriangleFace> faces)
        {
            ArgumentNullException.ThrowIfNull(geometry);
            var snapshot = geometry.Copy();
            if (snapshot.NativeTolerance is { } resolution && (!(resolution > 0) || !double.IsFinite(resolution)))
                throw new ArgumentException("Invalid native spline modeling resolution.", nameof(geometry));
            if (snapshot.ControlPoints == null
                || snapshot.ControlPoints.LongLength != (long)snapshot.ControlPointCountU * snapshot.ControlPointCountV
                || !snapshot.ControlPoints.All(SplineBasis.IsFinite)
                || !SplineBasis.ValidWeights(snapshot.Weights, snapshot.ControlPoints.Length)
                || !SplineBasis.ValidAxis(snapshot.KnotsU, snapshot.DegreeU, snapshot.ControlPointCountU)
                || !SplineBasis.ValidAxis(snapshot.KnotsV, snapshot.DegreeV, snapshot.ControlPointCountV)
                || !ValidBounds(snapshot.UMin, snapshot.UMax) || !ValidBounds(snapshot.VMin, snapshot.VMax)
                || (snapshot.TrimLoops != null && !snapshot.TrimLoops.All(loop => loop?.Curves != null
                    && loop.Curves.Length > 0 && loop.Curves.All(curve => curve != null && curve.IsValid()))))
                throw new ArgumentException("Invalid spline surface or trim geometry.", nameof(geometry));

            this.geometry = snapshot;
            SetFacesAndVertices(faces);
        }

        /// <summary>Evaluates the underlying surface at a UV point. Trim membership is a separate query.</summary>
        /// <returns>The position, or Vector3.Null if the UV cannot be evaluated.</returns>
        public Vector3 EvaluatePosition(Vector2 uv)
        {
            var data = geometry;
            Span<double> basisU = data.DegreeU < 64 ? stackalloc double[data.DegreeU + 1] : new double[data.DegreeU + 1];
            Span<double> basisV = data.DegreeV < 64 ? stackalloc double[data.DegreeV + 1] : new double[data.DegreeV + 1];
            if (!SplineBasis.TryEvaluate(data.KnotsU, data.DegreeU, data.ControlPointCountU, data.IsPeriodicU,
                    uv.X, 0, basisU, out var firstU)
                || !SplineBasis.TryEvaluate(data.KnotsV, data.DegreeV, data.ControlPointCountV, data.IsPeriodicV,
                    uv.Y, 0, basisV, out var firstV)) return Vector3.Null;
            var origin = data.ControlPoints[firstU * data.ControlPointCountV + firstV];
            var weightScale = 1.0;
            if (data.Weights != null)
            {
                weightScale = 0;
                for (var u = firstU; u <= firstU + data.DegreeU; u++)
                    weightScale = Math.Max(weightScale, SplineBasis.MaxWeight(data.Weights,
                        u * data.ControlPointCountV + firstV, data.DegreeV + 1));
            }
            var position = Vector3.Zero;
            var sum = 0.0;
            for (var u = 0; u <= data.DegreeU; u++)
            for (var v = 0; v <= data.DegreeV; v++)
            {
                var index = (firstU + u) * data.ControlPointCountV + firstV + v;
                var weight = (data.Weights?[index] ?? 1) / weightScale;
                var factor = basisU[u] * basisV[v] * weight;
                position += factor * (data.ControlPoints[index] - origin);
                sum += factor;
            }
            if (!(sum > 0) || !double.IsFinite(sum)) return Vector3.Null;
            position = origin + position / sum;
            return SplineBasis.IsFinite(position) ? position : Vector3.Null;
        }

        /// <summary>Evaluates the face-oriented UV normal. At knots it uses a one-sided derivative.</summary>
        /// <returns>The unit normal, or Vector3.Null for an invalid UV or singular tangent plane.</returns>
        public Vector3 EvaluateNormal(Vector2 uv) =>
            TryEvaluate(uv, 1, out var derivatives) && TryFrame(derivatives, out var normal, out _, out _, out _, out _)
                ? normal : Vector3.Null;

        /// <summary>Evaluates the signed principal curvatures in ascending order using the face-oriented normal and one-sided derivatives at knots.</summary>
        public bool TryEvaluatePrincipalCurvatures(Vector2 uv, out double minimum, out double maximum)
        {
            minimum = maximum = double.NaN;
            if (!TryEvaluate(uv, 2, out var derivatives)
                || !TryFrame(derivatives, out var normal, out var lengthU, out var lengthV, out var cosine, out var sine))
                return false;

            // Express the second fundamental form in an orthonormal tangent frame.
            var uu = derivatives.UU.Dot(normal) / lengthU / lengthU;
            var uvForm = derivatives.UV.Dot(normal) / lengthU / lengthV;
            var vv = derivatives.VV.Dot(normal) / lengthV / lengthV;
            var offDiagonal = (uvForm - cosine * uu) / sine;
            var secondDiagonal = (vv - cosine * (2 * uvForm - cosine * uu)) / sine / sine;
            var halfTrace = 0.5 * uu + 0.5 * secondDiagonal;
            var radius = double.Hypot(0.5 * uu - 0.5 * secondDiagonal, offDiagonal);
            var low = halfTrace - radius;
            var high = halfTrace + radius;
            if (!double.IsFinite(low) || !double.IsFinite(high)) return false;
            minimum = low;
            maximum = high;
            return true;
        }

        public override void Transform(Matrix4x4 transformMatrix, bool transformFacesAndVertices)
        {
            // PrimitiveSurface copies share the snapshot. Replace it instead of changing shared data.
            var transformed = geometry.Copy();
            if (transformed.NativeTolerance is { } resolution)
            {
                var scaled = AnalyticSurfaceProvenance.TryGetSimilarity(transformMatrix, out var scale, out _)
                    ? resolution * scale : double.NaN;
                transformed.NativeTolerance = double.IsFinite(scaled) && scaled > 0 ? scaled : null;
            }
            if (transformMatrix.IsProjectiveTransform)
            {
                var weights = new double[transformed.ControlPoints.Length];
                var sign = 0;
                for (var i = 0; i < weights.Length; i++)
                {
                    var point = transformed.ControlPoints[i];
                    var divisor = point.X * transformMatrix.M14 + point.Y * transformMatrix.M24
                        + point.Z * transformMatrix.M34 + transformMatrix.M44;
                    if (!double.IsFinite(divisor) || divisor == 0 || (sign != 0 && Math.Sign(divisor) != sign))
                        throw new ArgumentException("The spline cannot be represented with finite, positive weights after this transformation.", nameof(transformMatrix));
                    sign = Math.Sign(divisor);
                    weights[i] = Math.Abs(divisor) * (transformed.Weights?[i] ?? 1);
                }
                if (!SplineBasis.ValidWeights(weights, weights.Length))
                    throw new ArgumentException("The spline weights exceed the supported numeric range after this transformation.", nameof(transformMatrix));
                transformed.Weights = weights;
            }
            for (var i = 0; i < transformed.ControlPoints.Length; i++)
                transformed.ControlPoints[i] = transformed.ControlPoints[i].Transform(transformMatrix);
            if (!transformed.ControlPoints.All(SplineBasis.IsFinite))
                throw new ArgumentException("The spline control points exceed the supported numeric range after this transformation.", nameof(transformMatrix));

            base.Transform(transformMatrix, transformFacesAndVertices);
            geometry = transformed;
            SetBounds();
        }

        private static bool ValidBounds(double start, double end) =>
            double.IsFinite(start) && double.IsFinite(end) && start <= end;

        private bool TryFrame(SurfaceDerivatives derivatives, out Vector3 normal,
            out double lengthU, out double lengthV, out double cosine, out double sine)
        {
            normal = Vector3.Null;
            cosine = sine = double.NaN;
            lengthU = Length(derivatives.U);
            lengthV = Length(derivatives.V);
            if (!(lengthU > 0) || !(lengthV > 0) || !double.IsFinite(lengthU) || !double.IsFinite(lengthV))
                return false;

            var alongU = derivatives.U / lengthU;
            var alongV = derivatives.V / lengthV;
            var cross = alongU.Cross(alongV);
            sine = Length(cross);
            if (!(sine > 1e-14)) return false;
            cosine = alongU.Dot(alongV);
            normal = cross / (geometry.Reversed ? -sine : sine);
            return true;
        }

        private static double Length(Vector3 vector) => double.Hypot(double.Hypot(vector.X, vector.Y), vector.Z);

        private bool TryEvaluate(Vector2 uv, int order, out SurfaceDerivatives derivatives)
        {
            derivatives = default;
            var data = geometry;
            if (!SplineBasis.TryEvaluate(data.KnotsU, data.DegreeU, data.ControlPointCountU, data.IsPeriodicU,
                    uv.X, order, out var firstU, out var basisU)
                || !SplineBasis.TryEvaluate(data.KnotsV, data.DegreeV, data.ControlPointCountV, data.IsPeriodicV,
                    uv.Y, order, out var firstV, out var basisV))
                return false;

            var points = new Vector3[order + 1, order + 1];
            var weights = new double[order + 1, order + 1];
            var origin = data.ControlPoints[firstU * data.ControlPointCountV + firstV];
            var weightScale = 1.0;
            if (data.Weights != null)
            {
                weightScale = 0;
                for (var u = firstU; u <= firstU + data.DegreeU; u++)
                    weightScale = Math.Max(weightScale, SplineBasis.MaxWeight(data.Weights,
                        u * data.ControlPointCountV + firstV, data.DegreeV + 1));
            }

            for (var u = 0; u <= data.DegreeU; u++)
            {
                for (var v = 0; v <= data.DegreeV; v++)
                {
                    var index = (firstU + u) * data.ControlPointCountV + firstV + v;
                    var weight = (data.Weights?[index] ?? 1) / weightScale;
                    var relativePoint = data.ControlPoints[index] - origin;
                    for (var i = 0; i <= order; i++)
                    {
                        for (var j = 0; j <= order - i; j++)
                        {
                            var factor = basisU[i, u] * basisV[j, v] * weight;
                            points[i, j] += factor * relativePoint;
                            weights[i, j] += factor;
                        }
                    }
                }
            }

            var w = weights[0, 0];
            if (!(w > 0) || !double.IsFinite(w)) return false;
            var p = points[0, 0] / w;
            derivatives.Position = origin + p;
            if (order >= 1)
            {
                derivatives.U = (points[1, 0] - weights[1, 0] * p) / w;
                derivatives.V = (points[0, 1] - weights[0, 1] * p) / w;
            }
            if (order == 2)
            {
                derivatives.UU = (points[2, 0] - 2 * weights[1, 0] * derivatives.U - weights[2, 0] * p) / w;
                derivatives.UV = (points[1, 1] - weights[1, 0] * derivatives.V - weights[0, 1] * derivatives.U - weights[1, 1] * p) / w;
                derivatives.VV = (points[0, 2] - 2 * weights[0, 1] * derivatives.V - weights[0, 2] * p) / w;
            }
            return SplineBasis.IsFinite(derivatives.Position);
        }

        private struct SurfaceDerivatives
        {
            public Vector3 Position, U, V, UU, UV, VV;
        }
    }

    internal static class SplineBasis
    {
        internal static bool IsFinite(Vector2 v) => double.IsFinite(v.X) && double.IsFinite(v.Y);
        internal static bool IsFinite(Vector3 v) => double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);

        internal static bool ValidWeights(double[] weights, int count) => weights == null
            || (weights.Length == count && weights.All(weight => double.IsFinite(weight) && weight > 0));

        internal static bool ValidAxis(double[] knots, int degree, int count)
        {
            if (degree < 0 || count <= degree || knots == null || knots.LongLength != (long)count + degree + 1)
                return false;
            if (!(knots[count] > knots[degree]) || !double.IsFinite(knots[count] - knots[degree])) return false;

            var run = 0;
            var previous = double.NegativeInfinity;
            foreach (var knot in knots)
            {
                if (!double.IsFinite(knot) || knot < previous) return false;
                run = knot == previous ? run + 1 : 1;
                if (run > degree + 1) return false;
                previous = knot;
            }
            return true;
        }

        internal static double MaxWeight(double[] weights, int first, int count)
        {
            if (weights == null) return 1;
            var max = 0.0;
            for (var i = first; i < first + count; i++)
                max = Math.Max(max, weights[i]);
            return max;
        }

        internal static bool TryClampToBounds(double lower, double upper, ref double parameter)
        {
            if (!double.IsFinite(parameter)) return false;
            if (parameter >= lower && parameter <= upper) return true;

            // Allow roundoff at the scale of the interval or one representable step at a shifted endpoint.
            const double roundoff = 8 * 2.2204460492503131e-16;
            var tolerance = (upper - lower) * roundoff;
            var below = parameter < lower;
            var endpoint = below ? lower : upper;
            var adjacent = below ? double.BitDecrement(lower) : double.BitIncrement(upper);
            var oneStepOutside = lower < upper && parameter == adjacent;
            var withinRoundoff = double.IsFinite(tolerance) && Math.Abs(parameter - endpoint) <= tolerance;
            if (!oneStepOutside && !withinRoundoff) return false;

            parameter = endpoint;
            return true;
        }

        internal static bool TryEvaluate(double[] knots, int degree, int count, bool periodic, double parameter,
            int order, out int first, out double[,] values)
        {
            values = null;
            var size = checked((order + 1) * (degree + 1));
            Span<double> buffer = size <= 256 ? stackalloc double[size] : new double[size];
            if (!TryEvaluate(knots, degree, count, periodic, parameter, order, buffer, out first)) return false;
            values = new double[order + 1, degree + 1];
            for (var derivative = 0; derivative <= order; derivative++)
            for (var j = 0; j <= degree; j++) values[derivative, j] = buffer[derivative * (degree + 1) + j];
            return true;
        }

        // Caller-owned storage avoids heap allocation in position-only surface and trim queries.
        // The derivative recurrence and its operation order are shared with the matrix API.
        internal static bool TryEvaluate(double[] knots, int degree, int count, bool periodic, double parameter,
            int order, Span<double> values, out int first)
        {
            first = 0;
            if (!double.IsFinite(parameter)) return false;
            var lower = knots[degree];
            var upper = knots[count];
            if (!TryClampToBounds(lower, upper, ref parameter))
            {
                if (!periodic) return false;
                var period = upper - lower;
                var remainder = (parameter - lower) % period;
                if (!double.IsFinite(remainder)) return false;
                parameter = lower + (remainder < 0 ? remainder + period : remainder);
            }

            // Select the right span at internal knots and the left span at the upper endpoint.
            var low = degree;
            var high = count;
            while (high - low > 1)
            {
                var mid = low + (high - low) / 2;
                if (knots[mid] < parameter || (knots[mid] == parameter && parameter < upper)) low = mid;
                else high = mid;
            }

            var span = low;
            first = span - degree;
            values = values[..checked((order + 1) * (degree + 1))];
            values.Clear();
            values[degree] = 1;
            // Differentiate the linear factors of the Cox-de Boor recursion as the degree grows.
            for (var level = 1; level <= degree; level++)
            {
                for (var j = degree - level; j <= degree; j++)
                {
                    var i = first + j;
                    var leftInterval = knots[i + level] - knots[i];
                    var rightInterval = knots[i + level + 1] - knots[i + 1];
                    var left = leftInterval == 0 ? 0 : (parameter - knots[i]) / leftInterval;
                    var right = rightInterval == 0 ? 0 : (knots[i + level + 1] - parameter) / rightInterval;
                    for (var derivative = order; derivative >= 0; derivative--)
                    {
                        var row = derivative * (degree + 1);
                        var value = left * values[row + j];
                        if (j < degree) value += right * values[row + j + 1];
                        if (derivative > 0)
                        {
                            if (leftInterval > 0) value += derivative * (values[row - degree - 1 + j] / leftInterval);
                            if (rightInterval > 0 && j < degree)
                                value -= derivative * (values[row - degree + j] / rightInterval);
                        }
                        values[row + j] = value;
                    }
                }
            }
            return true;
        }
    }
}
