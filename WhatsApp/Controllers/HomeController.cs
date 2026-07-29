using Microsoft.AspNetCore.Mvc;
using WhatsApp.Models;
using WhatsApp.Services;

namespace WhatsApp.Controllers
{
    public class HomeController : Controller
    {
        private readonly IChatService _chatService;
        private readonly ILogger<HomeController> _logger;

        public HomeController(IChatService chatService, ILogger<HomeController> logger)
        {
            _chatService = chatService;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var users = await _chatService.GetAllUsersAsync();
                var chatRooms = users.Any() ? await _chatService.GetUserRoomsAsync(users.First().Id) : new List<ChatRoom>();

                ViewBag.Users = users;
                ViewBag.ChatRooms = chatRooms;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading home page");
                ViewBag.Error = "Unable to load chat data. Please try again.";
                ViewBag.Users = new List<AppUser>();
                ViewBag.ChatRooms = new List<ChatRoom>();
            }

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult Error()
        {
            return View();
        }
    }
}