using Super.Ui;
using SuperEditor.Forms;
using SuperEditor.Records;

namespace SuperEditor.Checking;

/// <summary>What was found wrong with a record that no field of its form can show, such as one the schema doesn't know.</summary>
internal sealed record RecordProblems(ContentCheck Check, FieldEdits Edits, string File, FieldSchema Schema) : UiView
{
    public const string ProblemsId = "record-problems";

    protected override UiView Build()
    {
        Use(() => Check.Problems);
        var problems = Check.Of(File).Where(problem => !problem.ShowsIn(Schema)).ToList();
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            problems.Select((problem, index) =>
                FieldLook.Fixable(new Text(problem.Text).FontSize(12f).Foreground(Environment.Theme.Colors.Destructive), $"record-fix:{index}", problem.Fix, Edits)!),
        }
        .Id(ProblemsId);
    }
}
