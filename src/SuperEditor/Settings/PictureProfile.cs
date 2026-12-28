namespace SuperEditor.Settings;

/// <summary>
/// A ready-made set of the settings that decide what a frame of the scene view costs, to pick in one go. It's no
/// setting of its own: picking one writes those settings, and the one that's picked is whichever they match, so
/// changing one of them by hand leaves none picked.
/// </summary>
/// <param name="Name">What it's called where it's picked.</param>
/// <param name="About">What it gives and what it leaves out, for whoever is choosing.</param>
/// <param name="RenderScale">How much of the view's width and height the scene is drawn with.</param>
public sealed record PictureProfile(
    string Name,
    string About,
    float RenderScale,
    bool SunShadows,
    bool ContactShadows,
    bool AmbientOcclusion,
    bool AntiAliasing)
{
    /// <summary>What shows as picked when the settings match none of the profiles.</summary>
    public const string Custom = "Custom";

    /// <summary>The profiles, from the cheapest to the finest. The last is how the editor is before anyone changes it.</summary>
    public static IReadOnlyList<PictureProfile> All { get; } =
    [
        new("Fast", "Three quarters of the pixels across, with no shadows, shading or smoothing", 0.75f, false, false, false, false),
        new("Balanced", "Every pixel, with the sun's shadows and smooth edges", 1f, true, false, false, true),
        new("Best", "Every pixel, with all the shadows and shading", 1f, true, true, true, true),
    ];

    /// <summary>The one the editor has before anyone changes it.</summary>
    public static PictureProfile Default => All[^1];

    /// <summary>The profile the settings match, or null when they match none.</summary>
    public static PictureProfile? Of(EditorSettings settings) => All.FirstOrDefault(profile => profile.Matches(settings));

    /// <summary>Whether the settings are this profile's.</summary>
    public bool Matches(EditorSettings settings) =>
        settings.RenderScale == RenderScale
        && settings.SunShadows == SunShadows
        && settings.ContactShadows == ContactShadows
        && settings.AmbientOcclusion == AmbientOcclusion
        && settings.AntiAliasing == AntiAliasing;

    /// <summary>Makes the settings this profile's.</summary>
    public void Apply(EditorSettings settings)
    {
        settings.RenderScale = RenderScale;
        settings.SunShadows = SunShadows;
        settings.ContactShadows = ContactShadows;
        settings.AmbientOcclusion = AmbientOcclusion;
        settings.AntiAliasing = AntiAliasing;
    }
}
