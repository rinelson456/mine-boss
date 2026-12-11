namespace MineBoss.Sim;

/// <summary>Content failed validation. Lists every problem found, each as "file: path: message".</summary>
public sealed class ContentLoadException : Exception
{
    public ContentLoadException(IReadOnlyList<string> errors)
        : base($"Content failed to load ({errors.Count} error{(errors.Count == 1 ? "" : "s")}):\n" + string.Join("\n", errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}
