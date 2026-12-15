using System;
using System.Linq;

namespace TVGL
{
    /// <summary>The kind of analytic surface defined by the CAD source.</summary>
    public enum AnalyticSurfaceKind { Plane, Cylinder, Cone, Sphere, Torus }

    /// <summary>The availability of independent source evidence. It does not attest to the active TVGL parameters.</summary>
    public enum AnalyticSurfaceVerification { Unavailable, Unverified, NativeWitnesses, InvalidatedByTransform }

    /// <summary>The analytic definition reported by the CAD source.</summary>
    public sealed class AnalyticSurfaceDefinition
    {
        public AnalyticSurfaceKind Kind { get; set; }
        /// <summary>A point on the plane, cylinder axis anchor, cone apex, sphere center or torus center.</summary>
        public Vector3 Origin { get; set; }
        /// <summary>The plane normal or surface axis. For a cone it points toward the opening.</summary>
        public Vector3 Axis { get; set; }
        /// <summary>The cylinder radius, sphere radius or torus major radius.</summary>
        public double Radius { get; set; }
        public double MinorRadius { get; set; }
        /// <summary>The radial change per axial unit for a cone.</summary>
        public double ConeAperture { get; set; }

        internal AnalyticSurfaceDefinition Copy() => (AnalyticSurfaceDefinition)MemberwiseClone();
    }

    /// <summary>The kernel's native UV frame when one was available.</summary>
    public sealed class AnalyticSurfaceParameterFrame
    {
        public Vector3 Origin { get; set; }
        public Vector3 XDirection { get; set; }
        public Vector3 YDirection { get; set; }
        public Vector3 Axis { get; set; }
        /// <summary>The scale and offset map global U to the kernel's natural U parameter.</summary>
        public double? UScale { get; set; }
        public double? UOffset { get; set; }
        /// <summary>The scale and offset map global V to the kernel's natural V parameter.</summary>
        public double? VScale { get; set; }
        public double? VOffset { get; set; }
        public double? BaseRadius { get; set; }
        /// <summary>Scale from native lengths to current coordinate lengths for the natural UV mapping.</summary>
        public double LengthScale { get; set; } = 1;

        internal AnalyticSurfaceParameterFrame Copy() => (AnalyticSurfaceParameterFrame)MemberwiseClone();
    }

    /// <summary>A point and face-oriented normal evaluated independently in the CAD kernel.</summary>
    public sealed class AnalyticSurfaceWitness
    {
        public Vector2? UV { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Normal { get; set; }

        internal AnalyticSurfaceWitness Copy() => (AnalyticSurfaceWitness)MemberwiseClone();
    }

    /// <summary>Source face geometry and evidence carried independently of active parameters and tessellation.</summary>
    public sealed class AnalyticSurfaceProvenance
    {
        public string SourceFaceId { get; set; }
        public string SourceSurfaceType { get; set; }
        /// <summary>The source definition expressed in the current part coordinates, when representable.</summary>
        public AnalyticSurfaceDefinition Definition { get; set; }
        public AnalyticSurfaceParameterFrame ParameterFrame { get; set; }
        public double? UMin { get; set; }
        public double? UMax { get; set; }
        public double? VMin { get; set; }
        public double? VMax { get; set; }
        /// <summary>The orientation of the face in the source kernel.</summary>
        public bool? Reversed { get; set; }
        /// <summary>Exact native UV loops in edge traversal order. Null indicates unavailable or incomplete trims.</summary>
        public SplineTrimLoop[] TrimLoops { get; set; }
        public string TrimSource { get; set; }
        /// <summary>Original trimmed CAD faces whose union forms a merged analytic primitive.
        /// Their native parameter frames and trims remain independent of the merged boundary.</summary>
        public AnalyticSurfaceProvenance[] SourceFaces { get; set; }
        public AnalyticSurfaceWitness[] Witnesses { get; set; }
        /// <summary>The CAD tolerance expressed in current part length units when representable.</summary>
        public double? NativeTolerance { get; set; }
        public AnalyticSurfaceVerification Verification { get; set; }
        public string VerificationFailure { get; set; }

