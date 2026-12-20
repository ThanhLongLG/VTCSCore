using BaoCaoDACS.Models;
using BaoCaoDACS.Services;
using System.Text;
using BaoCaoDACS.Areas.Admin.Controllers;
using BaoCaoDACS.Areas.Admin.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using BaoCaoDACS.Tests.TestSupport;

namespace BaoCaoDACS.Tests.Unit;

public class ImageUploadTests
{
    [Fact]
    public async Task Validate_and_save_png()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), "BaoCaoDACS.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(webRoot);
        try
        {
            var service = new ImageUploadService(new TestWebHostEnvironment(webRoot));
            using var text = new MemoryStream(Encoding.UTF8.GetBytes("not an image"));
            var fake = new FormFile(text, 0, text.Length, "image", "fake.png");
            Assert.NotNull(service.Validate(fake, required: true));

            using var png = new MemoryStream(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLxAAAAAElFTkSuQmCC"));
            var image = new FormFile(png, 0, png.Length, "image", "../evil.png");
            Assert.Null(service.Validate(image, required: true));

            var url = await service.SaveAsync(image, string.Empty);
            var name = Path.GetFileName(url);
            Assert.Equal("/images/" + name, url);
            Assert.Equal(".png", Path.GetExtension(name));
            Assert.True(Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _));
            Assert.True(File.Exists(Path.Combine(webRoot, "images", name)));
            Assert.False(File.Exists(Path.Combine(webRoot, "evil.png")));
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }
}

public sealed class NewsUploadTests
{
    [Fact]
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
            await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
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

            Assert.IsType<ViewResult>(result);
            Assert.True(controller.ModelState.TryGetValue(nameof(NewsFormViewModel.ImageFile), out var state));
            Assert.NotEmpty(state.Errors);
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }

    [Fact]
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
            await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var controller = new NewsController(
                context,
                env,
                NullLogger<NewsController>.Instance,
                new ImageUploadService(env))
            {
                TempData = new TempDataDictionary(new DefaultHttpContext(), new TestTempDataProvider())
            };

            await controller.Create(new NewsFormViewModel
            {
                Title = "Bản tin hợp lệ",
                Content = "Nội dung",
                ImageFile = image
            });

            if (controller.ModelState.TryGetValue(nameof(NewsFormViewModel.ImageFile), out var state))
                Assert.Empty(state.Errors);
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }
}
