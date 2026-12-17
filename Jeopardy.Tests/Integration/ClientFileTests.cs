using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using Shouldly;

namespace Jeopardy.Tests.Integration;

public class ClientFileTests
{
    [Test]
    public async Task Brotli_copy_of_a_client_file_goes_to_browsers_that_accept_brotli_and_the_file_itself_to_the_rest()
    {
        const string css = "body { color: red; }";
        var path = Path.Combine(AppContext.BaseDirectory, "client", "brotli-test.css");
        var brotli = Compress(css);
        await File.WriteAllTextAsync(path, css);
        await File.WriteAllBytesAsync(path + ".br", brotli);
        try
        {
            await using var app = new GameServerFactory();
            using var client = app.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Get, "/brotli-test.css");
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
            using var compressed = await client.SendAsync(request);
            compressed.Content.Headers.ContentEncoding.ShouldBe(["br"]);
            compressed.Content.Headers.ContentType!.MediaType.ShouldBe("text/css");
            (await compressed.Content.ReadAsByteArrayAsync()).ShouldBe(brotli);

            using var plain = await client.GetAsync("/brotli-test.css");
            plain.Content.Headers.ContentEncoding.ShouldBeEmpty();
            (await plain.Content.ReadAsStringAsync()).ShouldBe(css);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".br");
        }
    }

    private static byte[] Compress(string text)
    {
        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.SmallestSize))
        {
            brotli.Write(Encoding.UTF8.GetBytes(text));
        }

        return output.ToArray();
    }
}
