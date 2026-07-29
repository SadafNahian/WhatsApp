using System;

namespace WhatsApp.Models
{
    public class UserConnection
    {
        public int Id { get; set; }
        public string ConnectionId { get; set; } = string.Empty;
        public string? UserAgent { get; set; }
        public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
        public DateTime? DisconnectedAt { get; set; }
        public bool IsActive { get; set; } = true;

        // Foreign Key
        public string UserId { get; set; } = string.Empty;

        // Navigation property
        public virtual AppUser User { get; set; } = null!;
    }
}