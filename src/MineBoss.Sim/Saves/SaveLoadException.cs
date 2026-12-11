namespace MineBoss.Sim;

/// <summary>
/// A save that can't be loaded: corrupt, from another version or made with other content (ARC-07).
/// The message is written for the player and says why; nothing of the save is applied when this is thrown.
/// </summary>
public sealed class SaveLoadException : Exception
{
    public SaveLoadException(string message)
        : base(message)
    {
    }

    public SaveLoadException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
