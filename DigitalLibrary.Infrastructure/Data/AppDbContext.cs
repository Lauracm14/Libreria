using DigitalLibrary.Domain.Entities;
using DigitalLibrary.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DigitalLibrary.Infrastructure.Data;

public class AppDbContext : IdentityDbContext<AppUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Book> Books => Set<Book>();
    public DbSet<UserBook> UserBooks => Set<UserBook>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // --- Book ---
        b.Entity<Book>(e =>
        {
            e.Property(p => p.Title).HasMaxLength(256).IsRequired();
            e.Property(p => p.Author).HasMaxLength(256).IsRequired();
        });

        // --- UserBook (PK compuesta + FKs) ---
        b.Entity<UserBook>(e =>
        {
            e.HasKey(k => new { k.UserId, k.BookId });

            e.HasOne<AppUser>()                // FK a AspNetUsers
             .WithMany()
             .HasForeignKey(ub => ub.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne<Book>()                   // FK a Books
             .WithMany()
             .HasForeignKey(ub => ub.BookId)
             .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
