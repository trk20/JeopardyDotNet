// Writes a gzip copy of each file given, next to it with ".gz" added, at the highest compression level.
// The server's build runs it on the client's files: dotnet run --file tools/GzipCompress.cs -- <files>
using System.IO.Compression;

Parallel.ForEach(args, path =>
{
    using var input = File.OpenRead(path);
    using var output = File.Create(path + ".gz");
    using var gzip = new GZipStream(output, CompressionLevel.SmallestSize);
    input.CopyTo(gzip);
});
