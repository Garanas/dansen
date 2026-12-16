using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Yaml;

/// <summary>Loads and checks content/: dances.yaml, routines.yaml and figures/&lt;dance&gt;/&lt;id&gt;.yaml.</summary>
public static class ContentLoader
{
    /// <summary>Reads every file and checks the whole: any problem throws, with every message at once.</summary>
    public static Catalog Load(string directory)
    {
        (Catalog? catalog, IReadOnlyList<string> errors) = TryLoad(directory);
        if (errors.Count > 0 || catalog is null)
        {
            throw new ContentException($"content/ has {errors.Count} problem(s):\n- " + string.Join("\n- ", errors));
        }

        return catalog;
    }

    /// <summary>Addresses the site already uses, so a dance at /{slug} cannot take them: the Viewer's pages
    /// (Pages/*.razor), the server's API and the static folders.</summary>
    public static readonly IReadOnlySet<string> ReservedSlugs = new HashSet<string>(StringComparer.Ordinal)
    {
        "stijlen", "dagboek", "pasjes", "lessen", "oefenen", "plekken", "muziek", "tips", "uitleg", "editor", "beheer",
        "api", "healthz", "css", "js", "lib", "fonts", "img", "_framework", "_content",
    };

    private static bool IsSlug(string slug) =>
        slug.Length is > 0 and <= 40 && slug.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-') && slug[0] != '-' && slug[^1] != '-';

    public static (Catalog? Catalog, IReadOnlyList<string> Errors) TryLoad(string directory)
    {
        List<string> errors = [];
        if (!Directory.Exists(directory))
        {
            return (null, [$"Folder not found: {directory}"]);
        }

        IReadOnlyList<DanceStyle> dances = Read(Path.Combine(directory, "dances.yaml"), ContentYaml.ParseDances, errors) ?? [];
        IReadOnlyList<Routine> routines = File.Exists(Path.Combine(directory, "routines.yaml"))
            ? Read(Path.Combine(directory, "routines.yaml"), ContentYaml.ParseRoutines, errors) ?? []
            : [];

        foreach (IGrouping<string, DanceStyle> duplicate in dances.GroupBy(d => d.Id).Where(g => g.Count() > 1))
        {
            errors.Add($"dances.yaml: '{duplicate.Key}' staat er {duplicate.Count()} keer in.");
        }

        foreach (DanceStyle dance in dances)
        {
            if (!IsSlug(dance.Slug))
            {
                errors.Add($"dances.yaml, '{dance.Id}': slug '{dance.Slug}' mag alleen kleine letters, cijfers en streepjes hebben.");
            }
            else if (ReservedSlugs.Contains(dance.Slug))
            {
                errors.Add($"dances.yaml, '{dance.Id}': slug '{dance.Slug}' is al een pagina van de site; kies een andere.");
            }
        }

        foreach (IGrouping<string, DanceStyle> duplicate in dances.GroupBy(d => d.Slug).Where(g => g.Count() > 1))
        {
            errors.Add($"dances.yaml: slug '{duplicate.Key}' hoort bij {string.Join(" en ", duplicate.Select(d => d.Id))}; elke dans heeft een eigen slug.");
        }

        List<Figure> figures = [];
        string figureRoot = Path.Combine(directory, "figures");
        if (Directory.Exists(figureRoot))
        {
            foreach (string file in Directory.EnumerateFiles(figureRoot, "*.yaml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                string relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
                Figure? figure = Read(file, ContentYaml.ParseFigure, errors, relative);
                if (figure is null)
                {
                    continue;
                }

                string expected = $"figures/{figure.Dance}/{figure.Id}.yaml";
                if (relative != expected)
                {
                    errors.Add($"{relative}: hoort op {expected} te staan (dans '{figure.Dance}', id '{figure.Id}').");
                }

                figures.Add(figure);
            }
        }

        foreach (IGrouping<string, Figure> duplicate in figures.GroupBy(f => f.Key).Where(g => g.Count() > 1))
        {
            errors.Add($"Pasje '{duplicate.Key}' staat er {duplicate.Count()} keer in.");
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        Catalog catalog = new(dances, figures, routines);
        foreach (Figure figure in figures)
        {
            errors.AddRange(FigureValidator.Validate(figure, catalog).Select(e => $"figures/{figure.Dance}/{figure.Id}.yaml: {e}"));
        }

        foreach (Routine routine in routines)
        {
            if (catalog.FindDance(routine.Dance) is null)
            {
                errors.Add($"routines.yaml, '{routine.Id}': onbekende dans '{routine.Dance}'.");
            }

            if (routine.Items.Count == 0)
            {
                errors.Add($"routines.yaml, '{routine.Id}': geen pasjes.");
            }

            foreach (RoutineItem item in routine.Items)
            {
                if (catalog.FindFigure(routine.Dance, item.Figure) is null)
                {
                    errors.Add($"routines.yaml, '{routine.Id}': pasje '{item.Figure}' bestaat niet bij {routine.Dance}.");
                }

                if (item.Repeat is < 1 or > 16)
                {
                    errors.Add($"routines.yaml, '{routine.Id}': repeat ligt tussen 1 en 16.");
                }
            }
        }

        foreach (IGrouping<string, Routine> duplicate in routines.GroupBy(r => r.Id).Where(g => g.Count() > 1))
        {
            errors.Add($"routines.yaml: '{duplicate.Key}' staat er {duplicate.Count()} keer in.");
        }

        return errors.Count > 0 ? (null, errors) : (catalog, errors);
    }

    private static T? Read<T>(string path, Func<string, string, T> parse, List<string> errors, string? source = null) where T : class
    {
        source ??= Path.GetFileName(path);
        if (!File.Exists(path))
        {
            errors.Add($"{source}: bestand ontbreekt.");
            return null;
        }

        try
        {
            return parse(File.ReadAllText(path), source);
        }
        catch (ContentException exception)
        {
            errors.Add(exception.Message);
            return null;
        }
    }
}
