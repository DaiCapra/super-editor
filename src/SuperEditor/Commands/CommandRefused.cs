namespace SuperEditor.Commands;

/// <summary>
/// Thrown when a command can't do what it's asked. The message is the command's answer: a sentence that says why, and
/// what would work.
/// </summary>
public sealed class CommandRefused(string message) : Exception(message);
