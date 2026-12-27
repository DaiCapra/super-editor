namespace SuperEditor.Commands;

/// <summary>Builds the project's game when it needs it and has it look at its own content, without a window.</summary>
public interface IGameRuns
{
    /// <summary>Finds the mistakes in the content. The answer is what was found, or that it has begun where a window shows what comes of it.</summary>
    /// <param name="forSchemas">Whether it's run for the schema the game writes for each of its catalogs, which is what the answer is about then.</param>
    CommandResult Check(bool forSchemas = false);

    /// <summary>Has Windows ask whether Defender may leave out the folders the game's build uses, or look at them again.</summary>
    CommandResult LeaveOutOfDefender(bool leaveOut);
}
