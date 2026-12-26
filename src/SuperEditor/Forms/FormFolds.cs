using System.Text.RegularExpressions;
using SuperEditor.Remembering;

namespace SuperEditor.Forms;

/// <summary>What a person folded away in the forms, kept between runs. It's no part of any project.</summary>
public sealed class FoldedParts
{
    /// <summary>One line for each part, with the project and the schema it's of in front.</summary>
    public List<string> Parts { get; set; } = [];
}

/// <summary>Which groups, lists and objects of the forms are folded. A part is folded in every record of its catalog, not in one.</summary>
/// <param name="kept">What was folded before. Without it everything starts open, and nothing is kept.</param>
/// <param name="project">The project the forms are of, as two can have a catalog of the same name.</param>
public sealed partial class FormFolds(Remembered<FoldedParts>? kept = null, string project = "")
{
    private readonly Remembered<FoldedParts> _kept = kept ?? new Remembered<FoldedParts>();

    /// <param name="scope">What kind of thing the form is of, such as a catalog's schema.</param>
    /// <param name="part">The path of the field, or a group's name after the path of what it's in.</param>
    public bool Folded(string scope, string part) => _kept.Value.Parts.Contains(Line(scope, part));

    /// <summary>Folds a part away, or opens it again.</summary>
    public void Toggle(string scope, string part)
    {
        string line = Line(scope, part);
        _kept.Change(folded =>
        {
            if (folded.Parts.RemoveAll(known => known == line) == 0)
            {
                folded.Parts.Add(line);
            }
        });
    }

    /// <summary>A path without the places of the items in it. The items of a list are all alike, and one can move.</summary>
    internal static string Unplaced(string path) => Places().Replace(path, "[]");

    /// <summary>
    /// What's folded in one item of a list is in all of them. So it is in every record that opens under the field that
    /// names it.
    /// </summary>
    private string Line(string scope, string part) => $"{project}|{scope}|{Named().Replace(Unplaced(part), ">")}";

    [GeneratedRegex(@"\[\d+\]")]
    private static partial Regex Places();

    /// <summary>The id of a record between the field that names it and the field in it, as <see cref="ReferredForm"/> writes it.</summary>
    [GeneratedRegex(">.*>")]
    private static partial Regex Named();
}
