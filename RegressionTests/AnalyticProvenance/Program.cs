using TVGL;

var triangle = new TessellatedSolid([new Vector3(1, 0, 2), new(0, 1, 2), new(2, 0, 4)], [(0, 2, 1)],
    null, TessellatedSolidBuildOptions.Minimal, name: "Analytic provenance regression");
var apex = Vector3.Zero;
var axis = Vector3.UnitZ;
var samplePosition = new Vector3(1, 0, 2);
var sampleNormal = new Vector3(1, 0, -0.5).Normalize();
var cone = new Cone(apex, axis, 0.5, true) { Length = 5 };
var source = new AnalyticSurfaceProvenance
{
    SourceFaceId = "fixture:cone",
    SourceSurfaceType = "CATCone",
    Definition = new AnalyticSurfaceDefinition { Kind = AnalyticSurfaceKind.Cone, Origin = apex, Axis = axis, ConeAperture = 0.5 },
    ParameterFrame = new AnalyticSurfaceParameterFrame
    {
        Origin = new(0, 0, 2), XDirection = Vector3.UnitX, YDirection = Vector3.UnitY, Axis = axis,
        UScale = 2, UOffset = 0.25, VScale = 1, VOffset = -1, BaseRadius = 1
    },
    Reversed = false,
    UMin = 0,
    UMax = 2,
    VMin = 0,
    VMax = 4,
    TrimSource = "kernel UV curves",
    TrimLoops = [new SplineTrimLoop
    {
        IsOuter = true,
        Curves = [Line(new(0, 0), new(2, 0)), Line(new(2, 0), new(0, 4)), Line(new(0, 4), new(0, 0))]
    }],
    Witnesses = [new AnalyticSurfaceWitness { UV = new Vector2(0.25, 0.5), Position = samplePosition, Normal = sampleNormal }],
    NativeTolerance = 0.0001,
    Verification = AnalyticSurfaceVerification.NativeWitnesses
};
cone.SetAnalyticProvenance(source);
cone.SetFacesAndVertices(triangle.Faces);
triangle.AddPrimitive(cone);
triangle.NumberOfPrimitives = triangle.Primitives.Count;
Require(cone.IsPositive == true, "A discrepant facet must not change CAD orientation");
Require(cone.AnalyticProvenance.SourceToCurrent == null, "Initially in source coordinates");
source.Definition.ConeAperture = 2;
source.Witnesses[0].Normal = -sampleNormal;
source.TrimLoops[0].Curves[0].ControlPoints[0] = new(100, 100);
var detached = cone.AnalyticProvenance;
detached.Definition.ConeAperture = 3;
detached.OriginalDefinition.ConeAperture = 4;
detached.Witnesses[0].Position = apex;
detached.TrimLoops[0].Curves[0].ControlPoints[0] = new(50, 50);
Near(cone.AnalyticProvenance.Definition.ConeAperture, 0.5);
Near(cone.AnalyticProvenance.OriginalDefinition.ConeAperture, 0.5);
Equal(cone.AnalyticProvenance.Witnesses[0].Position, samplePosition);
Equal(cone.AnalyticProvenance.Witnesses[0].Normal, sampleNormal);
Require(cone.AnalyticProvenance.TrimLoops[0].Curves[0].ControlPoints[0] == Vector2.Zero, "Trim snapshot is independent");

var reassociated = (Cone)cone.Copy(triangle.Faces, doNotResetFaceDependentValues: false);
Require(reassociated.IsPositive == true, "Reassociated faces retain source orientation");
cone.SetFacesAndVertices(triangle.Faces);
var tampered = (Cone)cone.Copy(copyTessellationElements: false);
tampered.Aperture = 0.75;
Near(tampered.AnalyticProvenance.Definition.ConeAperture, 0.5);
Near(tampered.Aperture, 0.75);

