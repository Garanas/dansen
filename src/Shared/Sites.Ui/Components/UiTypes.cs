namespace Sites.Ui.Components;

/// <summary>A step in the breadcrumbs; without an address it is the page itself.</summary>
public sealed record Crumb(string Title, string? Href = null);

/// <summary>A link to the page before or after this one.</summary>
public sealed record PagerLink(string Hint, string Title, string Href);

/// <summary>One of a few choices (<see cref="Choices{TValue}"/>, <see cref="Segmented{TValue}"/>).</summary>
public sealed record Choice<TValue>(TValue Value, string Text);

public sealed record TabItem(string Title, string Href, string? Count = null);

/// <summary>A chapter in the table of contents; Id is the chapter's anchor.</summary>
public sealed record TocItem(string Id, string Title);

public sealed record GalleryPhoto(string Src, string Alt, string? Caption = null, string? Small = null);

public enum NoticeKind { Info, Ok, Warning, Danger }

public enum ProblemKind { NotFound, Offline, Failed }
