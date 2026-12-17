// ***********************************************************************
// Assembly         : TessellationAndVoxelizationGeometryLibrary
// Author           : matth
// Created          : 04-03-2023
//
// Last Modified By : matth
// Last Modified On : 04-03-2023
// ***********************************************************************
// <copyright file="GeneralConicSection.cs" company="Design Engineering Lab">
//     2014
// </copyright>
// <summary></summary>
// ***********************************************************************
using StarMathLib;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TVGL
{
    /// <summary>
    /// Identifies the primitive type represented by a conic section.
    /// </summary>
    public enum PrimitiveCurveType
    {
        /// <summary>
        /// The straight line
        /// </summary>
        StraightLine,
        /// <summary>
        /// The circle
        /// </summary>
        Circle,
        /// <summary>
        /// The parabola
        /// </summary>
        Parabola,
        /// <summary>
        /// The ellipse
        /// </summary>
        Ellipse,
        /// <summary>
        /// The hyperbola
        /// </summary>
        Hyperbola
    }
    /// <summary>
    /// Represents a planar conic section in general quadratic form.
    /// </summary>
    public struct GeneralConicSection : ICurve
    {
        /// <summary>
        /// The coefficient multiplying x².
        /// </summary>
        public double A;
        /// <summary>
        /// The coefficient multiplying xy.
        /// </summary>
        public double B;
        /// <summary>
        /// The coefficient multiplying y².
        /// </summary>
        public double C;
        /// <summary>
        /// The coefficient multiplying x.
        /// </summary>
        public double D;
        /// <summary>
        /// The coefficient multiplying y.
        /// </summary>
        public double E;
        /// <summary>
        /// Indicates whether the constant term is zero; otherwise the normalized constant term is one.
        /// </summary>
        public bool ConstantIsZero;
        /// <summary>
        /// The conic tolerance
        /// </summary>
        private const double conicTolerance = 1e-4;

        /// <summary>
        /// Gets the type of the curve.
        /// </summary>
        /// <value>The type of the curve.</value>
        public PrimitiveCurveType CurveType { get; private set; }

        /// <summary>
        /// Initializes a new instance of the GeneralConicSection class using the specified coefficients of the general
        /// conic equation.
        /// </summary>
        /// <remarks>The general conic equation is typically represented as: a·x² + b·xy + c·y² + d·x +
        /// e·y + w = 0. If the constant term w is negligible, the coefficients are used as provided; otherwise, all
        /// coefficients are normalized by dividing by w.</remarks>
        /// <param name="a">The coefficient of the x² term in the conic equation.</param>
        /// <param name="b">The coefficient of the xy term in the conic equation.</param>
        /// <param name="c">The coefficient of the y² term in the conic equation.</param>
        /// <param name="d">The coefficient of the x term in the conic equation.</param>
        /// <param name="e">The coefficient of the y term in the conic equation.</param>
        /// <param name="constantIsZero">if set to <c>true</c> [constant is zero].</param>
        public GeneralConicSection(double a, double b, double c, double d, double e, bool constantIsZero)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            ConstantIsZero = constantIsZero;
            SetConicType();
        }

        /// <summary>
        /// Initializes a new instance of the GeneralConicSection class using the specified coefficients of the general
        /// conic equation.
        /// </summary>
        /// <remarks>The general conic equation is typically represented as: a·x² + b·xy + c·y² + d·x +
        /// e·y + w = 0. If the constant term w is negligible, the coefficients are used as provided; otherwise, all
        /// coefficients are normalized by dividing by w.</remarks>
        /// <param name="a">The coefficient of the x² term in the conic equation.</param>
        /// <param name="b">The coefficient of the xy term in the conic equation.</param>
        /// <param name="c">The coefficient of the y² term in the conic equation.</param>
        /// <param name="d">The coefficient of the x term in the conic equation.</param>
        /// <param name="e">The coefficient of the y term in the conic equation.</param>
        /// <param name="w">The constant term in the conic equation. If negligible, the conic is considered to have a zero constant
        /// term.</param>
        public GeneralConicSection(double a, double b, double c, double d, double e, double w) : this()
        {
            if (w.IsNegligible())
            {
                A = a;
                B = b;
                C = c;
                D = d;
                E = e;
                ConstantIsZero = true;
            }
            else
            {
                A = a / w;
                B = b / w;
                C = c / w;
                D = d / w;
                E = e / w;
                ConstantIsZero = false;
            }
            SetConicType();
        }

        private void SetConicType()
        {
            // The equation uses B as the coefficient of the full xy term. Consequently, the
            // quadratic-part discriminant is B^2 - 4AC (not B^2 - AC). Scale all comparisons
            // so classification is unchanged when the entire equation is multiplied by a
            // nonzero constant.
            var quadraticScale = Math.Max(Math.Abs(A), Math.Max(Math.Abs(B), Math.Abs(C)));
            var equationScale = Math.Max(quadraticScale,
                Math.Max(Math.Abs(D), Math.Max(Math.Abs(E), ConstantIsZero ? 0.0 : 1.0)));

            if (quadraticScale <= Constants.BaseTolerance * equationScale)
            {
                CurveType = PrimitiveCurveType.StraightLine;
            }
            else
            {
                // Normalize only local values used for classification. Keeping the stored coefficients
                // unchanged is essential because callers evaluate and intersect this exact polynomial.
                var normalizedA = A / quadraticScale;
                var normalizedB = B / quadraticScale;
                var normalizedC = C / quadraticScale;
                if (Math.Abs(normalizedB) <= Constants.BaseTolerance
                    && Math.Abs(normalizedA - normalizedC) <= Constants.BaseTolerance)
                {
                    CurveType = PrimitiveCurveType.Circle;
                    return;
                }

                var discriminant = normalizedB * normalizedB - 4.0 * normalizedA * normalizedC;
                if (Math.Abs(discriminant) <= Constants.BaseTolerance)
                    CurveType = PrimitiveCurveType.Parabola;
                else if (discriminant < 0.0)
                    CurveType = PrimitiveCurveType.Ellipse;
                else
                    CurveType = PrimitiveCurveType.Hyperbola;
            }
        }

        /// <summary>
        /// Negates the conic, which is equivalent to multiplying all
        /// coefficients by -1. This does not change the curve but it does reverse
        /// the direction of the gradient.
        /// </summary>
        public void Negate()
        {
            A = -A;
            B = -B;
            C = -C;
            D = -D;
            E = -E;
            SetConicType();
        }

        /// <summary>
        /// Evaluates the conic equation at a point.
        /// </summary>
        /// <param name="point">The point to evaluate.</param>
        /// <returns>The value of the conic equation at <paramref name="point"/>.</returns>
        public double CalculateAtPoint(Vector2 point)
        {
            double x = point.X;
            double y = point.Y;
            var constant = ConstantIsZero ? 0.0 : 1.0;
            return A * x * x + B * x * y + C * y * y + D * x + E * y + constant;
        }


        /// <summary>
        /// Returns the squared error of new point. This should be the square of the
        /// actual distance to the curve. Squared is canonical since 1) usually fits
        /// would be minimum least squares, 2) saves from doing square root operation
        /// which is an undue computational expense
        /// </summary>
        /// <typeparam name="T">The point type.</typeparam>
        /// <param name="point">The point to evaluate.</param>
        /// <returns>The squared distance from the point to the conic.</returns>
        public double SquaredErrorOfNewPoint<T>(T point) where T : IVector
        {
            return DistancePointToConic(this, point, out _);
        }

        /// <summary>
        /// Defines the best fit of the curve for the given points.
        /// </summary>
        /// <typeparam name="T">The point type.</typeparam>
        /// <param name="points">The points.</param>
        /// <param name="curve">The curve.</param>
        /// <param name="error">The error.</param>
        /// <returns><see langword="true"/> when a conic is fitted successfully; otherwise, <see langword="false"/>.</returns>
        public static bool CreateFromPoints<T>(IEnumerable<T> points, out ICurve curve, out double error) where T : IVector2D
        {
            // this is maybe not sufficient. It assumes the error is the amount the function is off as opposed to the
            // distance. To properly do distance, see two methods at the bottom of this file.
            double xSqSum = 0.0, ySqSum = 0.0, xySum = 0.0, xSum = 0.0, ySum = 0.0;
            double xFourthSum = 0.0, xCubedYSum = 0.0, xSqYSqSum = 0.0, xYCubedSum = 0.0, yFourthSum = 0.0;
            double xCubedSum = 0.0, xSqYSum = 0.0, xYSqSum = 0.0, yCubedSum = 0.0;
            var numPoints = 0;
            foreach (var p in points)
            {
                var x = p.X;
                var y = p.Y;
                var xSq = x * x;
                var ySq = y * y;
                var xCubed = x * xSq;
                var yCubed = y * ySq;

                xSum += x;
                ySum += y;
                xSqSum += xSq;
                ySqSum += ySq;
                xySum += x * y;

                xCubedSum += xCubed;
                xSqYSum += xSq * y;
                xYSqSum += x * ySq;
                yCubedSum += yCubed;

                xFourthSum += xSq * xSq;
                xCubedYSum += xCubed * y;
                xSqYSqSum += xSq * ySq;
                xYCubedSum += x * yCubed;
                yFourthSum += ySq * ySq;
                numPoints++;
            }
            if (numPoints < 5)
            {
                curve = new GeneralConicSection();
                error = double.PositiveInfinity;
                return false;
            }
            var matrix = new double[,]
            {
                { xFourthSum, xCubedYSum, xSqYSqSum,  xCubedSum, xSqYSum },
                { xCubedYSum, xSqYSqSum,  xYCubedSum, xSqYSum,   xYSqSum },
                { xSqYSqSum,  xYCubedSum, yFourthSum, xYSqSum,   yCubedSum},
                { xCubedSum,  xSqYSum,    xYSqSum,    xSqSum,    xySum },
                { xSqYSum,    xYSqSum,    yCubedSum,  xySum,     ySqSum }
            };
            var b = new[] { xSqSum, xySum, ySqSum, xSum, ySum };
            if (matrix.solve(b, out var result, true))
            {
                curve = new GeneralConicSection(result[0], result[1], result[2], result[3], result[4], false);
                error = 0.0;
                foreach (var p in points)
                    error += curve.SquaredErrorOfNewPoint(p);
                error /= numPoints;
                return true;
            }
            curve = new GeneralConicSection();
            error = double.PositiveInfinity;
            return false;
        }

        /// <summary>
        /// Defines the circle from terms.
        /// </summary>
        /// <param name="circle1">The circle1.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        internal bool DefineCircleFromTerms(out Circle circle1)
        {
            if (A.IsNegligible())
            {
                circle1 = new Circle();
                return false;
            }
            if (ConstantIsZero)
            {
                var x = -0.5 * D;
                var y = -0.5 * E;
                circle1 = new Circle(new Vector2(x, x), x * x + y * y);
                return true;
            }
            var rSqMinusXSqMinusYSq = 1 / A;
            var xCenter = -0.5 * rSqMinusXSqMinusYSq * D;
            var yCenter = -0.5 * rSqMinusXSqMinusYSq * E;
            var radiusSq = rSqMinusXSqMinusYSq + (xCenter * xCenter) + (yCenter * yCenter);
            circle1 = new Circle(new Vector2(xCenter, yCenter), Math.Abs(radiusSq));
            return true;
        }
        /// <summary>
        /// Find the shortest distance from a point to a conic.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="conic">The conic.</param>
        /// <param name="point">The point.</param>
        /// <param name="pointOnCurve">The point on curve closed to the given point.</param>
        /// <returns>System.Double.</returns>
        public static double DistancePointToConic<T>(GeneralConicSection conic, T point, out Vector2 pointOnCurve)
            where T : IVector
        {
            // this is hard to understand. Please refer to the document call SolvingConics.docx
            var aj = conic.B;
            var bj = 2 * conic.C - 2 * conic.A;
            var cj = -conic.B;
            var rj = conic.E - conic.B * point[0] + 2 * conic.A * point[1];
            var sj = -conic.D + conic.B * point[1] - 2 * conic.C * point[0];
            var tj = conic.D * point[1] - conic.E * point[0];
            var conicJ = new GeneralConicSection(aj, bj, cj, rj, sj, tj);
            var minDistance = double.PositiveInfinity;
            pointOnCurve = Vector2.Null;
            foreach (var p in IntersectingConics(conic, conicJ))
            {
                var distance = (new Vector2(p.X - point[0], p.Y - point[1])).LengthSquared();
                if (distance < minDistance)
                {
                    minDistance = distance;
                    pointOnCurve = p;
                }
            }
            return minDistance;
        }
        /// <summary>Intersects a quadric with a plane and expresses the result as a two-dimensional conic.</summary>
        /// <param name="quadric">The three-dimensional quadric.</param>
        /// <param name="plane">The plane in which the conic is expressed.</param>
        /// <returns>The conic section produced by the intersection.</returns>
        public static GeneralConicSection CreateFromQuadric(GeneralQuadric quadric, Plane plane)
        {
            var mTranspose = plane.AsTransformFromXYPlane.Transpose();
            var qMatrix = quadric.GetCoefficientMatrix();
            // In TVGL's row-vector convention, a 2D point p maps to 3D as x = p * M.
            // Substituting into the quadric x * Q * x^T = 0 gives p * (M * Q * M^T) * p^T = 0.
            var qNew = plane.AsTransformFromXYPlane * qMatrix * mTranspose;
            var a = qNew.M11;
            var b = 2 * qNew.M12;
            var c = qNew.M22;
            var d = 2 * qNew.M14;
            var e = 2 * qNew.M24;
            var w = qNew.M44;

            return new GeneralConicSection(a, b, c, d, e, w);
        }


        /// <summary>
        /// Finds the points on the conic that has a gradient in the same direction as
        /// the specified gradient vector. This input does not have to be normalized.
        /// </summary>
        /// <param name="gradient">The desired gradient direction.</param>
        /// <param name="point">When this method returns, receives a point on the conic with that gradient direction.</param>
        /// <returns><see langword="true"/> when such a point is found; otherwise, <see langword="false"/>.</returns>
        public bool PointsAtGivenGradient(Vector2 gradient, out Vector2 point)
        {
            point = Vector2.Null;
            // The gradient of f(x,y) = Ax² + Bxy + Cy² + Dx + Ey + const is:
            //   ∇f = [2Ax + By + D, Bx + 2Cy + E]
            // For ∇f ∥ gradient, the 2D cross product ∇f × gradient = 0:
            //   (2Ax + By + D)*gy - (Bx + 2Cy + E)*gx = 0
            // This defines a line: alpha*x + beta*y + gamma = 0
            // Intersecting this line with the conic finds the desired points.
            // Unlike inverting the gradient matrix, this works for all conic types
            // including parabolas where the matrix is singular.
            var gx = gradient.X;
            var gy = gradient.Y;
            var alpha = 2 * A * gy - B * gx;
            var beta = B * gy - 2 * C * gx;
            var gamma = D * gy - E * gx;

            Vector2 anchor, dir;
            if (Math.Abs(alpha) >= Math.Abs(beta))
            {
                if (alpha.IsNegligible()) return false;
                anchor = new Vector2(-gamma / alpha, 0);
                dir = new Vector2(-beta / alpha, 1);
            }
            else
            {
                anchor = new Vector2(0, -gamma / beta);
                dir = new Vector2(1, -alpha / beta);
            }

            foreach (var tuple in LineIntersection(anchor, dir))
            {
                var intersection = tuple.intersection;
                if (GetGradient(intersection).Dot(gradient) > 0)
                {
                    point = intersection;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Gets the gradient of the point in the conic field, the point does not have to be on the
        /// curve.
        /// </summary>
        /// <param name="pt">The point at which to evaluate the gradient.</param>
        /// <returns>The gradient of the conic equation at <paramref name="pt"/>.</returns>
        public Vector2 GetGradient(Vector2 pt)
        {
            return new Vector2(2 * A * pt.X + B * pt.Y + D, 2 * C * pt.Y + B * pt.X + E);
        }


        /// <summary>Finds the stationary point of the conic, when it has a unique one.</summary>
        /// <returns>The stationary point, or <see cref="Vector2.Null"/> when no unique point exists.</returns>
        public Vector2 StationaryPoint()
        {
            // For a conic section Ax² + Bxy + Cy² + Dx + Ey + F = 0, the stationary point is found by setting the partial derivatives to zero:
            // ∂f/∂x = 2Ax + By + D = 0
            // ∂f/∂y = Bx + 2Cy + E = 0
            // Solving this system of linear equations gives the stationary point.        
            var det = 4 * A * C - B * B;
            if (det.IsNegligible()) return Vector2.Null; // No unique stationary point
            // applying Cramer's rule to solve for x and y
            var x = (B * E - 2 * C * D) / det;
            var y = (B * D - 2 * A * E) / det;
            return new Vector2(x, y);
        }


        /// <summary>Determines whether two points lie on the same branch of a hyperbola.</summary>
        /// <param name="p1">The first point.</param>
        /// <param name="p2">The second point.</param>
        /// <returns><see langword="true"/> when both points project to the same hyperbola branch; otherwise, <see langword="false"/>.</returns>
        public bool PointsOnSameHyperbolaBranch(Vector2 p1, Vector2 p2)
        {
            Vector2 center = StationaryPoint();
            var eigenValues = StarMath.GetEigenValuesAndVectors2(2 * A, B, B, 2 * C, out var eigenVectors);
            // need the eigenvector corresponding to the positive eigenvalue, which is the direction of the
            // hyperbola branches. The other eigenvector is the direction of the asymptotes.
            var posEigenVectorComplex = eigenValues[0].Real > 0 ? eigenVectors[0] : eigenVectors[1];
            var posEigenVector = new Vector2(posEigenVectorComplex[0].Real, posEigenVectorComplex[1].Real);

            //  Compute signed projections
            var u1 = Vector2.Dot(p1 - center, posEigenVector);
            var u2 = Vector2.Dot(p2 - center, posEigenVector);

            // Same branch if signs match
            return u1 * u2 > 0;
        }


        /// <summary>
        /// Returns the intersection points between this quadric and the given line.
        /// </summary>
        /// <param name="anchor">A point on the line.</param>
        /// <param name="direction">The line direction.</param>
        /// <returns>The intersection points and their corresponding line parameters.</returns>
        public IEnumerable<(Vector2 intersection, double lineT)> LineIntersection(Vector2 anchor, Vector2 direction)
        {
            //put equation for line p = anchor + t * direction into the conic equation,
            //we get a quadratic equation in terms of t. Solve it and we get the intersection points.
            // so, here we just find the at^2 + bt + c = 0, where a, b, c are calculated as below
            // x = anchor.X + t * direction.X
            // y = anchor.Y + t * direction.Y
            // A * x^2 + B * x * y + C * y^2 + D * x + E * y + constant = 0
            // collect t^2, t, and constant terms, we get
            var constant = ConstantIsZero ? 0.0 : 1.0;
            var a = A * direction.X * direction.X + B * direction.X * direction.Y + C * direction.Y * direction.Y;
            var b = 2 * A * anchor.X * direction.X + B * (anchor.X * direction.Y + anchor.Y * direction.X) + 2 * C * anchor.Y * direction.Y
                    + D * direction.X + E * direction.Y;
            var c = A * anchor.X * anchor.X + B * anchor.X * anchor.Y + C * anchor.Y * anchor.Y + D * anchor.X + E * anchor.Y + constant;
            (var root1, var root2) = PolynomialSolve.Quadratic(a, b, c);

            if (!root1.IsRealNumber)
                yield break;
            if (root1.Real.IsPracticallySame(root2.Real))
            {
                var t = 0.5 * (root1.Real + root2.Real);
                yield return (anchor + t * direction, root1.Real);
                yield break;
            }
            if (root1.IsRealNumber)
                yield return (anchor + root1.Real * direction, root1.Real);
            if (root2.IsRealNumber)
                yield return (anchor + root2.Real * direction, root2.Real);
        }

        /// <summary>
        /// Finds the zero to four intersection points of two conics.
        /// </summary>
        /// <param name="conicH">The first conic.</param>
        /// <param name="conicJ">The second conic.</param>
        /// <returns>The intersection points.</returns>
        public static IEnumerable<Vector2> IntersectingConics(GeneralConicSection conicH, GeneralConicSection conicJ)
        {
            // this is hard to understand. Please refer to the document call SolvingConics.docx
            var a = conicH.A;
            var b = conicH.B;
            var c = conicH.C;
            var r = conicH.D;
            var s = conicH.E;
            var t = conicH.ConstantIsZero ? 0.0 : 1.0;
            var aj = conicJ.A;
            var bj = conicJ.B;
            var cj = conicJ.C;
            var rj = conicJ.D;
            var sj = conicJ.E;
            var tj = conicJ.ConstantIsZero ? 0.0 : 1.0;
            var ak = a * cj - aj * c;
            var bk = b * cj - bj * c;
            var rk = r * cj - rj * c;
            var sk = s * cj - sj * c;
            var tk = t * cj - tj * c;
            var fourthOrdCoeff = a * bk * bk - ak * b * bk + ak * ak * c;
            var thirdOrdCoeff = 2 * a * bk * sk - b * bk * rk - ak * b * sk + 2 * ak * c * rk + bk * bk * r - ak * bk * s;
            var secondOrdCoeff = a * sk * sk - b * bk * tk - b * rk * sk + 2 * ak * c * tk + c * rk * rk + 2 * bk * r * sk - bk * rk * s - ak * s * sk + bk * bk * t;
            var firstOrdCoeff = 2 * c * rk * tk - b * sk * tk + r * sk * sk - bk * tk * s - rk * s * sk + 2 * bk * sk * t;
            var zerothOrdCoeff = c * tk * tk - s * sk * tk + sk * sk * t;
            var maxCoeff = new double[] { fourthOrdCoeff, thirdOrdCoeff, secondOrdCoeff, firstOrdCoeff, zerothOrdCoeff }.Max(Math.Abs);
            if (maxCoeff != 0)
            {
                fourthOrdCoeff /= maxCoeff;
                thirdOrdCoeff /= maxCoeff;
                secondOrdCoeff /= maxCoeff;
                firstOrdCoeff /= maxCoeff;
                zerothOrdCoeff /= maxCoeff; 
            }

            var xValues = PolynomialSolve.Quartic(fourthOrdCoeff,
                  thirdOrdCoeff,
                  secondOrdCoeff,
                  firstOrdCoeff,
                  zerothOrdCoeff);
            foreach (var x in xValues)
            {
                if (!x.IsRealNumber) continue;
                (var y1, var y2) = PolynomialSolve.Quadratic(c, s + b * x.Real, t + r * x.Real + a * x.Real * x.Real);
                if (y1.IsRealNumber)
                {
                    var point = new Vector2(x.Real, y1.Real);
                    if (conicJ.CalculateAtPoint(point).IsNegligible(conicTolerance))
                        yield return point;
                }
                if (y2.IsRealNumber)
                {
                    var point = new Vector2(x.Real, y2.Real);
                    if (conicJ.CalculateAtPoint(point).IsNegligible(conicTolerance))
                        yield return point;
                }
            }
        }

        public IEnumerable<Vector2> IntersectWithCircle(Circle c1)
        {
            // As a simplification of the above, we work in coordinates
            // centered on the circle, which maximizes the zero coefficients and
            // we're left with simply: X^2 + Y^2 - R^2 = 0.
            var centerX = c1.Center.X;
            var centerY = c1.Center.Y;
            var a = A;
            var b = B;
            var c = C;
            var originalT = ConstantIsZero ? 0.0 : 1.0;
            var r = 2 * a * centerX + b * centerY + D;
            var s = b * centerX + 2 * c * centerY + E;
            var t = a * centerX * centerX + b * centerX * centerY + c * centerY * centerY
                + D * centerX + E * centerY + originalT;

            // Subtract c times the raw circle equation from the translated conic.
            // This eliminates Y^2 without normalizing the circle, avoiding both an
            // unnecessary reciprocal and the zero-constant case for circles through
            // the original coordinate-system origin.
            var ak = a - c;
            var bk = b;
            var rk = r;
            var sk = s;
            var tk = t + c * c1.RadiusSquared;

            // The subtraction above leaves P(X) + Q(X)Y = 0, where P is
            // quadratic and Q is linear. Substituting Y = -P/Q into the circle
            // gives (X^2 - R^2)Q^2 + P^2 = 0. Expanding that expression directly
            // is shorter than the general conic resultant and remains valid when
            // this conic already has c == 0 (for example, a straight line).
            var radiusSquared = c1.RadiusSquared;
            var xValues = PolynomialSolve.Quartic(
                bk * bk + ak * ak,
                2 * (bk * sk + ak * rk),
                sk * sk - radiusSquared * bk * bk + rk * rk + 2 * ak * tk,
                2 * (rk * tk - radiusSquared * bk * sk),
                tk * tk - radiusSquared * sk * sk);
            foreach (var x in xValues)
            {
                if (!x.IsRealNumber) continue;
                var localX = x.Real;
                var localYSquared = c1.RadiusSquared - localX * localX;

                // A slightly negative radicand can be roundoff from a root lying at
                // the left or right tangent point. Reject only materially negative
                // values and clamp the numerical residue to zero.
                if (localYSquared < -conicTolerance) continue;
                var localY = Math.Sqrt(Math.Max(0.0, localYSquared));

                var point = new Vector2(centerX + localX, centerY + localY);
                if (CalculateAtPoint(point).IsNegligible(conicTolerance))
                    yield return point;

                // At a horizontal tangent the two circle solutions coincide, so do
                // not return the same intersection twice.
                if (localY.IsNegligible(conicTolerance)) continue;
                point = new Vector2(centerX + localX, centerY - localY);
                if (CalculateAtPoint(point).IsNegligible(conicTolerance))
                    yield return point;
            }
        }
    }
}
