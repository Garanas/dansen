namespace DanceVisualiser.Viewer.Components;

/// <summary>What went wrong, for <see cref="Problem"/>: its drawing, its role and whether it offers to try again.</summary>
public enum ProblemKind
{
    /// <summary>The page, or the figure, lesson or style on it, does not exist (any more).</summary>
    NotFound,

    /// <summary>The browser has no connection.</summary>
    Offline,

    /// <summary>The site did not answer, or answered with an error.</summary>
    Failed,
}
