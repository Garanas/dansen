using DanceVisualiser.Choreography.Api;
using Microsoft.EntityFrameworkCore;

namespace DanceVisualiser.Server.Data;

/// <summary>Lessons, tips and the people they come from, the diary and the profile: what changes from week to week, kept in SQLite
/// (Data:Path/dansen.db). Figures and routines are files in content/, under source control.</summary>
public sealed class DanceDb(DbContextOptions<DanceDb> options) : DbContext(options)
{
    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Lesson> Lessons => Set<Lesson>();

    public DbSet<Tip> Tips => Set<Tip>();

    public DbSet<Person> People => Set<Person>();

    public DbSet<Moment> Moments => Set<Moment>();

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<MusicItem> Music => Set<MusicItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Course>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(Limits.Name);
            e.Property(c => c.Dance).HasMaxLength(Limits.Id);
            e.Property(c => c.School).HasMaxLength(Limits.Name);
            e.Property(c => c.Description).HasMaxLength(Limits.Text);
            e.HasMany(c => c.Lessons).WithOne(l => l.Course).HasForeignKey(l => l.CourseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Location>().WithMany().HasForeignKey(c => c.LocationId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(c => c.Music).WithMany().UsingEntity("CourseMusic");
        });
        model.Entity<Lesson>(e =>
        {
            e.Property(l => l.Title).HasMaxLength(Limits.Name);
            e.Property(l => l.Notes).HasMaxLength(Limits.Text);
            e.HasIndex(l => new { l.CourseId, l.Number });
            // A tip stands on its own: deleting a lesson removes only its links (the join rows cascade).
            e.HasMany(l => l.Tips).WithMany(t => t.Lessons).UsingEntity("LessonTip");
        });
        model.Entity<Tip>(e =>
        {
            e.Property(t => t.Kind).HasMaxLength(16).HasDefaultValue(TipKinds.Tip);
            e.Property(t => t.Dance).HasMaxLength(Limits.Id);
            e.Property(t => t.Figure).HasMaxLength(Limits.Id);
            e.Property(t => t.Role).HasMaxLength(16);
            e.Property(t => t.Category).HasMaxLength(Limits.Category);
            e.Property(t => t.Text).HasMaxLength(Limits.Tip);
            // Deleting a person keeps their tips, without a name.
            e.HasOne(t => t.Person).WithMany().HasForeignKey(t => t.PersonId).OnDelete(DeleteBehavior.SetNull);
        });
        model.Entity<Person>(e =>
        {
            e.ToTable("People");
            e.Property(p => p.Name).HasMaxLength(Limits.Name);
            e.Property(p => p.Role).HasMaxLength(Limits.Category);
        });
        model.Entity<Moment>(e =>
        {
            e.Property(m => m.Slug).HasMaxLength(Limits.Slug);
            e.HasIndex(m => m.Slug).IsUnique();
            e.HasIndex(m => m.Date);
            e.Property(m => m.Kind).HasMaxLength(16);
            e.Property(m => m.Place).HasMaxLength(Limits.Name);
            e.Property(m => m.Title).HasMaxLength(Limits.Name);
            e.Property(m => m.Text).HasMaxLength(Limits.Story);
            e.Property(m => m.Dance).HasMaxLength(Limits.Id);
            e.Property(m => m.Photo).HasMaxLength(Limits.Id);
            e.HasOne<Location>().WithMany().HasForeignKey(m => m.LocationId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(m => m.Music).WithMany().UsingEntity("MomentMusic");
            e.HasMany(m => m.Tips).WithMany(t => t.Moments).UsingEntity("MomentTip");
        });
        model.Entity<Location>(e =>
        {
            e.Property(l => l.Name).HasMaxLength(Limits.Name);
            e.Property(l => l.City).HasMaxLength(Limits.Name);
        });
        // Deleting music removes its links to moments and courses (the join rows cascade), nothing else.
        model.Entity<MusicItem>(e =>
        {
            e.ToTable("Music");
            e.Property(m => m.Url).HasMaxLength(MusicLink.MaxLength);
            e.HasIndex(m => m.Url).IsUnique();
            e.Property(m => m.Provider).HasMaxLength(16);
            e.Property(m => m.Kind).HasMaxLength(16);
            e.Property(m => m.Title).HasMaxLength(Limits.Name);
            e.Property(m => m.Artist).HasMaxLength(Limits.Name);
            e.Property(m => m.Dance).HasMaxLength(Limits.Id);
            e.Property(m => m.Note).HasMaxLength(Limits.Tip);
            e.Property(m => m.Thumbnail).HasMaxLength(Limits.Id);
        });
        model.Entity<Profile>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(Limits.Name);
            e.Property(p => p.Headline).HasMaxLength(Limits.Name);
            e.Property(p => p.Intro).HasMaxLength(Limits.Text);
            e.Property(p => p.Photo).HasMaxLength(Limits.Id);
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
    /// <summary>The text of a diary moment: a short story, a few paragraphs.</summary>
    public const int Story = 8000;
    public const int Slug = 90;
    public const int Fact = 60;
    public const int Facts = 5;
    public const int Figures = 30;
    /// <summary>Labels on one piece of music, and the length of each.</summary>
    public const int Tags = 8;
    public const int Tag = 30;
    /// <summary>Pieces of music linked to one moment or course.</summary>
    public const int MusicLinks = 20;
    /// <summary>Tips linked to one lesson or moment, and lessons or moments linked to one tip.</summary>
    public const int TipLinks = 50;
}

public sealed class Course
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>A dance from content/dances.yaml.</summary>
    public required string Dance { get; set; }
    public string School { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Where the course is taught, or none.</summary>
    public int? LocationId { get; set; }
    public List<Lesson> Lessons { get; set; } = [];
    /// <summary>Music played in the lessons (a join table, CourseMusic).</summary>
    public List<MusicItem> Music { get; set; } = [];

    public CourseDto ToDto() => new(Id, Name, Dance, School, Description,
        Lessons.OrderBy(l => l.Number).Select(l => l.ToDto()).ToList(), LocationId, Music.Select(m => m.Id).Order().ToList());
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
    /// <summary>The tips of this lesson (a join table, LessonTip).</summary>
    public List<Tip> Tips { get; set; } = [];
    /// <summary>A concept: only the administrator sees it (<see cref="Visibility"/>).</summary>
    public bool Draft { get; set; }

    public LessonDto ToDto() => new(Id, CourseId, Number, Date, Title, Notes, Figures,
        Tips.OrderBy(t => t.Id).Select(t => t.ToDto()).ToList(), Draft);
}

/// <summary>A tip or a quote (<see cref="TipKinds"/>), on its own; lessons and moments link to it.</summary>
public sealed class Tip
{
    public int Id { get; set; }
    public string Kind { get; set; } = TipKinds.Tip;
    public required string Text { get; set; }
    /// <summary>Who it comes from, or nobody in particular.</summary>
    public int? PersonId { get; set; }
    public Person? Person { get; set; }
    /// <summary>The dance it is about (content/dances.yaml), or none for any dance.</summary>
    public string? Dance { get; set; }
    /// <summary>The figure it is about (an id of <see cref="Dance"/>), or none.</summary>
    public string? Figure { get; set; }
    public int? Count { get; set; }
    /// <summary>beide, leider or volger (<see cref="TipRoles"/>).</summary>
    public required string Role { get; set; }
    public string Category { get; set; } = "";
    /// <summary>Shown on the home page as the tip that stuck.</summary>
    public bool Featured { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<Lesson> Lessons { get; set; } = [];
    public List<Moment> Moments { get; set; } = [];

    /// <summary>The tip itself; with <paramref name="links"/> also the ids of its lessons and moments (load them first),
    /// concepts left out unless <paramref name="drafts"/>.</summary>
    public TipDto ToDto(bool links = false, bool drafts = false) => new(Id, Kind, Text, Person?.ToDto(), Dance, Figure, Count, Role, Category, Featured,
        links ? Lessons.Where(l => drafts || !l.Draft).Select(l => l.Id).Order().ToList() : null,
        links ? Moments.Where(m => drafts || !m.Draft).Select(m => m.Id).Order().ToList() : null);
}

/// <summary>Someone a tip comes from. Their name and role are shown with their tips.</summary>
public sealed class Person
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>docent, danspartner, DJ…: free text.</summary>
    public string Role { get; set; } = "";

