using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Jeopardy.Server.Hosting;

public static class PrecompressedClientFiles
{
    private const string GzipSuffix = ".gz";

    /// <summary>
    /// Serve the gzip copy that the build wrote next to a client file to browsers that accept gzip. 
    /// Call before MapNetWasmUI, which serves the files themselves.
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
            if (AcceptsGzip(context.Request) && files.GetFileInfo(context.Request.Path + GzipSuffix).Exists)
            {
                context.Request.Path += GzipSuffix;
            }

            return next(context);
        });

        // Response compression leaves these alone because they already have a Content-Encoding.
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            ContentTypeProvider = new GzipCopyContentTypes(contentTypes),
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                headers.ContentEncoding = "gzip";
                headers.Vary = "Accept-Encoding";
                headers.CacheControl = "no-cache";
            },
        });
    }

    private static bool AcceptsGzip(HttpRequest request) =>
        request.GetTypedHeaders().AcceptEncoding.Any(encoding =>
            encoding.Value.Equals("gzip", StringComparison.OrdinalIgnoreCase) && encoding.Quality is not 0);

    /// <summary>
    /// Content types of gzip copies. 
    /// There's no type for any other file so static files pass the other client files on to MapNetWasmUI.
    /// </summary>
    private sealed class GzipCopyContentTypes(IContentTypeProvider original) : IContentTypeProvider
    {
        public bool TryGetContentType(string subpath, [MaybeNullWhen(false)] out string contentType)
        {
            contentType = null;
            return subpath.EndsWith(GzipSuffix, StringComparison.Ordinal)
                && original.TryGetContentType(subpath[..^GzipSuffix.Length], out contentType);
        }
    }
}
