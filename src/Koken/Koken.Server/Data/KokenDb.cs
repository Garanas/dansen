using Koken.Recipes;
using Koken.Recipes.Api;
using Microsoft.EntityFrameworkCore;

namespace Koken.Server.Data;

/// <summary>The recipes. Ingredients and units have tables of their own, so a recipe can be found by what is in
/// it, scaled, and added up with others on the shopping list. That list itself never comes here: it lives on the
/// visitor's device.</summary>
public sealed class KokenDb(DbContextOptions<KokenDb> options) : DbContext(options)
{
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<RecipeStep> RecipeSteps => Set<RecipeStep>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Tool> Tools => Set<Tool>();
    public DbSet<RecipeTool> RecipeTools => Set<RecipeTool>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Recipe>(e =>
        {
            e.Property(r => r.Slug).HasMaxLength(Limits.Slug);
            e.HasIndex(r => r.Slug).IsUnique();
            e.Property(r => r.Title).HasMaxLength(Limits.Title);
            e.Property(r => r.Intro).HasMaxLength(Limits.Intro);
            e.Property(r => r.Story).HasMaxLength(Limits.Story);
            e.Property(r => r.Category).HasMaxLength(16);
            e.Property(r => r.Photo).HasMaxLength(Limits.Photo);
            e.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.RecipeId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.Steps).WithOne().HasForeignKey(s => s.RecipeId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.Tools).WithOne().HasForeignKey(t => t.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<RecipeIngredient>(e =>
        {
            e.Property(l => l.Note).HasMaxLength(Limits.Note);
            // Still in a recipe: not to be deleted (the API explains it with a 409).
            e.HasOne(l => l.Ingredient).WithMany().HasForeignKey(l => l.IngredientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(l => l.Unit).WithMany().HasForeignKey(l => l.UnitId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<RecipeStep>(e =>
        {
            e.Property(s => s.Text).HasMaxLength(Limits.StepText);
            e.Property(s => s.Photo).HasMaxLength(Limits.Photo);
        });
        model.Entity<Ingredient>(e =>
        {
            e.Property(i => i.Name).HasMaxLength(Limits.Name);
            e.HasIndex(i => i.Name).IsUnique();
            e.Property(i => i.Plural).HasMaxLength(Limits.Name);
            e.Property(i => i.Aisle).HasMaxLength(Limits.Name);
        });
        model.Entity<RecipeTool>(e =>
        {
            e.HasKey(t => new { t.RecipeId, t.ToolId });
            e.HasOne(t => t.Tool).WithMany().HasForeignKey(t => t.ToolId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Tool>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(Limits.Name);
            e.HasIndex(t => t.Name).IsUnique();
        });
        model.Entity<Unit>(e =>
        {
            e.Property(u => u.Name).HasMaxLength(Limits.Name);
            e.HasIndex(u => u.Name).IsUnique();
            e.Property(u => u.Plural).HasMaxLength(Limits.Name);
            e.Property(u => u.Kind).HasMaxLength(16);
        });
    }
}

/// <summary>A line or step of a recipe: it keeps its id when the recipe is edited.</summary>
public interface IRecipePart
{
    int Id { get; }
    int Position { get; set; }
}

public sealed class Recipe
{
    public int Id { get; set; }

    /// <summary>Its address, made from the first title and never changed: links keep working.</summary>
    public required string Slug { get; set; }

    public required string Title { get; set; }
    public string Intro { get; set; } = "";

    /// <summary>What there is to tell about it, or empty. Plain text; an empty line starts a paragraph.</summary>
    public string Story { get; set; } = "";

    /// <summary>One of <see cref="Categories.All"/>.</summary>
    public required string Category { get; set; }

    /// <summary>Lower case, a JSON list in one column.</summary>
    public List<string> Labels { get; set; } = [];

    /// <summary>How many people the amounts are for.</summary>
    public int Servings { get; set; }

    public int? Minutes { get; set; }

    /// <summary>The main photo, a file in the data folder (<see cref="Sites.Server.PhotoStore"/>), or none.</summary>
    public string? Photo { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public List<RecipeIngredient> Lines { get; set; } = [];
    public List<RecipeStep> Steps { get; set; } = [];
    public List<RecipeTool> Tools { get; set; } = [];

    /// <summary>Needs <see cref="Lines"/> with their ingredients.</summary>
    public RecipeSummaryDto ToSummary() => new(Id, Slug, Title, Intro, Category, Labels, Servings, Minutes, Photo,
        [.. Lines.OrderBy(l => l.Position).Select(l => l.Ingredient!).DistinctBy(i => i.Id).Select(i => new IngredientNameDto(i.Id, i.Name, i.Plural))]);

    /// <summary>Needs <see cref="Lines"/> with their ingredients and units, <see cref="Steps"/>, and <see cref="Tools"/> with their tool.</summary>
    public RecipeDto ToDto() => new(Id, Slug, Title, Intro, Category, Labels, Servings, Minutes, Photo,
        [.. Lines.OrderBy(l => l.Position).Select(l => new RecipeLineDto(l.Id, l.Ingredient!.ToDto(), l.Unit?.ToDto(), l.Amount, l.Note))],
        [.. Steps.OrderBy(s => s.Position).Select(s => new RecipeStepDto(s.Id, s.Text, s.Photo, s.Tip, s.Optional))],
        [.. Tools.OrderBy(t => t.Position).Select(t => t.Tool!.ToDto())],
        Story);
}

/// <summary>One line of a recipe: "800 gram aardappelen, geschild".</summary>
public sealed class RecipeIngredient : IRecipePart
{
    /// <summary>What a tick on a phone points at.</summary>
    public int Id { get; set; }

    public int RecipeId { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    /// <summary>None: pieces.</summary>
    public int? UnitId { get; set; }

    public Unit? Unit { get; set; }

    /// <summary>For <see cref="Recipe.Servings"/> people; none: to taste.</summary>
    public double? Amount { get; set; }

    public string Note { get; set; } = "";
    public int Position { get; set; }
}

public sealed class RecipeStep : IRecipePart
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public int Position { get; set; }
    public required string Text { get; set; }
    public string? Photo { get; set; }

    /// <summary>Good to know rather than something to do: it gets no number.</summary>
    public bool Tip { get; set; }

    /// <summary>Can be skipped.</summary>
    public bool Optional { get; set; }
}

/// <summary>Something a recipe needs in the kitchen. Nothing on a phone points at it, so it has no id of its own.</summary>
public sealed class RecipeTool
{
    public int RecipeId { get; set; }
    public int ToolId { get; set; }
    public Tool? Tool { get; set; }
    public int Position { get; set; }
}

public sealed class Tool
{
    public int Id { get; set; }
    public required string Name { get; set; }

    public ToolDto ToDto() => new(Id, Name);
}

public sealed class Ingredient
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Plural { get; set; }

    /// <summary>One of <see cref="Aisles.All"/>.</summary>
    public required string Aisle { get; set; }

    /// <summary>In the list of herbs, on the recipe and in Beheer.</summary>
    public bool Herb { get; set; }

    public IngredientDto ToDto() => new(Id, Name, Plural, Aisle, Herb);
}

public sealed class Unit
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Plural { get; set; }

    /// <summary>One of <see cref="UnitKinds.All"/>.</summary>
    public required string Kind { get; set; }

    /// <summary>Grams or millilitres in one; none for a count.</summary>
    public double? Factor { get; set; }

    public UnitDto ToDto() => new(Id, Name, Plural, Kind, Factor);
}