    public PersonDto ToDto() => new(Id, Name, Role);
}

/// <summary>A diary moment (<see cref="MomentKinds"/>): an evening out, a workshop, practice at home.</summary>
public sealed class Moment
{
    public int Id { get; set; }
    /// <summary>The address, dagboek/{slug}: the date and the first title, fixed so links keep working.</summary>
    public required string Slug { get; set; }
    public DateOnly Date { get; set; }
    public required string Kind { get; set; }
    public string Place { get; set; } = "";
    public required string Title { get; set; }
    /// <summary>Paragraphs separated by an empty line.</summary>
    public string Text { get; set; } = "";
    /// <summary>The dance the figures belong to, or none.</summary>
    public string? Dance { get; set; }
    public List<string> Figures { get; set; } = [];
    /// <summary>A photo in the data folder (<see cref="PhotoStore"/>), or none.</summary>
    public string? Photo { get; set; }
    /// <summary>A place on the map, or none; <see cref="Place"/> stays as free text.</summary>
    public int? LocationId { get; set; }
    /// <summary>Music of that day (a join table, MomentMusic).</summary>
    public List<MusicItem> Music { get; set; } = [];
    /// <summary>Tips of that day (a join table, MomentTip).</summary>
    public List<Tip> Tips { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>A concept: only the administrator sees it (<see cref="Visibility"/>).</summary>
    public bool Draft { get; set; }

    public MomentDto ToDto() => new(Id, Slug, Date, Kind, Place, Title, Text, Dance, Figures, Photo, LocationId, Music.Select(m => m.Id).Order().ToList(),
        Tips.OrderBy(t => t.Id).Select(t => t.ToDto()).ToList(), Draft);
}

/// <summary>A place where I dance, shown on the map (Leaflet, OpenStreetMap).</summary>
public sealed class Location
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string City { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public LocationDto ToDto() => new(Id, Name, City, Latitude, Longitude);
}

/// <summary>A song, album or playlist to dance to, by its link (<see cref="MusicLink"/>).</summary>
public sealed class MusicItem
{
    public int Id { get; set; }
    /// <summary>The link as <see cref="MusicLink.Url"/> writes it: without tracking parameters, so one song is one row.</summary>
    public required string Url { get; set; }
    public required string Provider { get; set; }
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public string Artist { get; set; } = "";
    /// <summary>A dance from content/dances.yaml, or none for any dance.</summary>
    public string? Dance { get; set; }
    /// <summary>My own labels, lower case (stored as JSON).</summary>
    public List<string> Tags { get; set; } = [];
    public string Note { get; set; } = "";
    /// <summary>The cover or video still, copied into the photos (<see cref="PhotoStore"/>), or none.</summary>
    public string? Thumbnail { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public MusicDto ToDto() => new(Id, Url, Provider, Kind, Title, Artist, Dance, Tags, Note, Thumbnail);
}

/// <summary>Who the site is about: one row at most.</summary>
public sealed class Profile
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Intro { get; set; } = "";
    public List<string> Facts { get; set; } = [];
    public string? Photo { get; set; }

    public ProfileDto ToDto() => new(Name, Headline, Intro, Facts, Photo);
}

/// <summary>Who sees concepts (a lesson or moment marked <c>Draft</c>): the administrator, everywhere; a visitor,
/// a search engine or a feed reader never, not in a list, a feed, the sitemap or at its own address.</summary>
public static class Visibility
{
    public static bool SeesDrafts(this HttpContext context) => context.User.IsInRole(DanceVisualiser.Server.Api.AuthEndpoints.AdminRole);
}
