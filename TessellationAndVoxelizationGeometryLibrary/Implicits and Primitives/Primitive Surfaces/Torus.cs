// ***********************************************************************
// Assembly         : TessellationAndVoxelizationGeometryLibrary
// Author           : matth
// Created          : 04-03-2023
//
// Last Modified By : matth
// Last Modified On : 04-14-2023
// ***********************************************************************
// <copyright file="Torus.cs" company="Design Engineering Lab">
//     2014
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using System.Linq;

namespace TVGL
{
    /// <summary>
    /// Class Torus.
    /// </summary>
    public class Torus : PrimitiveSurface
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Torus"/> class.
        /// </summary>
        public Torus() { }

        /// <summary>
        /// Initializes a new instance of the <see cref="Torus" /> class.
        /// </summary>
        /// <param name="center">The center.</param>
        /// <param name="axis">The axis.</param>
        /// <param name="majorRadius">The major radius.</param>
        /// <param name="minorRadius">The minor radius.</param>
        /// <param name="isPositive">if set to <c>true</c> [is positive].</param>
        /// <param name="faces">The faces.</param>
        public Torus(Vector3 center, Vector3 axis, double majorRadius, double minorRadius,
            IEnumerable<TriangleFace> faces)
        {
            Center = center;
            Axis = axis;
            MajorRadius = majorRadius;
            MinorRadius = minorRadius;

            SetFacesAndVertices(faces);
        }
        /// <summary>
        /// Initializes a new instance of the <see cref="Torus" /> class.
        /// </summary>
        /// <param name="center">The center.</param>
        /// <param name="axis">The axis.</param>
        /// <param name="majorRadius">The major radius.</param>
        /// <param name="minorRadius">The minor radius.</param>
        /// <param name="isPositive">if set to <c>true</c> [is positive].</param>
        public Torus(Vector3 center, Vector3 axis, double majorRadius, double minorRadius, bool isPositive)
        {
            Center = center;
            Axis = axis;
            this.isPositive = isPositive;
            MajorRadius = majorRadius;
            MinorRadius = minorRadius;
        }

        /// <summary>
        /// Gets the center.
        /// </summary>
        /// <value>The center.</value>
        public Vector3 Center
        {
            get => center;
            set
            {
                center = value;
                if (!axis.IsNull())
                    distanceFromOriginToBisectingPlane = center.Dot(axis);
            }
        }
        /// <summary>
        /// Gets the axis.
        /// </summary>
        /// <value>The axis.</value>
        public Vector3 Axis
        {
            get => axis;
            set
            {
                axis = value;
                if (!center.IsNull())
                    distanceFromOriginToBisectingPlane = center.Dot(axis);
            }
        }

        /// <summary>
        /// The center
        /// </summary>
        private Vector3 center = Vector3.Null;
        /// <summary>
        /// The axis
        /// </summary>
        private Vector3 axis = Vector3.Null;
        /// <summary>
        /// The distance to bisecting plane
        /// </summary>
        private double distanceFromOriginToBisectingPlane;
        /// <summary>
        /// Gets the major radius, which is the distance from the center of the tube to the center of the torus
        /// </summary>
        /// <value>The major radius.</value>
        public double MajorRadius { get; set; }

        /// <summary>
        /// Gets the minor radius, which the radius of the tube.
        /// </summary>
        /// <value>The minor radius.</value>
        public double MinorRadius { get; set; }

        public override string KeyString => "Torus|" + Center.ToString() + "|" + Axis.ToString() + "|" +
            "|" + MajorRadius.ToString("F5") + "|" + MinorRadius.ToString("F5") + GetCommonKeyDetails();

        public Matrix4x4 TransformToXYPlane
        {
            get
            {
                if (transformToXYPlane.IsNull())
                    CreateEquationTransforms();
                return transformToXYPlane;
            }
        }
        Matrix4x4 transformToXYPlane = Matrix4x4.Null;
        public Matrix4x4 TransformFromYPlane
        {
            get
            {
                if (transformFromXYPlane.IsNull())
                    CreateEquationTransforms();
                return transformFromXYPlane;
            }
        }

        private void CreateEquationTransforms()
        {
            var translate = Matrix4x4.CreateTranslation(-Center);
            var rotate = Axis.TransformToXYPlane(out var backTransform);
            transformToXYPlane = translate * rotate;
            transformFromXYPlane = backTransform * -translate;
        }

