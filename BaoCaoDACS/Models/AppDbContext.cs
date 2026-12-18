using BAO_CAO.Models;
using BaoCaoDACS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking; // Thêm using này
using System.Text.Json; // Thêm using này

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Participant>()
        .HasIndex(p => new { p.UserId, p.TournamentID })
        .IsUnique();

        modelBuilder.Entity<TournamentRanking>()
            .HasIndex(r => new { r.UserId, r.TournamentId })
            .IsUnique();

        modelBuilder.Entity<MatchParticipant>()
            .HasIndex(p => new { p.MatchId, p.ParticipantId })
            .IsUnique();

        modelBuilder.Entity<MatchParticipant>()
            .HasIndex(p => new { p.MatchId, p.Slot })
            .IsUnique();

        modelBuilder.Entity<MatchParticipant>()
            .HasOne(p => p.Match)
            .WithMany(m => m.Participants)
            .HasForeignKey(p => p.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MatchParticipant>()
            .HasOne(p => p.Participant)
            .WithMany(p => p.MatchParticipations)
            .HasForeignKey(p => p.ParticipantId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Match>()
            .HasIndex(match => match.BracketId);

        modelBuilder.Entity<Match>()
            .HasIndex(match => match.BlueSourceMatchId);

        modelBuilder.Entity<Match>()
            .HasIndex(match => match.RedSourceMatchId);

        modelBuilder.Entity<Participant>()
        .HasOne(p => p.Tournament)
        .WithMany(t => t.participant)
        .HasForeignKey(p => p.TournamentID)
        .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Tournament>()
       .HasOne(t => t.LoaiHinhThiDau)
       .WithMany(l => l.tournament)
       .HasForeignKey(t => t.LoaiHinhThiDauId)
       .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<News>(entity =>
        {
            entity.Property(news => news.Title).IsRequired().HasMaxLength(200);
            entity.Property(news => news.Summary).HasMaxLength(500);
            entity.Property(news => news.Content).IsRequired();
            entity.Property(news => news.ImageUrl).HasMaxLength(500);
        });

        // Cấu hình ValueConverter cho ImageUrls
        modelBuilder.Entity<Tournament>()
            .Property(t => t.ImageUrls)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null), // Chuyển List<string> thành chuỗi JSON
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions)null), // Chuyển chuỗi JSON thành List<string>
                new ValueComparer<List<string>>( // So sánh List<string>
                    (c1, c2) => c1.SequenceEqual(c2),
                    c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                    c => c.ToList()));

 
    }
    public DbSet<Tournament> Tournaments { get; set; }
    public DbSet<Participant> Participants { get; set; }
    public DbSet<Match> match { get; set; }
    public DbSet<MatchParticipant> MatchParticipants { get; set; }
    public DbSet<Socre> socre { get; set; }
    public DbSet<LoaiHinhThiDau> loaiHinhThiDau { get; set; }
    public DbSet<TournamentRanking> TournamentRankings { get; set; }
    public DbSet<News> News { get; set; }


}
