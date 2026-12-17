using System.Windows.Media.Media3D;
using HelixToolkit.Wpf;
using PackStudio.Core;

namespace PackStudio.Desktop.Tests;

static class PreviewGeometryChecks
{
    public static IEnumerable<GeometryModel3D> Surfaces(HelixViewport3D view) =>
        view.Children.OfType<ModelVisual3D>().Select(v => v.Content).OfType<Model3DGroup>()
            .SelectMany(group => group.Children.OfType<GeometryModel3D>())
            .Where(surface => surface.Geometry is MeshGeometry3D);

    public static int Count(HelixViewport3D view) =>
        Surfaces(view).Sum(surface => ((MeshGeometry3D)surface.Geometry).TriangleIndices.Count) / 36;

    public static int Outlined(HelixViewport3D view) =>
        view.Children.OfType<ModelVisual3D>().SelectMany(b => b.Children.OfType<LinesVisual3D>())
            .Sum(lines => lines.Points.Count) / 24;

    public static void Check(HelixViewport3D view, PackageModel model)
    {
        static Rect3D Bounds(Block block)
        {
            var bounds = new Rect3D(block.Origin.X, block.Origin.Y, block.Origin.Z, 0, 0, 0);
            var end = block.Maximum;
            bounds.Union(new Point3D(end.X, end.Y, end.Z));
            return bounds;
        }
        var expected = model.Blocks.GroupBy(b => Bounds(b)).ToDictionary(g => g.Key, g => g.Count());
        foreach (var surface in Surfaces(view))
        {
            var mesh = (MeshGeometry3D)surface.Geometry;
            if (!mesh.IsFrozen || mesh.Positions.Count % 24 != 0 || mesh.Normals.Count != mesh.Positions.Count ||
                mesh.TriangleIndices.Count != mesh.Positions.Count / 24 * 36)
                throw new Exception("incomplete box mesh");
            for (int start = 0; start < mesh.Positions.Count; start += 24)
            {
                var bounds = Rect3D.Empty;
                for (int i = start; i < start + 24; i++) bounds.Union(mesh.Positions[i]);
                if (!expected.TryGetValue(bounds, out int count) || count == 0)
                    throw new Exception($"unexpected box {bounds}");
                expected[bounds] = count - 1;
                int first = start / 24 * 36;
                for (int i = first; i < first + 36; i += 3)
                {
                    int a = mesh.TriangleIndices[i], b = mesh.TriangleIndices[i + 1], c = mesh.TriangleIndices[i + 2];
                    var normal = Vector3D.CrossProduct(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
                    if (a / 24 != start / 24 || b / 24 != a / 24 || c / 24 != a / 24 ||
                        Vector3D.DotProduct(normal, mesh.Normals[a]) <= 0)
                        throw new Exception("triangle crossed between blocks or normal reversed");
                }
            }
        }
        if (expected.Values.Any(n => n != 0)) throw new Exception("missing preview block");
        if (Outlined(view) != model.Blocks.Count) throw new Exception("each preview block must outline all twelve edges");
    }
}
