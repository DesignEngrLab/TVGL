using TVGL;

var rootHalf = Math.Sqrt(0.5);
var uv = new Vector2(0.5, 0.25);
var trimArc = new SplineTrimCurve
{
    Degree = 2,
    ControlPoints = [new(1, 0), new(1, 1), new(0, 1)],
    Weights = [1, rootHalf, 1],
    Knots = [0, 0, 0, 1, 1, 1],
    StartParameter = 0,
    EndParameter = 1,
    Reversed = true
};
var data = new SplineSurfaceData
{
    DegreeU = 2,
    DegreeV = 1,
    ControlPointCountU = 3,
    ControlPointCountV = 2,
    ControlPoints = [new(1, 0, 0), new(1, 0, 2), new(1, 1, 0), new(1, 1, 2), new(0, 1, 0), new(0, 1, 2)],
    Weights = [1, 1, rootHalf, rootHalf, 1, 1],
    KnotsU = [0, 0, 0, 1, 1, 1],
    KnotsV = [0, 0, 1, 1],
    UMax = 1,
    VMax = 1,
    SourceSurfaceType = "B-spline",
    SourceFaceId = "test:cylinder",
    TrimSource = "UV curves",
    TrimLoops = [new SplineTrimLoop
    {
        IsOuter = true,
        Curves = [trimArc, Line(new(1, 0), new(0, 0)), Line(new(0, 0), new(0, 1))]
    }]
};

var solid = new TessellatedSolid([new Vector3(1, 0, 0), new(0, 1, 0), new(1, 0, 2)], [(0, 1, 2)],
    null, TessellatedSolidBuildOptions.Minimal, name: "Spline regression");
var spline = new Spline(data, solid.Faces);
solid.AddPrimitive(spline);
solid.NumberOfPrimitives = solid.Primitives.Count;
Equal(spline.EvaluatePosition(uv), new(rootHalf, rootHalf, 0.5));
Equal(spline.EvaluateNormal(uv), new(rootHalf, rootHalf, 0));
Equal(spline.EvaluatePosition(new(0, 0)), new(1, 0, 0));
Equal(spline.EvaluatePosition(new(1, 1)), new(0, 1, 2));
Curvatures(spline, uv, -1, 0);
Curvatures(spline, new(1, 1), -1, 0);
Require(spline.EvaluatePosition(new(-1, 0)).IsNull(), "Nonperiodic UV out of range");
Require(spline.LineIntersection(new(0.5, 0, 0.25), new(0, 1, 0)).Count() == 1, "Mesh-backed intersection");

const double roundedLower = 2.50670210473e-15;
const double roundedUpper = 73.80881864881702;
var endpointData = spline.Geometry;
endpointData.UMin = roundedLower;
endpointData.UMax = roundedUpper;
endpointData.KnotsU = [roundedLower, roundedLower, roundedLower, roundedUpper, roundedUpper, roundedUpper];
var endpointTrim = endpointData.TrimLoops[0].Curves[1];
endpointTrim.EndParameter = roundedUpper;
endpointTrim.Knots = [roundedLower, roundedLower, roundedUpper, roundedUpper];
var endpointSpline = new Spline(endpointData, null);
Equal(endpointSpline.EvaluatePosition(new(0, 0)), new(1, 0, 0));
Equal(endpointSpline.EvaluatePosition(new(double.BitIncrement(roundedUpper), 1)), new(0, 1, 2));
Require(endpointSpline.EvaluatePosition(new(-1e-9, 0)).IsNull(), "Surface UV outside roundoff tolerance");
Require(endpointTrim.EvaluatePosition(-1e-15) == new Vector2(1, 0), "Trim lower endpoint roundoff");
Require(endpointTrim.EvaluatePosition(double.BitIncrement(roundedUpper)) == new Vector2(0, 0), "Trim upper endpoint roundoff");
Require(endpointTrim.EvaluatePosition(-1e-9).IsNull(), "Trim parameter outside roundoff tolerance");

const double shiftedLower = 32.1026478659;
const double shiftedUpper = 32.526269758074655;
var shiftedData = spline.Geometry;
shiftedData.VMin = shiftedLower;
shiftedData.VMax = shiftedUpper;
shiftedData.KnotsV = [shiftedLower, shiftedLower, shiftedUpper, shiftedUpper];
var shiftedSpline = new Spline(shiftedData, null);
var outsideByOneStep = double.BitIncrement(shiftedUpper);
Equal(shiftedSpline.EvaluatePosition(new(1, outsideByOneStep)), new(0, 1, 2));
Equal(shiftedSpline.EvaluatePosition(new(0, double.BitDecrement(shiftedLower))), new(1, 0, 0));
Require(shiftedSpline.EvaluatePosition(new(1, double.BitIncrement(outsideByOneStep))).IsNull(), "Shifted UV outside one representable step");

data.Reversed = true;
var reversed = new Spline(data, null);
Equal(reversed.EvaluateNormal(uv), new(-rootHalf, -rootHalf, 0));
Curvatures(reversed, uv, 0, 1);

var transformed = (Spline)spline.Copy(copyTessellationElements: false);
var scale = Matrix4x4.CreateScale(2, 3, 4);
transformed.Transform(scale, false);
Equal(transformed.EvaluatePosition(uv), spline.EvaluatePosition(uv).Transform(scale));
Equal(transformed.EvaluateNormal(new(0, 0)), new(1, 0, 0));
Curvatures(transformed, new(0, 0), -2.0 / 9, 0);
Equal(spline.EvaluatePosition(uv), new(rootHalf, rootHalf, 0.5));
EqualTrim(transformed.Geometry.TrimLoops[0].Curves[0]);

