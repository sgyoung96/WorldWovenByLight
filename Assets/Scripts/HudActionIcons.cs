using UnityEngine;

internal sealed class HudActionIcons
{
    private const int Size = 64;
    private readonly Texture2D atlas;

    internal Sprite Shift { get; }
    internal Sprite Inspect { get; }
    internal Sprite Attack { get; }
    internal Sprite SkillOne { get; }
    internal Sprite SkillTwo { get; }
    internal Sprite Mission { get; }
    internal Sprite Status { get; }
    internal Sprite Collection { get; }
    internal Sprite Settings { get; }
    internal Sprite MenuTile { get; }

    internal HudActionIcons()
    {
        atlas = new Texture2D(Size * 10, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Shift = Draw(0,
            new[] { V(6, 18), V(7, 22), V(10, 25), V(14, 26), V(19, 26), V(23, 23), V(25, 20) },
            new[] { V(19, 20), V(25, 20), V(25, 26) },
            new[] { V(26, 14), V(25, 10), V(22, 7), V(18, 6), V(13, 6), V(9, 9), V(7, 12) },
            new[] { V(13, 12), V(7, 12), V(7, 6) });
        Inspect = Draw(1, Circle(13.5f, 18.5f, 8f), new[] { V(19.2f, 12.8f), V(27, 5) });
        Attack = Draw(2,
            new[] { V(19, 22), V(23, 27), V(28, 28), V(27, 23), V(23, 19) },
            new[] { V(13, 10), V(8, 5), V(5, 8), V(11, 14) },
            new[] { V(5, 15), V(12, 8) },
            new[] { V(19, 13), V(5, 24), V(4, 28), V(9, 27), V(22, 16) },
            new[] { V(17, 9), V(24, 17) },
            new[] { V(19, 11), V(24, 5), V(27, 8), V(22, 14) });
        SkillOne = Draw(3,
            new[] { V(13, 25), V(17, 17), V(23, 14), V(17, 11), V(13, 3), V(9, 11), V(3, 14), V(9, 17), V(13, 25) },
            Circle(25f, 24f, 2.3f));
        SkillTwo = Draw(4,
            new[] { V(18, 28), V(6, 14), V(14, 14), V(12, 4), V(26, 19), V(18, 19), V(18, 28) });
        Mission = Draw(5,
            new[] { V(10, 9), V(10, 25), V(8, 27), V(5, 26), V(4, 24), V(4, 21), V(10, 21) },
            new[] { V(8, 27), V(22, 27), V(24, 25), V(24, 10) },
            new[] { V(10, 9), V(12, 6), V(25, 6), V(28, 8), V(28, 11), V(13, 11), V(13, 9) },
            new[] { V(14, 22), V(20, 22) }, new[] { V(14, 17), V(20, 17) });
        Status = Draw(6, Circle(16, 22, 4.5f),
            new[] { V(7, 6), V(8, 10), V(11, 13), V(16, 14), V(21, 13), V(24, 10), V(25, 6) });
        Collection = Draw(7,
            new[] { V(16, 23), V(10, 26), V(4, 25), V(4, 10), V(10, 11), V(16, 8), V(22, 11), V(28, 10),
                V(28, 25), V(22, 26), V(16, 23), V(16, 8) });
        Settings = Draw(8, GearOutline(), Circle(16, 16, 4f));
        MenuTile = DrawMenuTile(9);
        atlas.Apply(false, true);
    }

    private Sprite Draw(int column, params Vector2[][] paths)
    {
        var pixels = new Color32[Size * Size];
        foreach (var path in paths)
        {
            for (int i = 1; i < path.Length; i++)
                DrawStroke(pixels, path[i - 1] * 2f, path[i] * 2f);
        }

        return StoreSprite(column, pixels);
    }

    private Sprite DrawMenuTile(int column)
    {
        const float cornerRadius = 15f;
        const float straightHalfExtent = Size * 0.5f - 1f - cornerRadius;
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - Size * 0.5f) - straightHalfExtent);
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - Size * 0.5f) - straightHalfExtent);
                float coverage = Mathf.Clamp01(cornerRadius + 0.5f - new Vector2(dx, dy).magnitude);
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
        }

        return StoreSprite(column, pixels);
    }

    private Sprite StoreSprite(int column, Color32[] pixels)
    {
        int left = column * Size;
        atlas.SetPixels32(left, 0, Size, Size, pixels);
        return Sprite.Create(atlas, new Rect(left, 0, Size, Size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
    }

    private static void DrawStroke(Color32[] pixels, Vector2 start, Vector2 end)
    {
        const float radius = 2.15f;
        const float padding = radius + 0.5f;
        Vector2 segment = end - start;
        int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(start.x, end.x) - padding));
        int right = Mathf.Min(Size, Mathf.CeilToInt(Mathf.Max(start.x, end.x) + padding));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(start.y, end.y) - padding));
        int top = Mathf.Min(Size, Mathf.CeilToInt(Mathf.Max(start.y, end.y) + padding));
        for (int y = bottom; y < top; y++)
        {
            for (int x = left; x < right; x++)
            {
                Vector2 offset = new Vector2(x + 0.5f, y + 0.5f) - start;
                float t = Mathf.Clamp01(Vector2.Dot(offset, segment) / segment.sqrMagnitude);
                float coverage = Mathf.Clamp01(padding - (offset - t * segment).magnitude);
                int index = y * Size + x;
                byte alpha = (byte)Mathf.RoundToInt(coverage * 255f);
                if (alpha > pixels[index].a)
                    pixels[index] = new Color32(255, 255, 255, alpha);
            }
        }
    }

    private static Vector2[] Circle(float x, float y, float radius)
    {
        const int segments = 24;
        var points = new Vector2[segments + 1];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * (2f * Mathf.PI / segments);
            points[i] = V(x + Mathf.Cos(angle) * radius, y + Mathf.Sin(angle) * radius);
        }

        points[segments] = points[0];
        return points;
    }

    private static Vector2[] GearOutline()
    {
        const int teeth = 8;
        var points = new Vector2[teeth * 4 + 1];
        for (int i = 0; i < teeth * 4; i++)
        {
            float angle = (i - 0.5f) * (2f * Mathf.PI / (teeth * 4));
            float radius = i % 4 < 2 ? 12f : 9.5f;
            points[i] = V(16f + Mathf.Cos(angle) * radius, 16f + Mathf.Sin(angle) * radius);
        }

        points[teeth * 4] = points[0];
        return points;
    }

    private static Vector2 V(float x, float y) => new Vector2(x, y);

    internal void Destroy()
    {
        Object.Destroy(Shift);
        Object.Destroy(Inspect);
        Object.Destroy(Attack);
        Object.Destroy(SkillOne);
        Object.Destroy(SkillTwo);
        Object.Destroy(Mission);
        Object.Destroy(Status);
        Object.Destroy(Collection);
        Object.Destroy(Settings);
        Object.Destroy(MenuTile);
        Object.Destroy(atlas);
    }
}
