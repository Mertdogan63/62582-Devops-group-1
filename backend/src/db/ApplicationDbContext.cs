using Microsoft.EntityFrameworkCore;
using backend.db.Models.Player;
using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Transfer;
using backend.db.Models.Footdle;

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
        public DbSet<PlayerRumourModel> PlayerRumours { get; set; }
        public DbSet<PlayerNewsModel> PlayerNews { get; set; }
        public DbSet<MarketValueHistoryModel> MarketValueHistory { get; set; }
        public DbSet<PlayerCompetitionParticipation> PlayerCompetitions { get; set; }
        public DbSet<DailyPlayerSelection> DailyPlayerSelections { get; set; }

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
                    .HasForeignKey(p => p.ClubId)
                    .IsRequired(false);

                // One-to-one relationship with League
                entity.HasOne(p => p.League)
                    .WithMany()
                    .HasForeignKey(p => p.LeagueId)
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

                // One-to-many relationship with Rumours
                entity.HasMany(p => p.Rumours)
                    .WithOne()
                    .HasForeignKey(r => r.PlayerId)
                    .IsRequired(true);

                // One-to-many relationship with RelatedNews
                entity.HasMany(p => p.RelatedNews)
                    .WithOne()
                    .HasForeignKey(n => n.PlayerId)
                    .IsRequired(true);

                // One-to-many relationship with MarketValueHistory
                entity.HasMany(p => p.MarketValueHistory)
                    .WithOne()
                    .HasForeignKey(m => m.PlayerId)
                    .IsRequired(true);

                // One-to-many relationship with Competitions
                entity.HasMany(p => p.Competitions)
                    .WithOne()
                    .HasForeignKey(c => c.PlayerId)
                    .IsRequired(true);
            });

            modelBuilder.Entity<PlayerCompetitionParticipation>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.Property(c => c.Id).ValueGeneratedOnAdd();
            });

            // Configure DailyPlayerSelection
            modelBuilder.Entity<DailyPlayerSelection>(entity =>
            {
                entity.HasKey(d => d.Period);
            });
        }
    }
}
