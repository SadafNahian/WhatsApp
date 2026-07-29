using System;
using System.Collections.Generic;

namespace WhatsApp.Models
{
    public class ChatRoom
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsGroupChat { get; set; }
        public string? CreatedByUserId { get; set; }
    }
}