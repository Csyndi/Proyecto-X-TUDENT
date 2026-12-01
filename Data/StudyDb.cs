using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using XTudent.Models;

namespace XTudent.Data;

public sealed class StudyDb(DbContextOptions<StudyDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Deck> Decks => Set<Deck>();
    public DbSet<Card> Cards => Set<Card>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Deck>().HasIndex(deck => deck.OwnerId);
        builder.Entity<Deck>().HasOne<IdentityUser>()
            .WithMany().HasForeignKey(deck => deck.OwnerId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Card>().Property(card => card.IntervalDays).HasDefaultValue(0);
        builder.Entity<Card>().Property(card => card.EaseFactor).HasDefaultValue(2.5);
        builder.Entity<Card>().Property(card => card.RetryPending).HasDefaultValue(false);
    }
}
