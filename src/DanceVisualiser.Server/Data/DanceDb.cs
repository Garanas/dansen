using DanceVisualiser.Choreography.Api;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Data;

/// <summary>Lessons and tips: what changes from week to week, kept in SQLite (Data:Path/dansen.db).
/// Figures and routines are files in content/, under source control.</summary>
public sealed class DanceDb(DbContextOptions<DanceDb> options) : DbContext(options)
{
    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Lesson> Lessons => Set<Lesson>();

    public DbSet<Tip> Tips => Set<Tip>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Course>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(Limits.Name);
            e.Property(c => c.Dance).HasMaxLength(Limits.Id);
            e.Property(c => c.School).HasMaxLength(Limits.Name);
            e.Property(c => c.Description).HasMaxLength(Limits.Text);
            e.HasMany(c => c.Lessons).WithOne(l => l.Course).HasForeignKey(l => l.CourseId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Lesson>(e =>
        {
            e.Property(l => l.Title).HasMaxLength(Limits.Name);
            e.Property(l => l.Notes).HasMaxLength(Limits.Text);
            e.HasIndex(l => new { l.CourseId, l.Number });
            e.HasMany(l => l.Tips).WithOne(t => t.Lesson).HasForeignKey(t => t.LessonId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Tip>(e =>
        {
            e.Property(t => t.Figure).HasMaxLength(Limits.Id);
            e.Property(t => t.Role).HasMaxLength(16);
            e.Property(t => t.Category).HasMaxLength(Limits.Category);
            e.Property(t => t.Text).HasMaxLength(Limits.Tip);
        });
    }
}

public static class Limits
{
    public const int Id = 64;
    public const int Name = 120;
    public const int Category = 40;
    public const int Tip = 400;
    public const int Text = 2000;
}

public sealed class Course
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>A dance from content/dances.yaml.</summary>
    public required string Dance { get; set; }
    public string School { get; set; } = "";
    public string Description { get; set; } = "";
    public List<Lesson> Lessons { get; set; } = [];

    public CourseDto ToDto() => new(Id, Name, Dance, School, Description,
        Lessons.OrderBy(l => l.Number).Select(l => l.ToDto()).ToList());
}

public sealed class Lesson
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int Number { get; set; }
    public DateOnly? Date { get; set; }
    public required string Title { get; set; }
    public string Notes { get; set; } = "";
    /// <summary>Figure ids of the course's dance, in the order of the lesson (stored as JSON).</summary>
    public List<string> Figures { get; set; } = [];
    public List<Tip> Tips { get; set; } = [];

    public LessonDto ToDto() => new(Id, CourseId, Number, Date, Title, Notes, Figures,
        Tips.OrderBy(t => t.Id).Select(t => t.ToDto()).ToList());
}

public sealed class Tip
{
    public int Id { get; set; }
    public int LessonId { get; set; }
    public Lesson? Lesson { get; set; }
    /// <summary>The figure the tip is about (an id of the course's dance), or none for the whole lesson.</summary>
    public string? Figure { get; set; }
    public int? Count { get; set; }
    /// <summary>beide, leider or volger (<see cref="TipRoles"/>).</summary>
    public required string Role { get; set; }
    public string Category { get; set; } = "";
    public required string Text { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public TipDto ToDto() => new(Id, LessonId, Figure, Count, Role, Category, Text);
}
