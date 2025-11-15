using Microsoft.EntityFrameworkCore;
using backend.db.Models.Player;
using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Transfer;

namespace backend.db
{
    /// <summary>
    /// Database context for the application
    /// </summary>
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<PlayerModel> Players { get; set; }
        public DbSet<ClubModel> Clubs { get; set; }
        public DbSet<LeagueModel> Leagues { get; set; }
        public DbSet<TransferModel> Transfers { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure ClubModel
            modelBuilder.Entity<ClubModel>(entity =>
            {
                entity.HasKey(c => c.clubID);
                entity.Property(c => c.clubID).ValueGeneratedNever();
            });

            // Configure LeagueModel
            modelBuilder.Entity<LeagueModel>(entity =>
            {
                entity.HasKey(l => l.leagueID);
            });

            // Configure TransferModel
            modelBuilder.Entity<TransferModel>(entity =>
            {
                // Since TransferModel doesn't have an ID, we'll create a composite key
                // or add a shadow property for the primary key
                entity.Property<int>("Id");
                entity.HasKey("Id");
            });

            // Configure PlayerModel relationships
            modelBuilder.Entity<PlayerModel>(entity =>
            {
                entity.HasKey(p => p.Id);

                // One-to-one relationship with Club
                entity.HasOne(p => p.Club)
                    .WithMany()
                    .HasForeignKey("ClubId")
                    .IsRequired(false);

                // One-to-one relationship with League
                entity.HasOne(p => p.League)
                    .WithMany()
                    .HasForeignKey("LeagueId")
                    .IsRequired(false);

                // One-to-many relationship with Transfers
                entity.HasMany(p => p.Transfers)
                    .WithOne()
                    .HasForeignKey("PlayerId")
                    .IsRequired(false);

                // One-to-one relationship with LatestTransfer
                entity.HasOne(p => p.LatestTransfer)
                    .WithOne()
                    .HasForeignKey<PlayerModel>("LatestTransferId")
                    .IsRequired(false);
            });
        }
    }
}
