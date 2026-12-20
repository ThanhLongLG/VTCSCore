using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using System.Text;
using BaoCaoDACS.Areas.Admin.Controllers;
using BaoCaoDACS.Areas.Admin.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.ViewFeatures.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

var currentEnd = new DateTime(2026, 6, 1);
if (RegistrationRules.CanRegister(false, null, null) != null)
    throw new InvalidOperationException("Registration without a current tournament should be allowed.");
if (RegistrationRules.CanRegister(true, null, currentEnd) !=
    "Bạn đang tham gia một giải đang diễn ra. Vui lòng đợi giải đó kết thúc trước khi đăng ký giải khác.")
    throw new InvalidOperationException("Missing current end date should block registration.");
if (RegistrationRules.CanRegister(true, currentEnd, null) !=
    "Giải đăng ký chưa có ngày bắt đầu. Không thể đăng ký tại thời điểm này.")
    throw new InvalidOperationException("Missing target start date should block registration.");
if (RegistrationRules.CanRegister(true, currentEnd, currentEnd.AddDays(1)) != null)
    throw new InvalidOperationException("Registration after the current tournament should be allowed.");
if (RegistrationRules.CanRegister(true, currentEnd, currentEnd) !=
    "Bạn đang tham gia một giải đấu khác và chưa kết thúc. Chỉ có thể đăng ký giải có thời gian bắt đầu sau khi giải hiện tại kết thúc.")
    throw new InvalidOperationException("Overlapping tournaments should block registration.");

var numbers = Enumerable.Range(1, 23).AsQueryable();
var last = numbers.PageQuery(3, 10, numbers.Count());
if (!last.Query.SequenceEqual(new[] { 21, 22, 23 }) ||
    numbers.PageQuery(0, 0, numbers.Count()).Query.Single() != 1 ||
    numbers.PageQuery(int.MaxValue, 101, numbers.Count()).PageSize != 100 ||
    numbers.PageQuery(int.MaxValue, 10, numbers.Count()).Page != 3 ||
    numbers.Take(0).PageQuery(1, 10, 0).Query.Any())
{
    throw new InvalidOperationException("Paging bounds or page contents are incorrect.");
}

await ImageUploadTests.Validate_and_save_png();
var tests = new NewsUploadTests();
await tests.Create_rejects_a_non_image_payload_disguised_as_jpeg();
await tests.Create_does_not_reject_a_valid_png_upload();
Console.WriteLine("News upload tests passed.");

internal static class ImageUploadTests
{
    public static async Task Validate_and_save_png()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), "BaoCaoDACS.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(webRoot);
        try
        {
            var service = new ImageUploadService(new TestWebHostEnvironment(webRoot));
            using var text = new MemoryStream(Encoding.UTF8.GetBytes("not an image"));
            var fake = new FormFile(text, 0, text.Length, "image", "fake.png");
            if (service.Validate(fake, required: true) == null)
                throw new Exception("Text disguised as PNG was accepted.");

            using var png = new MemoryStream(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLxAAAAAElFTkSuQmCC"));
            var image = new FormFile(png, 0, png.Length, "image", "../evil.png");
            if (service.Validate(image, required: true) is string error)
                throw new Exception(error);

            var url = await service.SaveAsync(image, string.Empty);
            var name = Path.GetFileName(url);
            if (url != "/images/" + name || Path.GetExtension(name) != ".png" ||
                !Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _) ||
                !File.Exists(Path.Combine(webRoot, "images", name)) || File.Exists(Path.Combine(webRoot, "evil.png")))
                throw new Exception("Expected a GUID-named PNG inside the images folder.");
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }
}

internal sealed class NewsUploadTests
{
    public async Task Create_rejects_a_non_image_payload_disguised_as_jpeg()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), "BaoCaoDACS.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(webRoot);

        try
        {
            await using var payload = new MemoryStream(Encoding.UTF8.GetBytes("not an image"));
            var image = new FormFile(payload, 0, payload.Length, "ImageFile", "disguised.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            };
            await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
            var env = new TestWebHostEnvironment(webRoot);
            var controller = new NewsController(
                context,
                env,
                NullLogger<NewsController>.Instance,
                new ImageUploadService(env));

            var result = await controller.Create(new NewsFormViewModel
            {
                Title = "Bản tin",
                Content = "Nội dung",
                ImageFile = image
            });

            if (result is not ViewResult ||
                !controller.ModelState.TryGetValue(nameof(NewsFormViewModel.ImageFile), out var state) ||
                state.Errors.Count == 0)
            {
                throw new InvalidOperationException("A payload that is not an image must be rejected before it is saved.");
            }
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }

    public async Task Create_does_not_reject_a_valid_png_upload()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), "BaoCaoDACS.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(webRoot);

        try
        {
            var pngBytes = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLxAAAAAElFTkSuQmCC");
            await using var payload = new MemoryStream(pngBytes);
            var image = new FormFile(payload, 0, payload.Length, "ImageFile", "news.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/png"
            };
            var env = new TestWebHostEnvironment(webRoot);
            var controller = new NewsController(
                new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options),
                env,
                NullLogger<NewsController>.Instance,
                new ImageUploadService(env))
            {
                TempData = new TempDataDictionary(new DefaultHttpContext(), new TestTempDataProvider())
            };

            var result = await controller.Create(new NewsFormViewModel
            {
                Title = "Bản tin hợp lệ",
                Content = "Nội dung",
                ImageFile = image
            });

            if (controller.ModelState.TryGetValue(nameof(NewsFormViewModel.ImageFile), out var state) &&
                state.Errors.Count != 0)
            {
                throw new InvalidOperationException("A valid PNG upload must not be rejected by image validation.");
            }
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }
}

internal sealed class TestWebHostEnvironment(string webRoot) : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "BaoCaoDACS.Tests";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = webRoot;
    public string EnvironmentName { get; set; } = "Testing";
    public string ContentRootPath { get; set; } = webRoot;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class TestTempDataProvider : ITempDataProvider
{
    public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

    public void SaveTempData(HttpContext context, IDictionary<string, object> values)
    {
    }
}
