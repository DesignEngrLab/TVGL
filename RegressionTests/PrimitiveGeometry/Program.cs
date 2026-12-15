using TVGL;

if (args.Length == 0 || args.Contains("cone")) CheckCones();
if (args.Length == 0 || args.Contains("torus")) CheckTori();
Console.WriteLine("Primitive geometry regression checks passed.");

static void CheckCones()
{
    var rotation = Matrix4x4.CreateRotationY(0.63);
    foreach (var (name, transform, aperture, length) in new[]
    {
        ("uniform scale", Matrix4x4.CreateScale(3), 0.5, 15.0),
        ("rotation", rotation, 0.5, 5.0),
        ("rotation, scale and translation", rotation * Matrix4x4.CreateScale(3)
            * Matrix4x4.CreateTranslation(3, -2, 1), 0.5, 15.0),
        // Equal radial scales preserve a circular cone; apply rotation afterwards to catch frame mixing.
        ("axial scale and rotation", Matrix4x4.CreateScale(2, 2, 3) * rotation, 1.0 / 3, 15.0)
    })
    {
        var cone = new Cone(Vector3.Zero, Vector3.UnitZ, 0.5, true) { Length = 5 };
        cone.Transform(transform, false);
        Near(cone.Aperture, aperture, $"{name}: cone slope");
        Near(cone.Length, length, $"{name}: cone axial extent");
        for (var i = 0; i < 12; i++)
        {
            var angle = Math.Tau * i / 12;
            var point = new Vector3(Math.Cos(angle), Math.Sin(angle), 2).Transform(transform);
            Near(cone.DistanceToPoint(point), 0, $"{name}: transformed surface point {i}");
        }
    }
    var infinite = new Cone(Vector3.Zero, Vector3.UnitZ, 0.5, true);
    infinite.Transform(Matrix4x4.CreateScale(3), false);
    Require(double.IsPositiveInfinity(infinite.Length), "An unbounded cone stays unbounded");
}

static void CheckTori()
{
    foreach (var (start, span, subdivisions) in new[]
    {
        (0.0, 90.0, 24),       // Previously reported the complementary 270 degrees.
        (350.0, 30.0, 24),     // Crosses the angular seam; previously reported 330 degrees.
        (80.0, 10.0, 24),      // Previously reported 350 degrees.
        (0.0, 270.0, 72),
        (0.0, 360.0, 96)
    })
    {
        var torus = TorusPatch(start, span, subdivisions);
        Near(torus.FindLargestEncompassingAnglesInTubeCrossSection(), span * Math.PI / 180,
            $"Torus patch {start}..{start + span} degrees");
        // Missing boundary metadata must not change mesh-derived coverage.
        torus.Borders = null;
        Near(torus.FindLargestEncompassingAnglesInTubeCrossSection(), span * Math.PI / 180,
            "Torus coverage without borders");
    }
    // A triangle spanning antipodal tube angles has no unambiguous local arc.
    // Document the conservative full-circle fallback rather than claiming an exact half-circle.
    Near(TorusPatch(0, 180, 1).FindLargestEncompassingAnglesInTubeCrossSection(), Math.Tau,
        "Ambiguous coarse torus coverage is conservative");
}

static Torus TorusPatch(double start, double span, int tubeSubdivisions)
{
    const int hoopSubdivisions = 24;
    const double majorRadius = 1000;
    const double minorRadius = 1;
    var points = new List<Vector3>();
    var triangles = new List<(int, int, int)>();
    for (var u = 0; u < hoopSubdivisions; u++)
    for (var v = 0; v <= tubeSubdivisions; v++)
    {
        var hoopAngle = Math.Tau * u / hoopSubdivisions;
        var tubeAngle = (start + span * v / tubeSubdivisions) * Math.PI / 180;
        var radius = majorRadius + minorRadius * Math.Cos(tubeAngle);
        points.Add(new(radius * Math.Cos(hoopAngle), radius * Math.Sin(hoopAngle),
            minorRadius * Math.Sin(tubeAngle)));
    }
    for (var u = 0; u < hoopSubdivisions; u++)
    for (var v = 0; v < tubeSubdivisions; v++)
    {
        var a = u * (tubeSubdivisions + 1) + v;
        var b = ((u + 1) % hoopSubdivisions) * (tubeSubdivisions + 1) + v;
        triangles.Add((a, b, b + 1));
        triangles.Add((a, b + 1, a + 1));
    }
    var solid = new TessellatedSolid(points, triangles, null, TessellatedSolidBuildOptions.Minimal);
    var torus = new Torus(Vector3.Zero, Vector3.UnitZ, majorRadius, minorRadius, solid.Faces);
    // Supply both closed hoop borders so the complementary-span regression also exercises
    // the original boundary algorithm, rather than merely failing on absent metadata.
    torus.Borders = new List<BorderLoop>();
    foreach (var v in new[] { 0, tubeSubdivisions })
    {
        var vertices = Enumerable.Range(0, hoopSubdivisions)
            .Select(u => new Vertex(points[u * (tubeSubdivisions + 1) + v])).ToArray();
        var border = new BorderLoop { IsClosed = true };
        for (var u = 0; u < hoopSubdivisions; u++)
            ((EdgePath)border).AddEnd(new Edge(vertices[u], vertices[(u + 1) % hoopSubdivisions], false), true);
        torus.Borders.Add(border);
    }
    return torus;
}

static void Near(double actual, double expected, string message) =>
    Require(Math.Abs(actual - expected) < 1e-9, $"{message}: expected {expected}, got {actual}");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