        Matrix4x4 transformFromXYPlane = Matrix4x4.Null;
        /// <summary>
        /// Transforms the shape by the provided transformation matrix.
        /// </summary>
        /// <param name="transformMatrix">The transform matrix.</param>
        public override void Transform(Matrix4x4 transformMatrix, bool transformFacesAndVertices)
        {
            base.Transform(transformMatrix, transformFacesAndVertices);
            Center = Center.Transform(transformMatrix);
            Axis = Axis.TransformNoTranslate(transformMatrix);
            Axis = Axis.Normalize();

            var unitVector1 = Axis.GetPerpendicularDirection();
            var rVector1 = MajorRadius * unitVector1;
            var rVector2 = MajorRadius * Axis.Cross(unitVector1);
            rVector1 = rVector1.TransformNoTranslate(transformMatrix);
            rVector2 = rVector2.TransformNoTranslate(transformMatrix);
            MajorRadius = Math.Sqrt((rVector1.LengthSquared() + rVector2.LengthSquared()) / 2);

            rVector1 = MinorRadius * unitVector1;
            rVector2 = MinorRadius * Axis;
            rVector1 = rVector1.TransformNoTranslate(transformMatrix);
            rVector2 = rVector2.TransformNoTranslate(transformMatrix);
            MinorRadius = Math.Sqrt((rVector1.LengthSquared() + rVector2.LengthSquared()) / 2);
        }


        /// <summary>
        /// The face x dir
        /// </summary>
        private Vector3 faceXDir = Vector3.Null;
        /// <summary>
        /// The face y dir
        /// </summary>
        private Vector3 faceYDir = Vector3.Null;
        /// <summary>
        /// The face z dir
        /// </summary>
        private Vector3 faceZDir = Vector3.Null;

        /// <summary>
        /// Transforms the from3 d to2 d.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>Vector2.</returns>
        public override Vector2 TransformFrom3DTo2D(Vector3 point)
        {
            if (faceXDir.IsNull())
            {
                faceZDir = Axis;
                faceYDir = Axis.GetPerpendicularDirection();
                faceXDir = faceYDir.Cross(faceZDir);
            }
            var planeDist = Center.Dot(Axis);
            var d = planeDist - point.Dot(Axis);
            var ptInPlane = point + d * Axis;  // project the point back to the plane cutting through the torus
            var vectorToPiP = ptInPlane - Center;
            var deltaRing = vectorToPiP.Length() - MajorRadius;
            var hoopAngle = Math.Atan2(-d, deltaRing);
            var polarAngle = Math.Atan2(vectorToPiP.Dot(faceYDir), vectorToPiP.Dot(faceXDir));

            return new Vector2(polarAngle * MajorRadius, hoopAngle * MinorRadius);
        }

        /// <summary>
        /// Transforms the from2 d to3 d.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>Vector3.</returns>
        public override Vector3 TransformFrom2DTo3D(Vector2 point)
        {
            if (faceXDir.IsNull())
            {
                faceZDir = Axis;
                faceYDir = Axis.GetPerpendicularDirection();
                faceXDir = faceYDir.Cross(faceZDir);
            }
            // reverse final set of 3D to 2D to get angles
            var polarAngle = point.X / MajorRadius;
            var hoopAngle = point.Y / MinorRadius;
            // create the transformation to rotate about the torus axis by the polarAngle amount
            var rotToSlicePlane = Matrix4x4.CreateFromAxisAngle(faceZDir, polarAngle);
            // apply this transfrom to rotate the X-dir to the location of the point on the torus
            // think of this as a slice through the torus (like you're cutting a donut in half)
            // it is called dirToTubeCenter
            var dirToTubeCenter = faceXDir.TransformNoTranslate(rotToSlicePlane);
            // now lets start the return point. starting from the center. move along this vector
            // by the amount of the majorRadius to get to the center of the tube at the correct slice location
            var result = Center + dirToTubeCenter * MajorRadius;
            // next we create a new vector to rotate to a point on the tube.
            // this is done by further rotating the ditToTubeCenter by the angle hoopAngle 
            // the axis of rotate though is the initial Y-axis rotated by the same previous transform
            var rotYAxis = faceYDir.TransformNoTranslate(rotToSlicePlane);
            // this next rotYAxis is in the negative direction, so we put a negative in front of the angle
            var rotToHoopDir = Matrix4x4.CreateFromAxisAngle(rotYAxis, -hoopAngle);
            result += MinorRadius * dirToTubeCenter.TransformNoTranslate(rotToHoopDir);
            return result;
        }

