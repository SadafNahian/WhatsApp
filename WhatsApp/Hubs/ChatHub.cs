using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;
using WhatsApp.Services;

namespace WhatsApp.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {
        private readonly IChatService _chatService;
        private readonly ILogger<ChatHub> _logger;

        // Store active call connections
        private static readonly Dictionary<string, string> _activeCalls = new();
        private static readonly Dictionary<string, string> _callers = new();

        public ChatHub(IChatService chatService, ILogger<ChatHub> logger)
        {
            _chatService = chatService;
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    Context.Abort();
                    return;
                }

                _logger.LogInformation($"User {userId} connected: {Context.ConnectionId}");

                var user = await _chatService.GetUserAsync(userId);
                if (user != null)
                {
                    user.IsOnline = true;
                    user.LastActiveAt = DateTime.UtcNow;
                    await _chatService.UpdateUserAsync(user);
                }

                await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");

                var privateChats = await _chatService.GetUserPrivateChatsAsync(userId);
                foreach (var chat in privateChats)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, $"private_{chat.Id}");
                }

                var userRooms = await _chatService.GetUserRoomsAsync(userId);
                foreach (var room in userRooms)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, $"room_{room.Id}");
                }

                await Clients.All.SendAsync("UserOnline", userId);

                await Clients.Caller.SendAsync("Connected", Context.ConnectionId);
                await base.OnConnectedAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in OnConnectedAsync");
            }
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    var user = await _chatService.GetUserAsync(userId);
                    if (user != null)
                    {
                        user.IsOnline = false;
                        user.LastActiveAt = DateTime.UtcNow;
                        await _chatService.UpdateUserAsync(user);
                    }

                    if (_activeCalls.ContainsKey(userId))
                    {
                        var callId = _activeCalls[userId];
                        await Clients.Group($"user_{callId}").SendAsync("CallEnded", userId);
                        _activeCalls.Remove(userId);
                    }

                    await Clients.All.SendAsync("UserOffline", userId);
                }

                await base.OnDisconnectedAsync(exception);
                _logger.LogInformation($"User {userId} disconnected");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in OnDisconnectedAsync");
            }
        }

        // ============================================================
        // VIDEO CALL METHODS
        // ============================================================

        public async Task InitiateCall(string targetUserId, string callerName)
        {
            try
            {
                var callerId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(callerId))
                {
                    await Clients.Caller.SendAsync("CallError", "Not authenticated");
                    return;
                }

                if (callerId == targetUserId)
                {
                    await Clients.Caller.SendAsync("CallError", "Cannot call yourself");
                    return;
                }

                var targetUser = await _chatService.GetUserAsync(targetUserId);
                if (targetUser == null || !targetUser.IsOnline)
                {
                    await Clients.Caller.SendAsync("CallError", "User is offline");
                    return;
                }

                if (_activeCalls.ContainsKey(targetUserId))
                {
                    await Clients.Caller.SendAsync("CallError", "User is already in a call");
                    return;
                }

                _activeCalls[callerId] = targetUserId;
                _activeCalls[targetUserId] = callerId;
                _callers[callerId] = targetUserId;

                await Clients.Group($"user_{targetUserId}").SendAsync("IncomingCall", new
                {
                    CallerId = callerId,
                    CallerName = callerName,
                    CallerProfilePicture = targetUser?.ProfilePictureUrl ?? ""
                });

                _logger.LogInformation($"Call initiated from {callerId} to {targetUserId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initiating call");
                await Clients.Caller.SendAsync("CallError", "Failed to initiate call");
            }
        }

        public async Task AcceptCall(string callerId)
        {
            try
            {
                var calleeId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(calleeId))
                {
                    return;
                }

                if (!_activeCalls.ContainsKey(calleeId) || _activeCalls[calleeId] != callerId)
                {
                    await Clients.Caller.SendAsync("CallError", "No active call from this user");
                    return;
                }

                await Clients.Group($"user_{callerId}").SendAsync("CallAccepted", calleeId);

                _logger.LogInformation($"Call accepted by {calleeId} from {callerId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error accepting call");
            }
        }

        public async Task RejectCall(string callerId)
        {
            try
            {
                var calleeId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(calleeId))
                {
                    return;
                }

                if (_activeCalls.ContainsKey(calleeId))
                    _activeCalls.Remove(calleeId);
                if (_activeCalls.ContainsKey(callerId))
                    _activeCalls.Remove(callerId);
                if (_callers.ContainsKey(callerId))
                    _callers.Remove(callerId);

                await Clients.Group($"user_{callerId}").SendAsync("CallRejected", calleeId);

                _logger.LogInformation($"Call rejected by {calleeId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rejecting call");
            }
        }

        public async Task EndCall(string targetUserId)
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return;
                }

                if (_activeCalls.ContainsKey(userId))
                    _activeCalls.Remove(userId);
                if (_activeCalls.ContainsKey(targetUserId))
                    _activeCalls.Remove(targetUserId);
                if (_callers.ContainsKey(userId))
                    _callers.Remove(userId);
                if (_callers.ContainsKey(targetUserId))
                    _callers.Remove(targetUserId);

                await Clients.Group($"user_{targetUserId}").SendAsync("CallEnded", userId);
                await Clients.Caller.SendAsync("CallEnded", targetUserId);

                _logger.LogInformation($"Call ended between {userId} and {targetUserId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error ending call");
            }
        }

        public async Task SendSignal(string targetUserId, string signalData)
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    return;
                }

                await Clients.Group($"user_{targetUserId}").SendAsync("ReceiveSignal", userId, signalData);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending signal");
            }
        }

        // ============================================================
        // GROUP CHAT METHODS
        // ============================================================

        public async Task JoinRoom(int chatRoomId)
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    await Clients.Caller.SendAsync("Error", "Not authenticated");
                    return;
                }

                var room = await _chatService.GetRoomAsync(chatRoomId);
                if (room == null)
                {
                    await Clients.Caller.SendAsync("Error", "Room not found");
                    return;
                }

                if (room.CreatedByUserId != userId)
                {
                    await Clients.Caller.SendAsync("Error", "You don't have access to this room");
                    return;
                }

                await Groups.AddToGroupAsync(Context.ConnectionId, $"room_{chatRoomId}");
                _logger.LogInformation($"User {userId} joined room {chatRoomId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error joining room {chatRoomId}");
                await Clients.Caller.SendAsync("Error", "Failed to join room");
            }
        }

        public async Task LeaveRoom(int chatRoomId)
        {
            try
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"room_{chatRoomId}");
                _logger.LogInformation($"Client {Context.ConnectionId} left room {chatRoomId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error leaving room {chatRoomId}");
            }
        }

        // ============================================================
        // PRIVATE CHAT METHODS
        // ============================================================

        public async Task JoinPrivateChat(int privateChatId)
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId))
                {
                    await Clients.Caller.SendAsync("Error", "Not authenticated");
                    return;
                }

                var chat = await _chatService.GetPrivateChatByIdAsync(privateChatId);
                if (chat == null)
                {
                    await Clients.Caller.SendAsync("Error", "Private chat not found");
                    return;
                }

                if (chat.User1Id != userId && chat.User2Id != userId)
                {
                    await Clients.Caller.SendAsync("Error", "You don't have access to this chat");
                    return;
                }

                await Groups.AddToGroupAsync(Context.ConnectionId, $"private_{privateChatId}");
                _logger.LogInformation($"User {userId} joined private chat {privateChatId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error joining private chat {privateChatId}");
                await Clients.Caller.SendAsync("Error", "Failed to join private chat");
            }
        }

        public async Task LeavePrivateChat(int privateChatId)
        {
            try
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"private_{privateChatId}");
                _logger.LogInformation($"Client {Context.ConnectionId} left private chat {privateChatId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error leaving private chat {privateChatId}");
            }
        }

        public async Task NotifyPrivateMessage(int privateChatId)
        {
            try
            {
                var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId)) return;

                var chat = await _chatService.GetPrivateChatByIdAsync(privateChatId);
                if (chat == null) return;

                var otherUserId = chat.User1Id == userId ? chat.User2Id : chat.User1Id;
                await Clients.Group($"user_{otherUserId}").SendAsync("NewPrivateMessage", privateChatId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error notifying private message");
            }
        }
    }
}