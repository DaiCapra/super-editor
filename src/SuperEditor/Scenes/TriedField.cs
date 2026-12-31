namespace SuperEditor.Scenes;

/// <summary>A field of a component with another value than the file has, while that's dragged.</summary>
/// <param name="Key">The entity's key in the <see cref="WholeScene"/>.</param>
/// <param name="Component">The component's own name, such as <c>pointLight</c>.</param>
/// <param name="Field">The way to the field in the component, such as <c>falloff.fadeStart</c>.</param>
public sealed record TriedField(string Key, string Component, string Field, string Json);
