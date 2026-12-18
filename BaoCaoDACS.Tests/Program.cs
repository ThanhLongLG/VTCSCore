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

var tests = new NewsUploadTests();
await tests.Create_rejects_a_non_image_payload_disguised_as_jpeg();
await tests.Create_does_not_reject_a_valid_png_upload();
Console.WriteLine("News upload tests passed.");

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
            var controller = new NewsController(
                context,
                new TestWebHostEnvironment(webRoot),
                NullLogger<NewsController>.Instance);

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
            var controller = new NewsController(
                new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options),
                new TestWebHostEnvironment(webRoot),
                NullLogger<NewsController>.Instance)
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
