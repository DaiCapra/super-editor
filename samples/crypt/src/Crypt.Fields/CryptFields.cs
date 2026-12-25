using SuperEditor.Fields;

namespace Crypt.Fields;

/// <summary>The field editors of the crypt's own. The editor finds this class by its interface.</summary>
public sealed class CryptFields : IFieldPlugin
{
    public IReadOnlyList<IFieldEditor> Editors { get; } = [new HealthFields()];
}
