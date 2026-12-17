// Writes a Brotli copy of each file given, next to it with ".br" added, at the highest quality.
// The server's build runs it on the client's files: dotnet run --file tools/BrotliCompress.cs -- <files>
using System.IO.Compression;

Parallel.ForEach(args, path =>
{
    using var input = File.OpenRead(path);
    using var output = File.Create(path + ".br");
    using var brotli = new BrotliStream(output, new BrotliCompressionOptions { Quality = 11 });
    input.CopyTo(brotli);
});
