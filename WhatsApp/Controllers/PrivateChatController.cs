using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using WhatsApp.Hubs;
using WhatsApp.Models;
using WhatsApp.Services;

namespace WhatsApp.Controllers
{
    [Authorize]
    public class PrivateChatController : Controller
    {
        private readonly IChatService _chatService;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly ILogger<PrivateChatController> _logger;

        public PrivateChatController(
            IChatService chatService,
            IHubContext<ChatHub> hubContext,
            ILogger<PrivateChatController> logger)
        {
            _chatService = chatService;
            _hubContext = hubContext;
            _logger = logger;
        }

        public async Task<IActionResult> Index(int? chatId)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            var allUsers = await _chatService.GetAllUsersAsync();
            var privateChats = await _chatService.GetUserPrivateChatsAsync(userId);
            var unreadCount = await _chatService.GetUnreadPrivateMessageCountAsync(userId);

            ViewBag.AllUsers = allUsers;
            ViewBag.PrivateChats = privateChats;
            ViewBag.CurrentChatId = chatId ?? 0;
            ViewBag.UnreadCount = unreadCount;

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> StartChat([FromForm] string userId)
        {
            try
            {
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(currentUserId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                if (string.IsNullOrEmpty(userId) || currentUserId == userId)
                {
                    return Json(new { success = false, message = "Invalid user selected" });
                }

                var chat = await _chatService.CreatePrivateChatAsync(currentUserId, userId);
                return Json(new { success = true, chatId = chat.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "StartChat failed");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromForm] int chatId, [FromForm] string content)
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                if (string.IsNullOrWhiteSpace(content))
                {
                    return Json(new { success = false, message = "Message cannot be empty" });
                }

                var message = await _chatService.SendPrivateMessageAsync(userId, chatId, content.Trim());

                try
                {
                    await _hubContext.Clients.Group($"private_{chatId}").SendAsync("NewPrivateMessage", chatId);
                }
                catch (Exception signalEx)
                {
                    _logger.LogWarning(signalEx, "SignalR notification failed");
                }

                return Json(new { success = true, messageId = message.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendMessage failed");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> UploadFile([FromForm] int chatId, [FromForm] IFormFile file)
        {
            try
            {
                if (file == null || file.Length == 0)
                {
                    return Json(new { success = false, message = "No file selected" });
                }

                if (file.Length > 10 * 1024 * 1024)
                {
                    return Json(new { success = false, message = "File size exceeds 10MB limit" });
                }

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                var message = await _chatService.SendPrivateFileAsync(userId, chatId, file);

                try
                {
                    await _hubContext.Clients.Group($"private_{chatId}").SendAsync("NewPrivateMessage", chatId);
                }
                catch (Exception signalEx)
                {
                    _logger.LogWarning(signalEx, "SignalR notification failed");
                }

                return Json(new
                {
                    success = true,
                    messageId = message.Id,
                    fileName = message.FileName,
                    filePath = message.FilePath,
                    isImage = message.IsImage
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "UploadFile failed");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetMessages([FromQuery] int chatId)
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in", messages = new List<PrivateMessage>() });
                }

                var chat = await _chatService.GetPrivateChatByIdAsync(chatId);
                if (chat == null)
                {
                    return Json(new { success = false, message = "Chat not found", messages = new List<PrivateMessage>() });
                }

                if (chat.User1Id != userId && chat.User2Id != userId)
                {
                    return Json(new { success = false, message = "Access denied", messages = new List<PrivateMessage>() });
                }

                await _chatService.MarkPrivateMessagesAsReadAsync(chatId, userId);

                var messages = await _chatService.GetPrivateMessagesAsync(chatId, 50);
                return Json(new { success = true, messages = messages });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetMessages failed for chat {ChatId}", chatId);
                return Json(new { success = false, message = ex.Message, messages = new List<PrivateMessage>() });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetChats()
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, chats = new List<PrivateChat>() });
                }

                var chats = await _chatService.GetUserPrivateChatsAsync(userId);
                return Json(new { success = true, chats = chats });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetChats failed");
                return Json(new { success = false, chats = new List<PrivateChat>() });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeleteChat([FromForm] int chatId)
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                var success = await _chatService.DeletePrivateChatAsync(chatId, userId);
                if (success)
                {
                    try
                    {
                        await _hubContext.Clients.Group($"private_{chatId}").SendAsync("PrivateChatDeleted", chatId);
                    }
                    catch (Exception signalEx)
                    {
                        _logger.LogWarning(signalEx, "SignalR notification failed");
                    }
                    return Json(new { success = true });
                }
                return Json(new { success = false, message = "Cannot delete chat" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteChat failed");
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}