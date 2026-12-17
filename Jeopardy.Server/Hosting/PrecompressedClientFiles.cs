using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Jeopardy.Server.Hosting;

public static class PrecompressedClientFiles
{
    private const string BrotliSuffix = ".br";

    /// <summary>
    /// Serve the Brotli copy that the build wrote next to a client file to browsers that accept Brotli. Call it before
    /// MapNetWasmUI, which serves the files themselves.
    /// </summary>
    public static void UsePrecompressedClientFiles(this WebApplication app, string clientPath = "client")
    {
        var files = new PhysicalFileProvider(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, clientPath)));
        var contentTypes = new FileExtensionContentTypeProvider
        {
            Mappings =
            {
                [".mjs"] = "text/javascript",
                [".wasm"] = "application/wasm",
                [".type-symbols"] = "application/octet-stream",
            },
        };

        app.Use((context, next) =>
        {
            if (AcceptsBrotli(context.Request) && files.GetFileInfo(context.Request.Path + BrotliSuffix).Exists)
            {
                context.Request.Path += BrotliSuffix;
            }

            return next(context);
        });

        // Response compression leaves these alone because they already have a Content-Encoding.
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            ContentTypeProvider = new BrotliCopyContentTypes(contentTypes),
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                headers.ContentEncoding = "br";
                headers.Vary = "Accept-Encoding";
                headers.CacheControl = "no-cache";
            },
        });
    }

    private static bool AcceptsBrotli(HttpRequest request) =>
        request.GetTypedHeaders().AcceptEncoding.Any(encoding =>
            encoding.Value.Equals("br", StringComparison.OrdinalIgnoreCase) && encoding.Quality is not 0);

    /// <summary>
    /// Content types of Brotli copies, which are those of the files they were made from. There's no type for any other
    /// file, so static files passes the other client files on to MapNetWasmUI.
    /// </summary>
    private sealed class BrotliCopyContentTypes(IContentTypeProvider original) : IContentTypeProvider
    {
        public bool TryGetContentType(string subpath, [MaybeNullWhen(false)] out string contentType)
        {
            contentType = null;
            return subpath.EndsWith(BrotliSuffix, StringComparison.Ordinal)
                && original.TryGetContentType(subpath[..^BrotliSuffix.Length], out contentType);
        }
    }
}
