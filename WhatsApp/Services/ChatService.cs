using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.IO;
using WhatsApp.Data;
using WhatsApp.Models;

namespace WhatsApp.Services
{
    public class ChatService : IChatService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ChatService> _logger;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly string _uploadFolder;

        public ChatService(
            IServiceScopeFactory scopeFactory,
            ILogger<ChatService> logger,
            IWebHostEnvironment webHostEnvironment)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _webHostEnvironment = webHostEnvironment;

            _uploadFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads");
            if (!Directory.Exists(_uploadFolder))
            {
                Directory.CreateDirectory(_uploadFolder);
            }
        }

        // ============================================================
        // GROUP CHAT METHODS
        // ============================================================

        public async Task<Message> SendMessageAsync(string senderId, int chatRoomId, string content)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var message = new Message
                {
                    Content = content,
                    Timestamp = DateTime.UtcNow,
                    SenderId = senderId,
                    ChatRoomId = chatRoomId,
                    IsRead = false
                };

                context.Messages.Add(message);
                await context.SaveChangesAsync();

                _logger.LogInformation("Message saved: {MessageId}", message.Id);
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendMessageAsync failed");
                throw;
            }
        }

        public async Task<Message> SendFileAsync(string senderId, int chatRoomId, IFormFile file)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var filePath = await SaveFileAsync(file, senderId);
                bool isImage = file.ContentType.StartsWith("image/");

                var message = new Message
                {
                    Content = $"📎 {file.FileName}",
                    Timestamp = DateTime.UtcNow,
                    SenderId = senderId,
                    ChatRoomId = chatRoomId,
                    IsRead = false,
                    FileName = file.FileName,
                    FilePath = filePath,
                    FileType = file.ContentType,
                    FileSize = file.Length,
                    IsImage = isImage
                };

                context.Messages.Add(message);
                await context.SaveChangesAsync();

                _logger.LogInformation("File message saved: {MessageId} - {FileName}", message.Id, file.FileName);
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendFileAsync failed");
                throw;
            }
        }

        public async Task<List<Message>> GetMessagesAsync(int chatRoomId, int count = 50)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var messages = await context.Messages
                    .Where(m => m.ChatRoomId == chatRoomId && !m.IsDeleted)
                    .OrderByDescending(m => m.Timestamp)
                    .Take(count)
                    .OrderBy(m => m.Timestamp)
                    .ToListAsync();

                return messages;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetMessagesAsync failed for room {ChatRoomId}", chatRoomId);
                return new List<Message>();
            }
        }

        public async Task<List<ChatRoom>> GetUserRoomsAsync(string userId)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var rooms = await context.ChatRooms
                    .Where(r => r.CreatedByUserId == userId)
                    .OrderByDescending(r => r.CreatedAt)
                    .ToListAsync();

                return rooms;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetUserRoomsAsync failed for user {UserId}", userId);
                return new List<ChatRoom>();
            }
        }

        public async Task<ChatRoom> CreateRoomAsync(string name, string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var room = new ChatRoom
            {
                Name = name,
                CreatedAt = DateTime.UtcNow,
                IsGroupChat = true,
                CreatedByUserId = userId
            };

            context.ChatRooms.Add(room);
            await context.SaveChangesAsync();

            return room;
        }

        public async Task<bool> DeleteRoomAsync(int roomId, string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var room = await context.ChatRooms.FindAsync(roomId);
            if (room == null) return false;

            if (room.CreatedByUserId != userId) return false;

            var messages = context.Messages.Where(m => m.ChatRoomId == roomId);
            foreach (var message in messages)
            {
                if (!string.IsNullOrEmpty(message.FilePath))
                {
                    await DeleteFileAsync(message.FilePath);
                }
            }
            context.Messages.RemoveRange(messages);

            context.ChatRooms.Remove(room);
            await context.SaveChangesAsync();

            return true;
        }

        public async Task<bool> RenameRoomAsync(int roomId, string newName, string userId)
        {
            if (string.IsNullOrWhiteSpace(newName)) return false;

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var room = await context.ChatRooms.FindAsync(roomId);
            if (room == null) return false;

            if (room.CreatedByUserId != userId) return false;

            room.Name = newName.Trim();
            await context.SaveChangesAsync();

            return true;
        }

        public async Task<ChatRoom?> GetRoomAsync(int roomId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await context.ChatRooms.FindAsync(roomId);
        }

        public async Task<List<ChatRoom>> GetAllRoomsAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await context.ChatRooms.ToListAsync();
        }

        // ============================================================
        // PRIVATE CHAT METHODS
        // ============================================================

        public async Task<PrivateChat> CreatePrivateChatAsync(string user1Id, string user2Id)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var existingChat = await context.PrivateChats
                .FirstOrDefaultAsync(pc =>
                    (pc.User1Id == user1Id && pc.User2Id == user2Id) ||
                    (pc.User1Id == user2Id && pc.User2Id == user1Id));

            if (existingChat != null)
            {
                return existingChat;
            }

            var chat = new PrivateChat
            {
                User1Id = user1Id,
                User2Id = user2Id,
                CreatedAt = DateTime.UtcNow,
                IsArchived = false
            };

            context.PrivateChats.Add(chat);
            await context.SaveChangesAsync();

            _logger.LogInformation("Private chat created between {User1} and {User2}", user1Id, user2Id);
            return chat;
        }

        public async Task<PrivateChat?> GetPrivateChatAsync(string user1Id, string user2Id)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            return await context.PrivateChats
                .FirstOrDefaultAsync(pc =>
                    (pc.User1Id == user1Id && pc.User2Id == user2Id) ||
                    (pc.User1Id == user2Id && pc.User2Id == user1Id));
        }

        public async Task<PrivateChat?> GetPrivateChatByIdAsync(int chatId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            return await context.PrivateChats
                .Include(pc => pc.User1)
                .Include(pc => pc.User2)
                .FirstOrDefaultAsync(pc => pc.Id == chatId);
        }

        public async Task<List<PrivateChat>> GetUserPrivateChatsAsync(string userId)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var chats = await context.PrivateChats
                    .Include(pc => pc.User1)
                    .Include(pc => pc.User2)
                    .Where(pc => pc.User1Id == userId || pc.User2Id == userId)
                    .OrderByDescending(pc => pc.LastMessageAt ?? pc.CreatedAt)
                    .ToListAsync();

                return chats;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetUserPrivateChatsAsync failed for user {UserId}", userId);
                return new List<PrivateChat>();
            }
        }

        public async Task<PrivateMessage> SendPrivateMessageAsync(string senderId, int privateChatId, string content)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var chat = await context.PrivateChats.FindAsync(privateChatId);
                if (chat == null)
                {
                    throw new Exception("Private chat not found");
                }

                if (chat.User1Id != senderId && chat.User2Id != senderId)
                {
                    throw new Exception("You are not a participant in this chat");
                }

                var message = new PrivateMessage
                {
                    Content = content,
                    Timestamp = DateTime.UtcNow,
                    SenderId = senderId,
                    PrivateChatId = privateChatId,
                    IsRead = false
                };

                context.PrivateMessages.Add(message);
                chat.LastMessageAt = DateTime.UtcNow;
                await context.SaveChangesAsync();

                _logger.LogInformation("Private message saved: {MessageId}", message.Id);
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendPrivateMessageAsync failed");
                throw;
            }
        }

        public async Task<PrivateMessage> SendPrivateFileAsync(string senderId, int privateChatId, IFormFile file)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var chat = await context.PrivateChats.FindAsync(privateChatId);
                if (chat == null)
                {
                    throw new Exception("Private chat not found");
                }

                if (chat.User1Id != senderId && chat.User2Id != senderId)
                {
                    throw new Exception("You are not a participant in this chat");
                }

                var filePath = await SaveFileAsync(file, senderId);
                bool isImage = file.ContentType.StartsWith("image/");

                var message = new PrivateMessage
                {
                    Content = $"📎 {file.FileName}",
                    Timestamp = DateTime.UtcNow,
                    SenderId = senderId,
                    PrivateChatId = privateChatId,
                    IsRead = false,
                    FileName = file.FileName,
                    FilePath = filePath,
                    FileType = file.ContentType,
                    FileSize = file.Length,
                    IsImage = isImage
                };

                context.PrivateMessages.Add(message);
                chat.LastMessageAt = DateTime.UtcNow;
                await context.SaveChangesAsync();

                _logger.LogInformation("Private file message saved: {MessageId} - {FileName}", message.Id, file.FileName);
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendPrivateFileAsync failed");
                throw;
            }
        }

        public async Task<List<PrivateMessage>> GetPrivateMessagesAsync(int privateChatId, int count = 50)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var messages = await context.PrivateMessages
                    .Where(pm => pm.PrivateChatId == privateChatId && !pm.IsDeleted)
                    .OrderByDescending(pm => pm.Timestamp)
                    .Take(count)
                    .OrderBy(pm => pm.Timestamp)
                    .ToListAsync();

                return messages;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetPrivateMessagesAsync failed for chat {PrivateChatId}", privateChatId);
                return new List<PrivateMessage>();
            }
        }

        public async Task MarkPrivateMessagesAsReadAsync(int privateChatId, string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            await context.PrivateMessages
                .Where(pm => pm.PrivateChatId == privateChatId && pm.SenderId != userId && !pm.IsRead)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(pm => pm.IsRead, true)
                    .SetProperty(pm => pm.ReadAt, DateTime.UtcNow));

            _logger.LogInformation("Messages marked as read for chat {PrivateChatId} by user {UserId}", privateChatId, userId);
        }

        public async Task<bool> DeletePrivateChatAsync(int chatId, string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var chat = await context.PrivateChats.FindAsync(chatId);
            if (chat == null) return false;

            if (chat.User1Id != userId && chat.User2Id != userId) return false;

            var messages = context.PrivateMessages.Where(pm => pm.PrivateChatId == chatId);
            foreach (var message in messages)
            {
                if (!string.IsNullOrEmpty(message.FilePath))
                {
                    await DeleteFileAsync(message.FilePath);
                }
            }
            context.PrivateMessages.RemoveRange(messages);

            context.PrivateChats.Remove(chat);
            await context.SaveChangesAsync();

            return true;
        }

        public async Task<int> GetUnreadPrivateMessageCountAsync(string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            return await context.PrivateMessages
                .Where(pm => pm.PrivateChat.User1Id == userId || pm.PrivateChat.User2Id == userId)
                .Where(pm => pm.SenderId != userId && !pm.IsRead)
                .CountAsync();
        }

        // ============================================================
        // COMMON / SHARED METHODS
        // ============================================================

        public async Task<string> SaveFileAsync(IFormFile file, string userId)
        {
            try
            {
                var fileExtension = Path.GetExtension(file.FileName);
                var uniqueFileName = $"{userId}_{DateTime.Now.Ticks}_{Guid.NewGuid()}{fileExtension}";

                var yearMonth = DateTime.Now.ToString("yyyy-MM");
                var userFolder = Path.Combine(_uploadFolder, yearMonth, userId);

                if (!Directory.Exists(userFolder))
                {
                    Directory.CreateDirectory(userFolder);
                }

                var filePath = Path.Combine(userFolder, uniqueFileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var relativePath = Path.Combine("uploads", yearMonth, userId, uniqueFileName)
                    .Replace("\\", "/");

                _logger.LogInformation("File saved: {FilePath}", relativePath);
                return relativePath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SaveFileAsync failed for user {UserId}", userId);
                throw;
            }
        }

        public async Task<bool> DeleteFileAsync(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath)) return false;

                var fullPath = Path.Combine(_webHostEnvironment.WebRootPath, filePath);
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    _logger.LogInformation("File deleted: {FilePath}", filePath);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteFileAsync failed for {FilePath}", filePath);
                return false;
            }
        }

        public async Task<AppUser?> GetUserAsync(string userId)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await context.Users.FindAsync(userId);
        }

        public async Task<List<AppUser>> GetAllUsersAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await context.Users.ToListAsync();
        }

        public async Task UpdateUserAsync(AppUser user)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.Users.Update(user);
            await context.SaveChangesAsync();
        }
    }
}