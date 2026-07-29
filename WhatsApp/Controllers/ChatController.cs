using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using WhatsApp.Hubs;
using WhatsApp.Models;
using WhatsApp.Services;

namespace WhatsApp.Controllers
{
    [Authorize]
    public class ChatController : Controller
    {
        private readonly IChatService _chatService;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly ILogger<ChatController> _logger;

        public ChatController(IChatService chatService, IHubContext<ChatHub> hubContext, ILogger<ChatController> logger)
        {
            _chatService = chatService;
            _hubContext = hubContext;
            _logger = logger;
        }

        public async Task<IActionResult> Index(int? roomId)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            var users = await _chatService.GetAllUsersAsync();
            var chatRooms = await _chatService.GetUserRoomsAsync(userId);
            int selectedRoomId = roomId ?? chatRooms.FirstOrDefault()?.Id ?? 0;

            ViewBag.Users = users;
            ViewBag.ChatRooms = chatRooms;
            ViewBag.CurrentRoomId = selectedRoomId;

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateRoom([FromForm] string name)
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                if (string.IsNullOrWhiteSpace(name))
                {
                    return Json(new { success = false, message = "Room name required" });
                }

                var room = await _chatService.CreateRoomAsync(name.Trim(), userId);

                try
                {
                    await _hubContext.Clients.Group($"user_{userId}").SendAsync("NewRoom", new { Id = room.Id, Name = room.Name });
                }
                catch (Exception signalEx)
                {
                    _logger.LogWarning(signalEx, "SignalR notification failed");
                }

                return Json(new { success = true, roomId = room.Id, roomName = room.Name });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CreateRoom failed");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromForm] int roomId, [FromForm] string content)
        {
            try
            {
                _logger.LogInformation("SendMessage: Room={RoomId}, Content={Content}", roomId, content);

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                if (string.IsNullOrWhiteSpace(content))
                {
                    return Json(new { success = false, message = "Message cannot be empty" });
                }

                var room = await _chatService.GetRoomAsync(roomId);
                if (room == null)
                {
                    return Json(new { success = false, message = "Room not found" });
                }
                if (room.CreatedByUserId != userId)
                {
                    return Json(new { success = false, message = "You don't have access to this room" });
                }

                var message = await _chatService.SendMessageAsync(userId, roomId, content.Trim());

                try
                {
                    await _hubContext.Clients.Group($"room_{roomId}").SendAsync("NewMessage", roomId);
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

        // NEW: Upload File Endpoint
        [HttpPost]
        public async Task<IActionResult> UploadFile([FromForm] int roomId, [FromForm] IFormFile file)
        {
            try
            {
                _logger.LogInformation("UploadFile: Room={RoomId}, File={FileName}", roomId, file?.FileName);

                if (file == null || file.Length == 0)
                {
                    return Json(new { success = false, message = "No file selected" });
                }

                // Check file size (max 10MB)
                if (file.Length > 10 * 1024 * 1024)
                {
                    return Json(new { success = false, message = "File size exceeds 10MB limit" });
                }

                // Check file type
                var allowedTypes = new[] {
                    "image/jpeg", "image/png", "image/gif", "image/webp",
                    "application/pdf", "application/msword",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    "text/plain"
                };

                if (!allowedTypes.Contains(file.ContentType.ToLower()))
                {
                    return Json(new { success = false, message = "File type not supported" });
                }

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                var room = await _chatService.GetRoomAsync(roomId);
                if (room == null)
                {
                    return Json(new { success = false, message = "Room not found" });
                }
                if (room.CreatedByUserId != userId)
                {
                    return Json(new { success = false, message = "You don't have access to this room" });
                }

                // Save the file and create message
                var message = await _chatService.SendFileAsync(userId, roomId, file);

                // Notify via SignalR
                try
                {
                    await _hubContext.Clients.Group($"room_{roomId}").SendAsync("NewMessage", roomId);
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
        public async Task<IActionResult> GetMessages([FromQuery] int roomId)
        {
            try
            {
                _logger.LogInformation("GetMessages: Room={RoomId}", roomId);

                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in", messages = new List<Message>() });
                }

                var room = await _chatService.GetRoomAsync(roomId);
                if (room == null)
                {
                    return Json(new { success = false, message = "Room not found", messages = new List<Message>() });
                }
                if (room.CreatedByUserId != userId)
                {
                    return Json(new { success = false, message = "Access denied", messages = new List<Message>() });
                }

                var messages = await _chatService.GetMessagesAsync(roomId, 50);
                return Json(new { success = true, messages = messages });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetMessages failed for room {RoomId}", roomId);
                return Json(new { success = false, message = ex.Message, messages = new List<Message>() });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetRooms()
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, rooms = new List<ChatRoom>() });
                }

                var rooms = await _chatService.GetUserRoomsAsync(userId);
                return Json(new { success = true, rooms = rooms });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetRooms failed");
                return Json(new { success = false, rooms = new List<ChatRoom>() });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeleteRoom([FromForm] int roomId)
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                var success = await _chatService.DeleteRoomAsync(roomId, userId);
                if (success)
                {
                    try
                    {
                        await _hubContext.Clients.Group($"user_{userId}").SendAsync("RoomDeleted", roomId);
                    }
                    catch (Exception signalEx)
                    {
                        _logger.LogWarning(signalEx, "SignalR notification failed");
                    }
                    return Json(new { success = true });
                }
                return Json(new { success = false, message = "Cannot delete room" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteRoom failed");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> RenameRoom([FromForm] int roomId, [FromForm] string newName)
        {
            try
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Not logged in" });
                }

                if (string.IsNullOrWhiteSpace(newName))
                {
                    return Json(new { success = false, message = "Name required" });
                }

                var success = await _chatService.RenameRoomAsync(roomId, newName.Trim(), userId);
                if (success)
                {
                    try
                    {
                        await _hubContext.Clients.Group($"user_{userId}").SendAsync("RoomRenamed", new { Id = roomId, Name = newName.Trim() });
                    }
                    catch (Exception signalEx)
                    {
                        _logger.LogWarning(signalEx, "SignalR notification failed");
                    }
                    return Json(new { success = true, newName = newName.Trim() });
                }
                return Json(new { success = false, message = "Cannot rename room" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RenameRoom failed");
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}