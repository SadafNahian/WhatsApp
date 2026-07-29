using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WhatsApp.Data;
using WhatsApp.Hubs;
using WhatsApp.Models;
using WhatsApp.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddDefaultIdentity<AppUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromDays(1);
    options.LoginPath = "/Account/Login";
});

builder.Services.AddSignalR(options =>
{
    options.EnableDetailedErrors = true;
});

builder.Services.AddScoped<IChatService, ChatService>();

var app = builder.Build();

// === ADD DEBUGGING ===
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<ChatHub>("/chathub");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// === SEED DATABASE ===
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        context.Database.EnsureCreated();
        Console.WriteLine("✅ Database created!");

        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync("Admin"))
            await roleManager.CreateAsync(new IdentityRole("Admin"));

        var adminUser = await userManager.FindByNameAsync("admin");
        if (adminUser == null)
        {
            adminUser = new AppUser
            {
                UserName = "admin",
                FullName = "Admin User",
                CreatedAt = DateTime.UtcNow,
                Email = "admin@whatsapp.com",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(adminUser, "Admin123!");
            await userManager.AddToRoleAsync(adminUser, "Admin");
            Console.WriteLine("✅ Admin created!");
        }

        if (!await context.ChatRooms.AnyAsync())
        {
            var room = new ChatRoom
            {
                Name = "General Chat",
                CreatedAt = DateTime.UtcNow,
                IsGroupChat = true,
                CreatedByUserId = adminUser.Id
            };
            context.ChatRooms.Add(room);
            await context.SaveChangesAsync();

            var welcomeMsg = new Message
            {
                Content = "Welcome to WhatsApp Clone! 🎉",
                Timestamp = DateTime.UtcNow,
                SenderId = adminUser.Id,
                ChatRoomId = room.Id,
                IsRead = false
            };
            context.Messages.Add(welcomeMsg);
            await context.SaveChangesAsync();
            Console.WriteLine("✅ Default room created!");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Setup error: {ex.Message}");
    }
}

app.Run();