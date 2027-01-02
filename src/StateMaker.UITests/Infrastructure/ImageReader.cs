using System.Text.Json;
using Microsoft.Playwright;

namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// The size of an image in pixels, whether every part of it has the same color, and whether its
/// four corners are white.
/// </summary>
public sealed record ImageFacts(int Width, int Height, bool IsBlank, bool HasWhiteCorners);

/// <summary>Reads image files with the browser, so that the tests need no library for them.</summary>
public sealed class ImageReader
{
    // Large images are made smaller before the colors are compared. Lines get thinner and paler,
    // but do not disappear.
    private const string Script = """
        async (base64) => {
          const image = new Image();
          image.src = 'data:image/jpeg;base64,' + base64;
          await image.decode();
          const scale = Math.min(1, 1500 / Math.max(image.naturalWidth, image.naturalHeight));
          const canvas = document.createElement('canvas');
          canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
          canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
          const context = canvas.getContext('2d');
          context.drawImage(image, 0, 0, canvas.width, canvas.height);
          const data = context.getImageData(0, 0, canvas.width, canvas.height).data;
          // A JPG does not keep colors exactly, so small differences do not count.
          const isBlank = data.every((value, i) => Math.abs(value - data[i % 4]) <= 16);
          const last = data.length - 4;
          const rowEnd = (canvas.width - 1) * 4;
          const hasWhiteCorners = [0, rowEnd, last - rowEnd, last]
            .every((start) => [0, 1, 2].every((i) => data[start + i] >= 239));
          return JSON.stringify({ width: image.naturalWidth, height: image.naturalHeight, isBlank, hasWhiteCorners });
        }
        """;

    private const string DarkestScript = """
        async (base64) => {
          const image = new Image();
          image.src = 'data:image/jpeg;base64,' + base64;
          await image.decode();
          const canvas = document.createElement('canvas');
          canvas.width = image.naturalWidth;
          canvas.height = image.naturalHeight;
          const context = canvas.getContext('2d');
          context.drawImage(image, 0, 0);
          const data = context.getImageData(0, 0, canvas.width, canvas.height).data;
          let darkest = 255;
          for (let i = 0; i < data.length; i += 4) {
            darkest = Math.min(darkest, Math.round((data[i] + data[i + 1] + data[i + 2]) / 3));
          }
          return darkest;
        }
        """;

    private readonly IBrowserContext _context;

    public ImageReader(IBrowserContext context) => _context = context;

    /// <summary>Reads a JPG file. Throws <see cref="PlaywrightException"/> if it is not an image.</summary>
    public async Task<ImageFacts> ReadJpgAsync(string path) => await ReadJpgAsync(await File.ReadAllBytesAsync(path));

    /// <summary>Reads a picture, as <see cref="ReadJpgAsync(string)"/> does.</summary>
    public async Task<ImageFacts> ReadJpgAsync(byte[] jpg) =>
        JsonSerializer.Deserialize<ImageFacts>(await RunAsync<string>(Script, jpg), JsonSerializerOptions.Web)!;

    /// <summary>The brightness of the darkest pixel, from 0 (black) to 255 (white). A blurry line is paler than a sharp one.</summary>
    public Task<int> ReadDarkestAsync(byte[] jpg) => RunAsync<int>(DarkestScript, jpg);

    private async Task<T> RunAsync<T>(string script, byte[] jpg)
    {
        var base64 = Convert.ToBase64String(jpg);
        // A page of its own, so that the viewer's page is not touched.
        var page = await _context.NewPageAsync();
        try
        {
            return await page.EvaluateAsync<T>(script, base64);
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