        /// <summary>
        /// Transforms the from3 d to2 d.
        /// </summary>
        /// <param name="points">The points.</param>
        /// <param name="pathIsClosed">if set to <c>true</c> [path is closed].</param>
        /// <returns>IEnumerable&lt;Vector2&gt;.</returns>
        public override IEnumerable<Vector2> TransformFrom3DTo2D(IEnumerable<Vector3> points)
        {
            if (points.BorderEncirclesAxis(Axis, Center))
            {
                var transform = Axis.TransformToXYPlane(out _);
                foreach (var point in points)
                    yield return point.ConvertTo2DCoordinates(transform);
                yield break;
            }
            foreach (var p in points)
            {
                yield return TransformFrom3DTo2D(p);
            }
        }

        /// <summary>
        /// Points the membership.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>System.Double.</returns>
        public override double DistanceToPoint(Vector3 point)
        {
            Vector3 ptOnCircle = ClosestPointOnCenterRingToPoint(Axis, Center, MajorRadius, point, distanceFromOriginToBisectingPlane);
            var d = (point - ptOnCircle).Length() - MinorRadius;
            if (IsPositive.GetValueOrDefault(true)) return d;
            else return -d;
        }

        public override Vector3 ClosestPointOnSurfaceToPoint(Vector3 point)
        {
            var ptOnCircle = ClosestPointOnCenterRingToPoint(Axis, Center, MajorRadius, point, distanceFromOriginToBisectingPlane);
            return ptOnCircle + MinorRadius * (point - ptOnCircle).Normalize();
        }

        public override Vector3 GetNormalAtPoint(Vector3 point)
        {
            Vector3 ptOnCircle = ClosestPointOnCenterRingToPoint(Axis, Center, MajorRadius, point, distanceFromOriginToBisectingPlane);
            var d = (point - ptOnCircle).Normalize();
            if (IsPositive.GetValueOrDefault(true)) return d;
            else return -d;
        }

        /// <summary>
        /// Closests the point on center ring to point.
        /// </summary>
        /// <param name="axis">The axis.</param>
        /// <param name="center">The center.</param>
        /// <param name="majorRadius">The major radius.</param>
        /// <param name="vertexCoord">The vertex coord.</param>
        /// <param name="planeDist">The plane dist.</param>
        /// <returns>Vector3.</returns>
        public static Vector3 ClosestPointOnCenterRingToPoint(Vector3 axis, Vector3 center, double majorRadius, Vector3 vertexCoord,
            double planeDist = double.NaN)
        {
            if (double.IsNaN(planeDist)) planeDist = center.Dot(axis);
            var d = planeDist - vertexCoord.Dot(axis);
            var ptInPlane = vertexCoord + d * axis;
            var dirToCircle = (ptInPlane - center).Normalize();
            return center + majorRadius * dirToCircle;
        }

        protected override void CalculateIsPositive()
        {
            if (Faces == null || !Faces.Any() || Area.IsNegligible()) return;
            var anchor = ClosestPointOnCenterRingToPoint(Axis, Center, MajorRadius, LargestFace.Center);
            isPositive = (LargestFace.Center - anchor).Dot(LargestFace.Normal) > 0;
        }

        /// <summary>
        /// Returns the width, in radians, of the smallest circular interval covering the patch
        /// in the tube cross section.
        /// </summary>
        public double FindLargestEncompassingAnglesInTubeCrossSection()
        {
            if (Faces == null || Faces.Count == 0) return Math.Tau;

            var intervals = new List<(double Start, double End)>(Faces.Count);
            foreach (var face in Faces)
            {
                var a = TubeAngle(face.A.Coordinates);
                var b = TubeAngle(face.B.Coordinates);
                var c = TubeAngle(face.C.Coordinates);
                if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c)) return Math.Tau;
                if (a > b) (a, b) = (b, a);
                if (b > c) (b, c) = (c, b);
                if (a > b) (a, b) = (b, a);

