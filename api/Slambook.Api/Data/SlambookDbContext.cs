using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Slambook.Api.Modules.Books;
using Slambook.Api.Modules.Identity;
using Slambook.Api.Modules.Responses;
using Slambook.Api.Modules.Safety;
namespace Slambook.Api.Data;
public sealed class SlambookDbContext(DbContextOptions<SlambookDbContext> options) : IdentityDbContext<Creator, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<AbuseReport> AbuseReports => Set<AbuseReport>();
    public DbSet<BlockedVisitor> BlockedVisitors => Set<BlockedVisitor>();
    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<EmailMessage>(m =>
        {
            m.Property(x => x.Payload).HasMaxLength(16000);
            m.HasIndex(x => x.NextAttemptAt);
            m.HasIndex(x => new { x.CreatorId, x.CreatedAt });
            m.HasOne<Creator>().WithMany().HasForeignKey(x => x.CreatorId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<AbuseReport>(r =>
        {
            r.Property(x => x.ReporterHash).HasMaxLength(64);
            r.Property(x => x.Reason).HasMaxLength(32);
            r.Property(x => x.Details).HasMaxLength(1000);
            r.Property(x => x.Evidence).HasMaxLength(100000);
            r.Property(x => x.Status).HasMaxLength(16).IsConcurrencyToken();
            r.Property(x => x.Action).HasMaxLength(32);
            r.Property(x => x.ReviewNote).HasMaxLength(1000);
            r.HasIndex(x => new { x.Status, x.CreatedAt });
            r.HasIndex(x => new { x.ReporterHash, x.CreatedAt });
            r.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<BlockedVisitor>(b =>
        {
            b.HasKey(x => new { x.BookId, x.VisitorHash });
            b.Property(x => x.VisitorHash).HasMaxLength(64);
            b.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Creator>().Property(c => c.DisplayName).HasMaxLength(60);
        model.Entity<Book>(b =>
        {
            b.Property(x => x.Title).HasMaxLength(120);
            b.Property(x => x.Theme).HasMaxLength(16).HasDefaultValue("pink");
            b.Property(x => x.CreatorDisplayName).HasMaxLength(60);
            b.Property(x => x.Status).HasMaxLength(16);
            b.Property(x => x.Slug).HasMaxLength(32);
            b.Property(x => x.Version).IsConcurrencyToken();
            b.HasIndex(x => x.Slug).IsUnique();
            b.HasIndex(x => new { x.OwnerId, x.CreatedAt });
            b.HasOne<Creator>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
            b.ToTable(t => { t.HasCheckConstraint("CK_Books_Theme", "\"Theme\" IN ('pink', 'lavender', 'lime')"); t.HasCheckConstraint("CK_Books_Status", "\"Status\" IN ('draft', 'published', 'closed')"); t.HasCheckConstraint("CK_Books_Version", "\"Version\" > 0"); });
        });
        model.Entity<Question>(q =>
        {
            q.Property(x => x.Text).HasMaxLength(250);
            q.HasIndex(x => new { x.BookId, x.Order }).IsUnique();
        });
        model.Entity<Submission>(s =>
        {
            s.Property(x => x.DisplayName).HasMaxLength(60);
            s.Property(x => x.RequestHash).HasMaxLength(64);
            s.Property(x => x.VisitorHash).HasMaxLength(64);
            s.HasIndex(x => new { x.BookId, x.VisitorHash, x.CreatedAt });
            s.HasIndex(x => new { x.BookId, x.IdempotencyKey }).IsUnique();
            s.HasIndex(x => new { x.BookId, x.CreatedAt });
            s.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
            s.HasMany(x => x.Answers).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Answer>(a =>
        {
            a.HasKey(x => new { x.SubmissionId, x.QuestionId });
            a.Property(x => x.Value).HasMaxLength(1000);
            a.HasOne<Question>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