foreach (var (extension, format) in new[] { ("tvgl", FileType.TVGL), ("tvglz", FileType.TVGLz) })
{
    var restored = RoundTrip(triangle, extension, format);
    var nativeCone = (Cone)restored.Primitives.Single();
    var provenance = nativeCone.AnalyticProvenance;
    Require(nativeCone.IsPositive == true && provenance.Verification == AnalyticSurfaceVerification.NativeWitnesses, "Source orientation and verification survive IO");
    Require(provenance.SourceFaceId == "fixture:cone" && provenance.SourceSurfaceType == "CATCone", "Source identity survives IO");
    Require(provenance.TrimLoops.Single().Curves.Length == 3 && provenance.TrimSource == "kernel UV curves", "Exact source trims survive IO");
    Require(provenance.UMin == 0 && provenance.VMax == 4 && provenance.Reversed == false, "UV bounds and source orientation survive IO");
    Near(provenance.ParameterFrame.UOffset.Value, 0.25);
    Near(provenance.NativeTolerance.Value, 0.0001);
    Equal(provenance.Witnesses[0].Normal, sampleNormal);
    Equal(provenance.OriginalWitnesses[0].Position, samplePosition);
}

var transformed = RoundTrip(triangle, "tvglz", FileType.TVGLz);
var rotation = Matrix4x4.CreateRotationY(0.63);
var scaleAndTranslation = Matrix4x4.CreateScale(3) * Matrix4x4.CreateTranslation(3, -2, 1);
transformed.Transform(rotation);
transformed.Transform(scaleAndTranslation);
var transformedCone = (Cone)transformed.Primitives.Single();
var current = transformedCone.AnalyticProvenance;
Require(current.Verification == AnalyticSurfaceVerification.NativeWitnesses, "Similarity preserves source evidence status");
Near(transformedCone.Aperture, 0.5);
Near(transformedCone.Length, 15);
Near(current.NativeTolerance.Value, 0.0003);
Near(current.ParameterFrame.BaseRadius.Value, 3);
Near(current.ParameterFrame.LengthScale, 3);
Near(current.OriginalParameterFrame.LengthScale, 1);
Equal(current.Witnesses[0].Position, samplePosition.Transform(rotation).Transform(scaleAndTranslation));
Equal(current.Witnesses[0].Position, samplePosition.Transform(current.SourceToCurrent.Value));
Equal(current.Witnesses[0].Normal, sampleNormal.TransformNoTranslate(rotation));
Equal(current.Witnesses[0].Normal, transformedCone.GetNormalAtPoint(current.Witnesses[0].Position));
Near(transformedCone.DistanceToPoint(current.Witnesses[0].Position), 0);
Require(current.TrimLoops[0].Curves[0].ControlPoints[1] == new Vector2(2, 0), "UV trims stay fixed during coordinate transforms");

var transformedCopy = RoundTrip(transformed, "tvglz", FileType.TVGLz);
var roundTripped = transformedCopy.Primitives.Single().AnalyticProvenance;
Equal(roundTripped.Witnesses[0].Position, samplePosition.Transform(roundTripped.SourceToCurrent.Value));
Equal(roundTripped.OriginalWitnesses[0].Position, samplePosition);
Near(roundTripped.OriginalNativeTolerance.Value, 0.0001);

var mirrored = (Cone)cone.Copy(copyTessellationElements: false);
mirrored.Transform(Matrix4x4.CreateScale(-1, 1, 1), false);
var mirroredSource = mirrored.AnalyticProvenance;
Require(mirrored.IsPositive == false, "Mirrored analytic polarity follows unchanged mesh winding");
Equal(mirroredSource.Witnesses[0].Normal, mirrored.GetNormalAtPoint(mirroredSource.Witnesses[0].Position));

var plane = new Plane { Normal = Vector3.UnitZ, DistanceToOrigin = 2 };
plane.Transform(Matrix4x4.CreateScale(-3, 3, 3), false);
Equal(plane.Normal, -Vector3.UnitZ);
Near(plane.DistanceToOrigin, -6);

transformed.Transform(Matrix4x4.CreateScale(1, 3, 2));
var invalid = transformedCone.AnalyticProvenance;
Require(invalid.Verification == AnalyticSurfaceVerification.InvalidatedByTransform && invalid.Definition == null && invalid.Witnesses == null,
    "Nonuniform scale invalidates current analytic evidence");
Near(invalid.OriginalDefinition.ConeAperture, 0.5);
Equal(invalid.OriginalWitnesses[0].Position, samplePosition);
var invalidAfterIo = RoundTrip(transformed, "tvglz", FileType.TVGLz).Primitives.Single().AnalyticProvenance;
Require(invalidAfterIo.Verification == AnalyticSurfaceVerification.InvalidatedByTransform && invalidAfterIo.SourceToCurrent.HasValue,
    "Invalidation and transform survive IO");
Equal(invalidAfterIo.OriginalWitnesses[0].Normal, sampleNormal);

