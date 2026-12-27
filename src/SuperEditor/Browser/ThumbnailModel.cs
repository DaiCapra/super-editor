using System.Numerics;
using BCnEncoder.Decoder;
using BCnEncoder.Shared;
using Rendition;
using SuperEditor.SceneView;

namespace SuperEditor.Browser;

/// <summary>
/// Draws a small picture of a model without the graphics card, whose own pictures can't be read back. It's plain: one
/// light and a sky, and of each material only its colour. The model stands and is lit as in the preview that turns, which
/// starts from the same side.
/// </summary>
public sealed class ThumbnailModel
{
    /// <summary>How many pixels are drawn along a side for each one of the picture, which smooths its edges.</summary>
    private const int Detail = 2;

    /// <summary>The room round the model, as a share of the picture's side.</summary>
    private const float Margin = 0.03f;

    /// <summary>A texture is read from its first level that's no bigger than this, as a small picture shows no more of it.</summary>
    private const int BiggestTexture = 512;

    /// <summary>The light from above, from the sides and from below, and how much the sun adds to what faces it.</summary>
    private static readonly Vector3 Zenith = new(0.5f, 0.52f, 0.56f);
    private static readonly Vector3 Ground = new(0.29f, 0.29f, 0.3f);
    private const float SunLight = 0.95f;
    private static readonly Vector3 ToSun = Vector3.Normalize(SceneViewGame.Sun.Direction);

    private readonly ModelData _model;
    private readonly int _size;
    private readonly Vector3[] _colors;
    private readonly float[] _solid;

    /// <summary>How near what's drawn at each pixel is: one over its distance, so nothing at all is 0.</summary>
    private readonly float[] _near;
    private readonly Dictionary<int, Texels?> _textures = [];

    /// <summary>Where the camera is.</summary>
    private Vector3 _eye;

    private ThumbnailModel(ModelData model, int size)
    {
        _model = model;
        _size = size;
        _colors = new Vector3[size * size];
        _solid = new float[size * size];
        _near = new float[size * size];
    }

    /// <summary>A vertex as the camera sees it.</summary>
    /// <param name="Place">Where it is in the picture, in pixels.</param>
    /// <param name="Near">One over its distance along the way the camera looks.</param>
    private readonly record struct Seen(Vector2 Place, float Near, Vector3 World, Vector3 Normal, Vector2 Uv);

    /// <summary>The colours of a texture, a row at a time.</summary>
    private sealed record Texels(int Width, int Height, byte[] Rgba);

    /// <summary>A picture of a model this many pixels wide and tall, clear round it, or null when there's nothing to see.</summary>
    public static ThumbnailPixels? Draw(ModelData model, int side)
    {
        var drawing = new ThumbnailModel(model, side * Detail);
        if (drawing.Look() is not { } seen)
        {
            return null;
        }

        // What light goes through is drawn over the rest.
        foreach (var part in model.Parts.OrderBy(part => IsClear(model.Materials[part.Material])))
        {
            for (uint i = part.FirstIndex; i + 2 < part.FirstIndex + part.IndexCount; i += 3)
            {
                drawing.Triangle(seen[model.Indices[i]], seen[model.Indices[i + 1]], seen[model.Indices[i + 2]], part.Material);
            }
        }

        return drawing._solid.Any(solid => solid > 0f) ? drawing.Pixels().Fit(side) : null;
    }

    private static bool IsClear(in ModelMaterial material) => (material.Flags & MaterialFlags.Transparent) != 0;

