using Microsoft.AspNetCore.Identity;

namespace WhatsApp.Models
{
    public class AppUser : IdentityUser
    {
        public string? FullName { get; set; }
        public string? ProfilePictureUrl { get; set; }
        public string? Bio { get; set; }
        public string? Status { get; set; }  // Online, Away, Busy, etc.
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsOnline { get; set; }
        public DateTime LastActiveAt { get; set; } = DateTime.UtcNow;

        // Navigation properties for private chats
        public virtual ICollection<PrivateChat>? PrivateChats1 { get; set; }
        public virtual ICollection<PrivateChat>? PrivateChats2 { get; set; }
    }
}