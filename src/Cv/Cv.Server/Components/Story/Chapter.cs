using Microsoft.AspNetCore.Components;

namespace Cv.Server.Components.Story;

/// <summary>A chapter of a <see cref="StoryFrame"/>.</summary>
/// <param name="Id">Its anchor: lower case, with hyphens, and no id the tool's form uses.</param>
public sealed record Chapter(string Id, string Title, RenderFragment Body);

/// <summary>A part of an example in an <see cref="Anatomy"/>.</summary>
/// <param name="Key">Lower case; a script can find the text of the part by it (<c>[data-part="key"]</c>).</param>
/// <param name="Text">The part as it stands in the example; spaces and line ends count.</param>
/// <param name="Explanation">A sentence or two.</param>
/// <param name="Glue">What follows the part and belongs to nobody, such as a hyphen or a dot.</param>
public sealed record Part(string Key, string Name, string Text, string Explanation, string Glue = "");

/// <summary>Something worth watching or reading after a <see cref="StoryFrame"/>, by someone else.</summary>
/// <param name="Kind">What it is, in Dutch: "Video", "Artikel", "Boek".</param>
/// <param name="By">The maker: a person, a channel or a site.</param>
/// <param name="Note">One sentence in Dutch: why it is worth it, and its language when that is not Dutch.</param>
public sealed record Source(string Kind, string Title, string By, string Url, string Note);
