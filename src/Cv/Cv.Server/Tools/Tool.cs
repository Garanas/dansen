using Microsoft.AspNetCore.Components;

namespace Cv.Server.Tools;

/// <summary>One tool. Its page is Pages/ToolPage.razor: the form, and below it the story of how it works. The
/// browser calculates, in wwwroot/js/tools/{slug}.js; its own styles are in wwwroot/css/tools/{slug}.css.</summary>
/// <param name="Slug">Its address, /gereedschap/{slug}. Never change it: other sites link to it.</param>
/// <param name="Description">One sentence, also for search engines.</param>
/// <param name="Keywords">Other words people search for.</param>
/// <param name="Sample">What its card in the list shows.</param>
/// <param name="Form">The component with the fields and the result.</param>
/// <param name="Story">The component with the explanation.</param>
public sealed record Tool(string Slug, string Name, string Group, string Description, string Keywords, MarkupString Sample, Type Form, Type Story);