        public AnalyticSurfaceDefinition OriginalDefinition { get; set; }
        public AnalyticSurfaceParameterFrame OriginalParameterFrame { get; set; }
        public AnalyticSurfaceWitness[] OriginalWitnesses { get; set; }
        public double? OriginalNativeTolerance { get; set; }
        /// <summary>The accumulated transform from the source coordinates. Null indicates the source coordinates.</summary>
        public Matrix4x4? SourceToCurrent { get; set; }

        internal AnalyticSurfaceProvenance Copy()
        {
            var copy = (AnalyticSurfaceProvenance)MemberwiseClone();
            copy.Definition = Definition?.Copy();
            copy.ParameterFrame = ParameterFrame?.Copy();
            copy.TrimLoops = TrimLoops?.Select(loop => loop?.Copy()).ToArray();
            copy.SourceFaces = SourceFaces?.Select(face => face?.Copy()).ToArray();
            copy.Witnesses = CopyWitnesses(Witnesses);
            copy.OriginalDefinition = OriginalDefinition?.Copy();
            copy.OriginalParameterFrame = OriginalParameterFrame?.Copy();
            copy.OriginalWitnesses = CopyWitnesses(OriginalWitnesses);
            return copy;
        }

        internal void RecordOriginalCoordinates()
        {
            if (SourceToCurrent.HasValue) return;
            OriginalDefinition = Definition?.Copy();
            OriginalParameterFrame = ParameterFrame?.Copy();
            OriginalWitnesses = CopyWitnesses(Witnesses);
            OriginalNativeTolerance = NativeTolerance;
        }

        // These fields are equal to their current counterparts until the first transform.
        public bool ShouldSerializeOriginalDefinition() => SourceToCurrent.HasValue;
        public bool ShouldSerializeOriginalParameterFrame() => SourceToCurrent.HasValue;
        public bool ShouldSerializeOriginalWitnesses() => SourceToCurrent.HasValue;
        public bool ShouldSerializeOriginalNativeTolerance() => SourceToCurrent.HasValue;

        internal AnalyticSurfaceProvenance Transform(Matrix4x4 transform, out bool reversesWinding)
        {
            var result = Copy();
            result.SourceToCurrent = SourceToCurrent.HasValue ? SourceToCurrent.Value * transform : transform;
            result.SourceFaces = SourceFaces?.Select(face => face?.Transform(transform, out _)).ToArray();
            var isSimilarity = TryGetSimilarity(transform, out var scale, out var handedness);
            reversesWinding = isSimilarity && handedness < 0;
            if (Verification == AnalyticSurfaceVerification.InvalidatedByTransform) return result;
            if (!isSimilarity)
            {
                result.InvalidateTransform("The coordinate transformation is not a similarity.");
                return result;
            }

            // A plane axis is the normal derived from its UV tangents, so reflections
            // reverse it along with their cross product. Other analytic axes are directions.
            var axisOrientation = result.Definition?.Kind == AnalyticSurfaceKind.Plane ? handedness : 1;
            if (result.Definition is { } definition)
            {
                definition.Origin = definition.Origin.Transform(transform);
                definition.Axis = axisOrientation * (definition.Axis.TransformNoTranslate(transform) / scale);
                definition.Radius *= scale;
                definition.MinorRadius *= scale;
            }
            if (result.ParameterFrame is { } frame)
            {
                frame.Origin = frame.Origin.Transform(transform);
                frame.XDirection = frame.XDirection.TransformNoTranslate(transform) / scale;
                frame.YDirection = frame.YDirection.TransformNoTranslate(transform) / scale;
                frame.Axis = axisOrientation * (frame.Axis.TransformNoTranslate(transform) / scale);
                frame.BaseRadius *= scale;
                frame.LengthScale *= scale;
            }
            if (result.Witnesses != null)
            {
                foreach (var witness in result.Witnesses)
                {
                    if (witness == null) continue;
                    witness.Position = witness.Position.Transform(transform);
                    // TVGL retains triangle index winding, so mirrored face normals acquire this sign.
                    witness.Normal = handedness * (witness.Normal.TransformNoTranslate(transform) / scale);
                }
            }
            result.NativeTolerance *= scale;
            if ((result.Definition != null && !result.HasFiniteDefinition())
                || (result.Witnesses != null && !result.Witnesses.All(HasFiniteWitness))
                || (result.ParameterFrame != null && !HasFiniteFrame(result.ParameterFrame))
                || (result.NativeTolerance.HasValue && !double.IsFinite(result.NativeTolerance.Value)))
                result.InvalidateTransform("The coordinate transformation exceeds the numeric range of the source geometry.");
            return result;
        }