                // Each tessellated triangle occupies the local arc between its vertices.
                // Removing the largest gap unwraps that arc across the angular seam.
                var wrapGap = a + Math.Tau - c;
                var firstGap = b - a;
                var secondGap = c - b;
                if (wrapGap > Math.PI)
                    intervals.Add((a, c));
                else if (firstGap > Math.PI)
                {
                    intervals.Add((b, Math.Tau));
                    intervals.Add((0, a));
                }
                else if (secondGap > Math.PI)
                {
                    intervals.Add((c, Math.Tau));
                    intervals.Add((0, b));
                }
                else
                    return Math.Tau; // The triangle has no unambiguous local arc.
            }

            intervals.Sort((a, b) => a.Start.CompareTo(b.Start));
            var end = intervals[0].End;
            var largestGap = 0.0;
            foreach (var interval in intervals)
            {
                largestGap = Math.Max(largestGap, interval.Start - end);
                end = Math.Max(end, interval.End);
            }
            largestGap = Math.Max(largestGap, intervals[0].Start + Math.Tau - end);
            return Math.Tau - largestGap;
        }

        private double TubeAngle(Vector3 point)
        {
            var relative = point - Center;
            var height = relative.Dot(Axis);
            var radialOffset = Axis.Cross(relative).Length() - MajorRadius;
            if (height == 0 && radialOffset == 0) return double.NaN;
            var angle = Math.Atan2(height, radialOffset);
            return angle < 0 ? angle + Math.Tau : angle;
        }

        protected override void SetPrimitiveLimits()
        {
            var xFactor = Math.Sqrt(1 - Axis.X * Axis.X);
            var yFactor = Math.Sqrt(1 - Axis.Y * Axis.Y);
            var zFactor = Math.Sqrt(1 - Axis.Z * Axis.Z);
            MinX = Center.X - xFactor * MajorRadius - MinorRadius;
            MaxX = Center.X + xFactor * MajorRadius + MinorRadius;
            MinY = Center.Y - yFactor * MajorRadius - MinorRadius;
            MaxY = Center.Y + yFactor * MajorRadius + MinorRadius;
            MinZ = Center.Z - zFactor * MajorRadius - MinorRadius;
            MaxZ = Center.Z + zFactor * MajorRadius + MinorRadius;
        }

        public IEnumerable<BorderSegment> MinorRadiusSegments()
        {
            var minorRadiusSegments = GetSegmentsWithRadius(MinorRadius, Constants.MediumHighConfidence);
            if (minorRadiusSegments.Count() >= 2) return minorRadiusSegments;

            //Else, loosen the tolerance          
            minorRadiusSegments = GetSegmentsWithRadius(MinorRadius, Constants.MediumConfidence);
            if (minorRadiusSegments.Count() >= 2) return minorRadiusSegments;

            //Else, loosen even 
            minorRadiusSegments = GetSegmentsWithRadius(MinorRadius, Constants.LowConfidence);
            return minorRadiusSegments;
        }

        private IEnumerable<BorderSegment> GetSegmentsWithRadius(double target, double confidence)
        {
            var tolerance = target * (1 - confidence);
            foreach (var segment in BorderSegments)
                if (segment.IsCircular && ((Circle)segment.Curve).Radius.IsPracticallySame(MinorRadius, tolerance))
                    yield return segment;
        }

        public override IEnumerable<(Vector3 intersection, double lineT)> LineIntersection(Vector3 anchor, Vector3 direction)
        {
            var newAnchor = anchor.Transform(TransformToXYPlane);
            var newDirection = direction.TransformNoTranslate(TransformToXYPlane).Normalize();
            var RSqd = MajorRadius * MajorRadius;
            var k0 = newAnchor.Dot(newAnchor) + RSqd - MinorRadius * MinorRadius;
            var k1 = 2 * newDirection.Dot(newAnchor);
            var roots = PolynomialSolve.Quartic(1,
                2 * k1,
                2 * k0 + k1 * k1 - 4 * RSqd * (newDirection.X * newDirection.X + newDirection.Y * newDirection.Y),
                2 * k0 * k1 - 8 * RSqd * (newAnchor.X * newDirection.X + newAnchor.Y * newDirection.Y),
                k0 * k0 - 4 * RSqd * (newAnchor.X * newAnchor.X + newAnchor.Y * newAnchor.Y));
            foreach (var root in roots)
            {
                if (root.IsRealNumber)
                {
                    yield return (anchor + root.Real * direction, root.Real);
                }
            }
        }
    }
}