source.Witnesses = [];
var missingWitnesses = new Cone(apex, axis, 0.5, true);
missingWitnesses.SetAnalyticProvenance(source);
Require(missingWitnesses.AnalyticProvenance.Verification == AnalyticSurfaceVerification.Unverified,
    "Claimed native evidence needs finite independent witnesses");
CheckMirroredPlaneProvenance();
Console.WriteLine("Analytic provenance regression checks passed.");

static TessellatedSolid RoundTrip(TessellatedSolid solid, string extension, FileType format)
{
    var path = Path.Combine(Path.GetTempPath(), $"tvgl-analytic-source-{Guid.NewGuid():N}.{extension}");
    try
    {
        Require(IO.Save(solid, path, format), "Save native solid");
        Require(IO.Open(path, out SolidAssembly assembly, TessellatedSolidBuildOptions.Minimal), "Load native solid");
        return (TessellatedSolid)assembly.Solids.Single();
    }
    finally { File.Delete(path); }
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

static void Near(double actual, double expected) => Require(Math.Abs(expected - actual) < 1e-12, $"Expected {expected}, got {actual}");
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckMirroredPlaneProvenance()
{
    foreach (var reversed in new[] { false, true })
    {
        var normal = reversed ? -Vector3.UnitZ : Vector3.UnitZ;
        var solid = new TessellatedSolid([new Vector3(0, 0, 2), new(1, 0, 2), new(0, 1, 2)],
            reversed ? [(0, 2, 1)] : [(0, 1, 2)], null, TessellatedSolidBuildOptions.Minimal);
        var plane = new Plane { Normal = normal, DistanceToOrigin = normal.Z * 2 };
        plane.SetAnalyticProvenance(new AnalyticSurfaceProvenance
        {
            SourceFaceId = "fixture:plane", Reversed = reversed,
            Definition = new() { Kind = AnalyticSurfaceKind.Plane, Origin = new(0, 0, 2), Axis = Vector3.UnitZ },
            ParameterFrame = new()
            {
                Origin = new(0, 0, 2), XDirection = Vector3.UnitX, YDirection = Vector3.UnitY, Axis = Vector3.UnitZ
            },
            Witnesses = [new() { Position = new(0, 0, 2), Normal = normal }],
            Verification = AnalyticSurfaceVerification.NativeWitnesses
        });
        plane.SetFacesAndVertices(solid.Faces);
        solid.AddPrimitive(plane);
        solid.NumberOfPrimitives = solid.Primitives.Count;
        foreach (var matrix in new[]
        {
            Matrix4x4.CreateRotationY(0.63),
            Matrix4x4.CreateScale(-3, 3, 3) * Matrix4x4.CreateTranslation(3, -2, 1),
            Matrix4x4.CreateScale(-1, 1, 1) // A second reflection must restore handedness.
        })
        {
            solid.Transform(matrix);
            CheckPlaneEvidence(plane, reversed);
            foreach (var (extension, format) in new[] { ("tvgl", FileType.TVGL), ("tvglz", FileType.TVGLz) })
                CheckPlaneEvidence((Plane)RoundTrip(solid, extension, format).Primitives.Single(), reversed);
        }
    }
}

static void CheckPlaneEvidence(Plane plane, bool reversed)
{
    var evidence = plane.AnalyticProvenance;
    Require(evidence.Verification == AnalyticSurfaceVerification.NativeWitnesses, "Plane evidence stays verified");
    Require(evidence.Reversed == reversed, "Plane UV reversal is unchanged");
    var uvNormal = evidence.ParameterFrame.XDirection.Cross(evidence.ParameterFrame.YDirection).Normalize();
    Equal(evidence.Definition.Axis, uvNormal);
    Equal(evidence.ParameterFrame.Axis, uvNormal);
    Equal(evidence.Witnesses[0].Normal, reversed ? -uvNormal : uvNormal);
    Equal(plane.Normal, evidence.Witnesses[0].Normal);
    Equal(plane.LargestFace.Normal, plane.Normal);
    Near(plane.Normal.Dot(evidence.Witnesses[0].Position), plane.DistanceToOrigin);
    Equal(evidence.OriginalDefinition.Axis, Vector3.UnitZ);
    Equal(evidence.OriginalParameterFrame.Axis, Vector3.UnitZ);
    Equal(evidence.OriginalWitnesses[0].Normal, reversed ? -Vector3.UnitZ : Vector3.UnitZ);
}
