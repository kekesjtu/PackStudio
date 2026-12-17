using System.Windows.Media.Media3D;
using PackStudio.Core;

namespace PackStudio.Desktop;

internal sealed record PreviewProjection(Matrix3D Transform, double Width, double Height, double PixelsPerMillimeter)
{
    public bool Intersects(Block block) => Intersects(new Rect3D(block.Origin.X, block.Origin.Y, block.Origin.Z,
        block.Size.X, block.Size.Y, block.Size.Z));

    public bool Intersects(Rect3D bounds)
    {
        // 仅在八个角全落在同一裁剪平面外时排除。透视除法之前判断，避免跨过相机时误剔除。
        int outside = 15;
        for (int i = 0; i < 8; i++)
        {
            var p = Transform.Transform(new Point4D(bounds.X + (i & 1) * bounds.SizeX,
                bounds.Y + ((i >> 1) & 1) * bounds.SizeY, bounds.Z + (i >> 2) * bounds.SizeZ, 1));
            outside &= (p.X < 0 ? 1 : 0) | (p.X > Width * p.W ? 2 : 0) |
                       (p.Y < 0 ? 4 : 0) | (p.Y > Height * p.W ? 8 : 0);
            if (outside == 0) return true;
        }
        return false;
    }
}