var projective = new Matrix4x4(1, 0, 0, 0.1, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
var projected = (Spline)spline.Copy(copyTessellationElements: false);
projected.Transform(projective, false);
Equal(projected.EvaluatePosition(uv), spline.EvaluatePosition(uv).Transform(projective));

var mirrored = (Spline)spline.Copy(copyTessellationElements: false);
mirrored.Transform(Matrix4x4.CreateScale(-1, 1, 1), false);
Equal(mirrored.EvaluateNormal(uv), new(rootHalf, -rootHalf, 0));
Curvatures(mirrored, uv, 0, 1);

foreach (var (extension, format) in new[] { ("tvgl", FileType.TVGL), ("tvglz", FileType.TVGLz) })
{
    var path = Path.Combine(Path.GetTempPath(), $"tvgl-spline-{Guid.NewGuid():N}.{extension}");
    try
    {
        Require(IO.Save(solid, path, format), "Save native spline");
        Require(IO.Open(path, out SolidAssembly assembly, TessellatedSolidBuildOptions.Minimal), "Open native spline");
        var restored = (TessellatedSolid)assembly.Solids.Single();
        var saved = (Spline)restored.Primitives.Single();
        Require(saved.Faces.Count == 1 && ReferenceEquals(saved, saved.Faces.Single().BelongsToPrimitive), "Mesh face association");
        var geometry = saved.Geometry;
        Require(geometry.SourceFaceId == data.SourceFaceId && geometry.TrimSource == data.TrimSource, "Source provenance");
        Require(geometry.TrimLoops.Length == 1 && geometry.TrimLoops[0].IsOuter && geometry.TrimLoops[0].Curves.Length == 3, "Trim topology");
        EqualTrim(geometry.TrimLoops[0].Curves[0]);
        Equal(saved.EvaluatePosition(uv), new(rootHalf, rootHalf, 0.5));
        Curvatures(saved, uv, -1, 0);
    }
    finally { File.Delete(path); }
}

data.ControlPoints[0] = new Vector3(99, 99, 99);
var geometrySnapshot = spline.Geometry;
geometrySnapshot.ControlPoints[0] = new Vector3(-100, -100, -100);
Equal(spline.EvaluatePosition(new(0, 0)), new(1, 0, 0));

var singularData = spline.Geometry;
Array.Fill(singularData.ControlPoints, Vector3.Zero);
var singular = new Spline(singularData, null);
Require(singular.EvaluateNormal(uv).IsNull(), "Singular normal");
Require(!singular.TryEvaluatePrincipalCurvatures(uv, out var min, out var max) && double.IsNaN(min) && double.IsNaN(max), "Singular curvatures");

var periodicData = spline.Geometry;
periodicData.IsPeriodicU = true;
periodicData.KnotsU = [0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 4];
periodicData.ControlPointCountU = 9;
periodicData.UMax = 4;
var circle = new Vector2[] { new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1), new(0, -1), new(1, -1), new(1, 0) };
periodicData.ControlPoints = circle.SelectMany(p => new Vector3[] { new(p.X, p.Y, 0), new(p.X, p.Y, 2) }).ToArray();
periodicData.Weights = Enumerable.Range(0, circle.Length * 2).Select(i => i / 2 % 2 == 0 ? 1 : rootHalf).ToArray();
var periodic = new Spline(periodicData, null);
Equal(periodic.EvaluatePosition(new(4.5, uv.Y)), new(rootHalf, rootHalf, 0.5));
Equal(periodic.EvaluatePosition(new(-0.5, uv.Y)), new(rootHalf, -rootHalf, 0.5));
Equal(periodic.EvaluatePosition(new(4, 1)), new(1, 0, 2));
Curvatures(periodic, new(2, 1), -1, 0);
Console.WriteLine("Spline regression checks passed.");

void EqualTrim(SplineTrimCurve curve)
{
    Require(curve.Reversed && curve.Degree == 2 && curve.Knots.SequenceEqual(trimArc.Knots)
        && curve.Weights.SequenceEqual(trimArc.Weights), "Exact rational trim curve");
    var point = curve.EvaluatePosition(0.5);
    Near(point.X, rootHalf);
    Near(point.Y, rootHalf);
}

static SplineTrimCurve Line(Vector2 a, Vector2 b) => new()
{
    Degree = 1, ControlPoints = [a, b], Knots = [0, 0, 1, 1], StartParameter = 0, EndParameter = 1
};

static void Equal(Vector3 actual, Vector3 expected)
{
    Near(actual.X, expected.X);
    Near(actual.Y, expected.Y);
    Near(actual.Z, expected.Z);
}

static void Curvatures(Spline surface, Vector2 uv, double minimum, double maximum)
{
    Require(surface.TryEvaluatePrincipalCurvatures(uv, out var actualMin, out var actualMax), "Curvature evaluation");
    Near(actualMin, minimum);
    Near(actualMax, maximum);
}

static void Near(double actual, double expected) => Require(Math.Abs(expected - actual) < 1e-12, $"Expected {expected}, got {actual}");
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