        internal bool HasFiniteDefinition()
        {
            var definition = Definition;
            if (definition == null || !SplineBasis.IsFinite(definition.Origin)
                || (definition.Kind != AnalyticSurfaceKind.Sphere && !HasDirection(definition.Axis))) return false;
            return definition.Kind switch
            {
                AnalyticSurfaceKind.Plane => true,
                AnalyticSurfaceKind.Cylinder or AnalyticSurfaceKind.Sphere => IsPositiveFinite(definition.Radius),
                AnalyticSurfaceKind.Cone => IsPositiveFinite(definition.ConeAperture),
                AnalyticSurfaceKind.Torus => IsPositiveFinite(definition.Radius) && IsPositiveFinite(definition.MinorRadius),
                _ => false
            };
        }

        internal static bool HasFiniteWitness(AnalyticSurfaceWitness witness) => witness != null
            && SplineBasis.IsFinite(witness.Position) && HasDirection(witness.Normal)
            && (!witness.UV.HasValue || SplineBasis.IsFinite(witness.UV.Value));

        private static bool HasFiniteFrame(AnalyticSurfaceParameterFrame frame) => SplineBasis.IsFinite(frame.Origin)
            && HasDirection(frame.XDirection) && HasDirection(frame.YDirection) && HasDirection(frame.Axis)
            && IsPositiveFinite(frame.LengthScale) && (!frame.BaseRadius.HasValue || double.IsFinite(frame.BaseRadius.Value));

        private void InvalidateTransform(string reason)
        {
            Definition = null;
            ParameterFrame = null;
            Witnesses = null;
            NativeTolerance = null;
            Verification = AnalyticSurfaceVerification.InvalidatedByTransform;
            VerificationFailure = reason;
        }

        private static AnalyticSurfaceWitness[] CopyWitnesses(AnalyticSurfaceWitness[] witnesses) =>
            witnesses?.Select(witness => witness?.Copy()).ToArray();

        private static double Length(Vector3 vector) => double.Hypot(double.Hypot(vector.X, vector.Y), vector.Z);
        private static bool HasDirection(Vector3 vector) => IsPositiveFinite(Length(vector));
        private static bool IsPositiveFinite(double value) => value > 0 && double.IsFinite(value);

        internal static bool TryGetSimilarity(Matrix4x4 transform, out double scale, out int handedness)
        {
            scale = double.NaN;
            handedness = 1;
            if (transform.IsProjectiveTransform || !double.IsFinite(transform.M41)
                || !double.IsFinite(transform.M42) || !double.IsFinite(transform.M43)) return false;
            var x = new Vector3(transform.M11, transform.M12, transform.M13);
            var y = new Vector3(transform.M21, transform.M22, transform.M23);
            var z = new Vector3(transform.M31, transform.M32, transform.M33);
            scale = Length(x);
            if (!IsPositiveFinite(scale)) return false;

            x /= scale;
            y /= scale;
            z /= scale;
            // Compare normalized basis vectors so the admissible error is independent of part scale.
            const double tolerance = 64 * 2.2204460492503131e-16;
            if (!(Math.Abs(y.Dot(y) - 1) <= tolerance) || !(Math.Abs(z.Dot(z) - 1) <= tolerance)
                || !(Math.Abs(x.Dot(y)) <= tolerance) || !(Math.Abs(y.Dot(z)) <= tolerance)
                || !(Math.Abs(z.Dot(x)) <= tolerance)) return false;
            handedness = x.Cross(y).Dot(z) < 0 ? -1 : 1;
            return true;
        }
    }
}
