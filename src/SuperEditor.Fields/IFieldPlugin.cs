namespace SuperEditor.Fields;

/// <summary>
/// Gives the editor its field editors. A project's plugin is an assembly with a public class that implements this and
/// takes nothing to make. The project's <c>launcher.json</c> names what builds it as <c>fieldEditorProject</c>.
/// </summary>
public interface IFieldPlugin
{
    /// <summary>The field editors, asked in this order and before the editor's own.</summary>
    IReadOnlyList<IFieldEditor> Editors { get; }
}