    /// <summary>
    /// Every vertex as the camera of the turning preview sees it, moved and scaled in the picture so that the model
    /// fills it. Null when the model has no size.
    /// </summary>
    private Seen[]? Look()
    {
        var used = _model.Indices.Distinct().Select(index => _model.Vertices[index].Position).ToArray();
        if (used.Length < 3)
        {
            return null;
        }

        var center = (used.Aggregate(Vector3.Min) + used.Aggregate(Vector3.Max)) / 2f;
        float radius = used.Max(point => Vector3.Distance(point, center));
        if (!(radius > 0f) || !float.IsFinite(radius))
        {
            return null;
        }

        var stand = ModelPreviewGame.Turned(new ModelPreviewData("", [], center, radius), 0f);
        var camera = new SceneCamera { Yaw = 0f, Pitch = 0.35f };
        camera.Frame(Vector3.Zero, 1f);
        var eye = camera.Position;
        var back = Vector3.Normalize(eye);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, back));
        var up = Vector3.Cross(back, right);

        var seen = new Seen[_model.Vertices.Length];
        for (int i = 0; i < seen.Length; i++)
        {
            ref readonly var vertex = ref _model.Vertices[i];
            var world = Vector3.Transform(vertex.Position * stand.Scale, stand.Rotation) + stand.Position;
            var from = world - eye;
            float near = 1f / -Vector3.Dot(from, back);
            var place = new Vector2(Vector3.Dot(from, right), -Vector3.Dot(from, up)) * near;
            seen[i] = new Seen(place, near, world, Vector3.Transform(vertex.Normal, stand.Rotation), vertex.Uv);
        }

        _eye = eye;
        return Fill(seen) ? seen : null;
    }

    /// <summary>Moves and scales what's seen so that it fills the picture. Returns whether it has any size there.</summary>
    private bool Fill(Seen[] seen)
    {
        var least = new Vector2(float.MaxValue);
        var most = new Vector2(float.MinValue);
        foreach (uint index in _model.Indices)
        {
            least = Vector2.Min(least, seen[index].Place);
            most = Vector2.Max(most, seen[index].Place);
        }

        float widest = MathF.Max(most.X - least.X, most.Y - least.Y);
        if (!(widest > 0f))
        {
            return false;
        }

        float scale = _size * (1f - Margin * 2f) / widest;
        var middle = (least + most) / 2f;
        for (int i = 0; i < seen.Length; i++)
        {
            seen[i] = seen[i] with { Place = (seen[i].Place - middle) * scale + new Vector2(_size / 2f) };
        }

        return true;
    }

    private void Triangle(in Seen a, in Seen b, in Seen c, int material)
    {
        float area = Cross(b.Place - a.Place, c.Place - a.Place);
        if (area == 0f || !float.IsFinite(area))
        {
            return;
        }

        // A side that's seen from behind is lit as if it faced the camera. Its normals say which side that is, as not
        // every model's triangles go round the same way.
        var face = Vector3.Cross(b.World - a.World, c.World - a.World);
        if (Vector3.Dot(face, a.Normal + b.Normal + c.Normal) < 0f)
        {
            face = -face;
        }

        float side = Vector3.Dot(face, _eye - a.World) < 0f ? -1f : 1f;
        var least = Vector2.Min(Vector2.Min(a.Place, b.Place), c.Place);
        var most = Vector2.Max(Vector2.Max(a.Place, b.Place), c.Place);
        int right = Math.Min(_size - 1, (int)MathF.Floor(most.X - 0.5f));
        int bottom = Math.Min(_size - 1, (int)MathF.Floor(most.Y - 0.5f));
        for (int y = Math.Max(0, (int)MathF.Ceiling(least.Y - 0.5f)); y <= bottom; y++)
        {
            for (int x = Math.Max(0, (int)MathF.Ceiling(least.X - 0.5f)); x <= right; x++)
            {
                var at = new Vector2(x + 0.5f, y + 0.5f);
                float ofA = Cross(b.Place - at, c.Place - at) / area;
                float ofB = Cross(c.Place - at, a.Place - at) / area;
                float ofC = 1f - ofA - ofB;
                if (ofA < 0f || ofB < 0f || ofC < 0f)
                {
                    continue;
                }

                // Things far away get smaller, so what's between the corners goes by how near each is.
                float near = ofA * a.Near + ofB * b.Near + ofC * c.Near;
                int pixel = y * _size + x;
                if (near <= _near[pixel])
                {
                    continue;
                }

                var shares = new Vector3(ofA * a.Near, ofB * b.Near, ofC * c.Near) / near;
                var normal = a.Normal * shares.X + b.Normal * shares.Y + c.Normal * shares.Z;
                var uv = a.Uv * shares.X + b.Uv * shares.Y + c.Uv * shares.Z;
                Put(pixel, near, _model.Materials[material], normal * side, uv);
            }
        }
    }

    /// <summary>Lays a point of a surface over what's at a pixel already.</summary>
    private void Put(int pixel, float near, in ModelMaterial material, Vector3 normal, Vector2 uv)
    {
        var color = material.BaseColor * Texel(material.BaseColorTexture, uv);
        if (color.W < material.AlphaCutoff)
        {
            return;
        }

        float length = normal.Length();
        normal = length > 0f ? normal / length : Vector3.UnitY;
        var light = Vector3.Lerp(Ground, Zenith, normal.Y * 0.5f + 0.5f) + new Vector3(SunLight * MathF.Max(0f, Vector3.Dot(normal, ToSun)));

        // Only a texture says which parts of such a material glow, so without reading that one none of it does.
        var glow = material.EmissiveTexture < 0 ? material.Emissive : Vector3.Zero;
        var shown = Vector3.Min(color.AsVector3() * light + glow, Vector3.One);
        if (!IsClear(material))
        {
            _colors[pixel] = shown;
            _solid[pixel] = 1f;
            _near[pixel] = near;
            return;
        }

        float solid = Math.Clamp(color.W, 0f, 1f);
        float all = solid + _solid[pixel] * (1f - solid);
        if (all > 0f)
        {
            _colors[pixel] = Vector3.Lerp(_colors[pixel], shown, solid / all);
            _solid[pixel] = all;
        }
    }

    /// <summary>A texture's colour in light at a place on it, which goes on past its edges. Without a texture it's white.</summary>
    private Vector4 Texel(int texture, Vector2 uv)
    {
        if (texture < 0)
        {
            return Vector4.One;
        }

        if (!_textures.TryGetValue(texture, out var texels))
        {
            _textures.Add(texture, texels = Read(_model.Textures[texture]));
        }

        if (texels is null || !float.IsFinite(uv.X + uv.Y))
        {
            return Vector4.One;
        }

        int x = Math.Min(texels.Width - 1, (int)((uv.X - MathF.Floor(uv.X)) * texels.Width));
        int y = Math.Min(texels.Height - 1, (int)((uv.Y - MathF.Floor(uv.Y)) * texels.Height));
        var rgba = texels.Rgba.AsSpan((y * texels.Width + x) * 4, 4);
        return new Vector4(ThumbnailPixels.ToLight(rgba[0]), ThumbnailPixels.ToLight(rgba[1]), ThumbnailPixels.ToLight(rgba[2]), rgba[3] / 255f);
    }

    /// <summary>A texture's pixels, or null when it's stored in a way that isn't for colours.</summary>
    private static Texels? Read(TextureData texture)
    {
        if (texture.Format is not (TextureFormat.Rgba8 or TextureFormat.Bc7))
        {
            return null;
        }

        int level = 0;
        while (level < texture.Mips.Length - 1 && Math.Max(texture.Width, texture.Height) >> level > BiggestTexture)
        {
            level++;
        }

        int width = Math.Max(1, texture.Width >> level);
        int height = Math.Max(1, texture.Height >> level);
        byte[] pixels = texture.Mips[level];
        if (texture.Format == TextureFormat.Bc7)
        {
            // One thread is enough, as nobody waits for this and the game may be being built.
            var decoder = new BcDecoder { Options = { IsParallel = false } };
            var colors = decoder.DecodeRaw(pixels, width, height, CompressionFormat.Bc7);
            pixels = new byte[width * height * 4];
            for (int i = 0; i < colors.Length; i++)
            {
                (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (colors[i].r, colors[i].g, colors[i].b, colors[i].a);
            }
        }

        return new Texels(width, height, pixels);
    }

    private ThumbnailPixels Pixels()
    {
        byte[] rgba = new byte[_size * _size * 4];
        for (int i = 0; i < _colors.Length; i++)
        {
            if (_solid[i] > 0f)
            {
                rgba[i * 4] = ThumbnailPixels.FromLight(_colors[i].X);
                rgba[i * 4 + 1] = ThumbnailPixels.FromLight(_colors[i].Y);
                rgba[i * 4 + 2] = ThumbnailPixels.FromLight(_colors[i].Z);
                rgba[i * 4 + 3] = ThumbnailPixels.ToByte(_solid[i]);
            }
        }

        return new ThumbnailPixels(_size, _size, rgba);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
