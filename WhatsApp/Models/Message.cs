using System;

namespace WhatsApp.Models
{
    public class Message
    {
        public int Id { get; set; }
        public string Content { get; set; } = string.Empty;

        // File/Image properties
        public string? FileName { get; set; }          // Original file name
        public string? FilePath { get; set; }          // Server file path
        public string? FileType { get; set; }          // image/png, application/pdf, etc.
        public long? FileSize { get; set; }            // File size in bytes
        public bool IsImage { get; set; }              // True if image file

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }
        public bool IsDeleted { get; set; }
        public string SenderId { get; set; } = string.Empty;
        public int ChatRoomId { get; set; }

        // Navigation property for sender (loaded separately)
        public virtual AppUser? Sender { get; set; }
    }
}