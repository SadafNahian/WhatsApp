using Microsoft.AspNetCore.Http;
using WhatsApp.Models;

namespace WhatsApp.Services
{
    public interface IChatService
    {
        // Group Chat Methods
        Task<Message> SendMessageAsync(string senderId, int chatRoomId, string content);
        Task<Message> SendFileAsync(string senderId, int chatRoomId, IFormFile file);
        Task<List<Message>> GetMessagesAsync(int chatRoomId, int count = 50);
        Task<List<ChatRoom>> GetUserRoomsAsync(string userId);
        Task<ChatRoom> CreateRoomAsync(string name, string userId);
        Task<bool> DeleteRoomAsync(int roomId, string userId);
        Task<bool> RenameRoomAsync(int roomId, string newName, string userId);
        Task<ChatRoom?> GetRoomAsync(int roomId);
        Task<List<ChatRoom>> GetAllRoomsAsync();

        // Private Chat Methods
        Task<PrivateChat> CreatePrivateChatAsync(string user1Id, string user2Id);
        Task<PrivateChat?> GetPrivateChatAsync(string user1Id, string user2Id);
        Task<PrivateChat?> GetPrivateChatByIdAsync(int chatId);
        Task<List<PrivateChat>> GetUserPrivateChatsAsync(string userId);
        Task<PrivateMessage> SendPrivateMessageAsync(string senderId, int privateChatId, string content);
        Task<PrivateMessage> SendPrivateFileAsync(string senderId, int privateChatId, IFormFile file);
        Task<List<PrivateMessage>> GetPrivateMessagesAsync(int privateChatId, int count = 50);
        Task MarkPrivateMessagesAsReadAsync(int privateChatId, string userId);
        Task<bool> DeletePrivateChatAsync(int chatId, string userId);
        Task<int> GetUnreadPrivateMessageCountAsync(string userId);

        // User Methods
        Task<AppUser?> GetUserAsync(string userId);
        Task<List<AppUser>> GetAllUsersAsync();
        Task UpdateUserAsync(AppUser user);
        Task<string> SaveFileAsync(IFormFile file, string userId);
        Task<bool> DeleteFileAsync(string filePath);
    }
}