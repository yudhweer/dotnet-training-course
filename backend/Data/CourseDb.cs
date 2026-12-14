using System.Text.Json;
using CoursePlatform.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoursePlatform.Data;

public class CourseDb(DbContextOptions<CourseDb> options) : DbContext(options)
{
    public DbSet<CourseInfo> CourseInfo => Set<CourseInfo>();
    public DbSet<Level> Levels => Set<Level>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<FinishPage> FinishPages => Set<FinishPage>();
    public DbSet<User> Users => Set<User>();
    public DbSet<LessonProgress> LessonProgress => Set<LessonProgress>();
    public DbSet<QuizResult> QuizResults => Set<QuizResult>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<CourseInfo>().HasKey(c => c.Slug);
        b.Entity<Level>().HasKey(l => new { l.CourseSlug, l.Id });

        b.Entity<Module>(m =>
        {
            m.HasIndex(x => x.Slug).IsUnique();
            m.HasIndex(x => new { x.CourseSlug, x.Number }).IsUnique();
            m.Ignore(x => x.FileName);
            m.Ignore(x => x.IsWritten);
            m.HasMany(x => x.Topics).WithOne(t => t.Module).HasForeignKey(t => t.ModuleId).OnDelete(DeleteBehavior.Cascade);
            JsonColumn(m.Property(x => x.Practice));
            JsonColumn(m.Property(x => x.SelfCheck));
            JsonColumn(m.Property(x => x.Quiz));
        });

        b.Entity<Topic>(t =>
        {
            t.HasIndex(x => new { x.ModuleId, x.Slug }).IsUnique();
            JsonColumn(t.Property(x => x.Content));
        });

        b.Entity<FinishPage>().HasKey(f => f.Slug);

        b.Entity<User>(u =>
        {
            u.HasIndex(x => x.Email).IsUnique();
            u.HasMany(x => x.Progress).WithOne().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            u.HasMany(x => x.QuizResults).WithOne().HasForeignKey(q => q.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<LessonProgress>().HasKey(p => new { p.UserId, p.LessonId });
        b.Entity<QuizResult>().HasKey(q => new { q.UserId, q.ModuleSlug });
    }

    /// <summary>Stores a value as JSON text in one column. Used for the nested parts of a lesson.</summary>
    private static void JsonColumn<T>(PropertyBuilder<T> property)
    {
        property.HasConversion(
            value => JsonSerializer.Serialize(value, ContentJson.Web),
            text => JsonSerializer.Deserialize<T>(text, ContentJson.Web)!,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, ContentJson.Web) == JsonSerializer.Serialize(b, ContentJson.Web),
                v => JsonSerializer.Serialize(v, ContentJson.Web).GetHashCode(),
                v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, ContentJson.Web), ContentJson.Web)!));
    }
}
