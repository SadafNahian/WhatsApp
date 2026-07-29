using System;
using System.Collections.Generic;

namespace WhatsApp.Models
{
    public class PrivateChat
    {
        public int Id { get; set; }
        public string User1Id { get; set; } = string.Empty;
        public string User2Id { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastMessageAt { get; set; }
        public bool IsArchived { get; set; }

        // Navigation properties
        public virtual AppUser? User1 { get; set; }
        public virtual AppUser? User2 { get; set; }
        public virtual ICollection<PrivateMessage>? Messages { get; set; }
    }
}