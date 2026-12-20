using BAO_CAO.Models;
using BaoCaoDACS.Areas.Admin.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Reponsitory.Services;
using BaoCaoDACS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;  

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();


// === ML.NET MODEL LOADER ===
builder.Services.AddSingleton<ITransformer>(services =>
{
    var mlContext = new MLContext();
    // ⭐ ĐỔI ContentRootPath -> WebRootPath + "Models"
    var modelPath = Path.Combine(builder.Environment.WebRootPath, "Models", "match_predictor.zip");

    if (!File.Exists(modelPath))
        throw new FileNotFoundException($"Không tìm thấy model ML tại: {modelPath}");

    using var stream = File.OpenRead(modelPath);
    var model = mlContext.Model.Load(stream, out _);
    return model;
});

builder.Services.AddSingleton<PredictionEngine<MatchTrainingSample, MatchPredictionOutput>>(sp =>
{
    var mlContext = new MLContext();
    var model = sp.GetRequiredService<ITransformer>();
    return mlContext.Model.CreatePredictionEngine<MatchTrainingSample, MatchPredictionOutput>(model);
});


builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.LogoutPath = "/Identity/Account/Logout";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});
builder.Services.AddScoped<INguoidungreponsitory, EFNguoiDungreponsitory>();
builder.Services.AddScoped<IGiaiDaureponsitory, MOMOService>();
builder.Services.AddScoped<ILoaiHinhreponsitory, EFLoaiHinheponsitory>();
builder.Services.AddScoped<IKetquareponsitory, EFKetquareponsitory>();
builder.Services.AddScoped<ITranDaureponsitory, EFTrandaureponsitory>();
builder.Services.Configure<MomoOptionModel>(builder.Configuration.GetSection("MomoAPI"));
builder.Services.AddScoped<IImageUploadService, ImageUploadService>();
builder.Services.AddScoped<IRankingService, EFRankingService>();
builder.Services.AddScoped<IMatchPredictionService, EFMatchPredictionService>();
builder.Services.AddScoped<IMatchCreationService, MatchCreationService>();
builder.Services.AddScoped<IBracketPreviewService, BracketPreviewService>();
builder.Services.AddScoped<IBracketGenerationService, BracketGenerationService>();
builder.Services.AddScoped<IBracketProgressionService, BracketProgressionService>();
builder.Services.AddScoped<IMomoService, MomoService>();
builder.Services.AddHostedService<TournamentStatusBackgroundService>();



builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("QLTAPVO")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddDefaultUI()
    .AddDefaultTokenProviders()
    .AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddRazorPages();
builder.Services.AddScoped<IVnPayService, VnPayService>();
var app = builder.Build();

// Seed data
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var role in new[] { SD.Role_Customer, SD.Role_Admin, SD.Role_Employee })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var adminEmail = app.Configuration["SeedAdmin:Email"];
        var adminPassword = app.Configuration["SeedAdmin:Password"];
        if (!app.Environment.IsDevelopment() || string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            app.Logger.LogInformation("Skipping admin seeding. Development and both SeedAdmin settings are required.");
        }
        else if (await userManager.FindByEmailAsync(adminEmail) == null)
        {
            var admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                Fullname = "Administrator",
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(admin, SD.Role_Admin);
            }
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while seeding the database.");
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();


app.MapControllerRoute(
    name: "Areas",
    pattern: "{area:exists}/{controller=TrangQL}/{action=Index}/{id?}");


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");


app.Run();
