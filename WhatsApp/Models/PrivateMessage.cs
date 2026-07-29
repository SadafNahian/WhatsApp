using System;

namespace WhatsApp.Models
{
    public class PrivateMessage
    {
        public int Id { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? FileName { get; set; }
        public string? FilePath { get; set; }
        public string? FileType { get; set; }
        public long? FileSize { get; set; }
        public bool IsImage { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }
        public bool IsDeleted { get; set; }
        public string SenderId { get; set; } = string.Empty;
        public int PrivateChatId { get; set; }

        // Navigation properties
        public virtual AppUser? Sender { get; set; }
        public virtual PrivateChat? PrivateChat { get; set; }
    }
}