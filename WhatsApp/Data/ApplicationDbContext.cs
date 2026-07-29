using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WhatsApp.Models;

namespace WhatsApp.Data
{
    public class ApplicationDbContext : IdentityDbContext<AppUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<ChatRoom> ChatRooms { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<PrivateChat> PrivateChats { get; set; }
        public DbSet<PrivateMessage> PrivateMessages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Group Chat configurations
            modelBuilder.Entity<Message>()
                .HasIndex(m => m.ChatRoomId);

            modelBuilder.Entity<Message>()
                .HasIndex(m => m.Timestamp);

            modelBuilder.Entity<Message>()
                .Property(m => m.FileName)
                .HasMaxLength(255);

            modelBuilder.Entity<Message>()
                .Property(m => m.FilePath)
                .HasMaxLength(500);

            modelBuilder.Entity<Message>()
                .Property(m => m.FileType)
                .HasMaxLength(100);

            // Private Chat configurations
            modelBuilder.Entity<PrivateChat>()
                .HasOne(pc => pc.User1)
                .WithMany(u => u.PrivateChats1)
                .HasForeignKey(pc => pc.User1Id)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PrivateChat>()
                .HasOne(pc => pc.User2)
                .WithMany(u => u.PrivateChats2)
                .HasForeignKey(pc => pc.User2Id)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PrivateChat>()
                .HasIndex(pc => new { pc.User1Id, pc.User2Id })
                .IsUnique();

            modelBuilder.Entity<PrivateMessage>()
                .HasOne(pm => pm.PrivateChat)
                .WithMany(pc => pc.Messages)
                .HasForeignKey(pm => pm.PrivateChatId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PrivateMessage>()
                .HasIndex(pm => pm.PrivateChatId);

            modelBuilder.Entity<PrivateMessage>()
                .HasIndex(pm => pm.Timestamp);

            modelBuilder.Entity<PrivateMessage>()
                .Property(pm => pm.FileName)
                .HasMaxLength(255);

            modelBuilder.Entity<PrivateMessage>()
                .Property(pm => pm.FilePath)
                .HasMaxLength(500);

            modelBuilder.Entity<PrivateMessage>()
                .Property(pm => pm.FileType)
                .HasMaxLength(100);
        }
    }
}