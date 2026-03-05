using System.Net;
using System.Text;

namespace ServerProg_Lab2;

internal static class Program
{
    private static readonly string WebRoot =
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"));

    private static readonly string LogFile =
        Path.Combine(Directory.GetCurrentDirectory(), "requests.log");

    public static async Task Main()
    {
        string prefix = "http://localhost:8080/";

        using var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();

        Console.WriteLine($"Listening on {prefix}");
        Console.WriteLine($"WebRoot: {WebRoot}");

        while (listener.IsListening)
        {
            HttpListenerContext context = await listener.GetContextAsync();

            string rawUrl = context.Request.RawUrl ?? "/";
            string ip = context.Request.RemoteEndPoint?.Address.ToString() ?? "unknown";

            int statusCode = await ProcessResponseAsync(context);

            AppendLog(DateTimeOffset.Now, ip, rawUrl, statusCode);
        }
    }

    private static async Task<int> ProcessResponseAsync(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            if (!string.Equals(request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                return await WriteTextResponseAsync(response, 405, "Only GET is supported.\n");
            }

            string rawUrl = request.RawUrl ?? "/";

            if (rawUrl.Contains("?"))
            {
                return await WriteTextResponseAsync(response, 400, "Bad Request: query parameters are not allowed.\n");
            }

            if (rawUrl == "/")
                rawUrl = "/index.html";

            string relativePath = Uri.UnescapeDataString(rawUrl.TrimStart('/'))
                .Replace('/', Path.DirectorySeparatorChar);

            string fullPath = Path.GetFullPath(Path.Combine(WebRoot, relativePath));

            if (!fullPath.StartsWith(WebRoot, StringComparison.OrdinalIgnoreCase))
            {
                return await WriteTextResponseAsync(response, 403, "Forbidden.\n");
            }

            if (!File.Exists(fullPath))
            {
                return await WriteTextResponseAsync(response, 404, "Not Found.\n");
            }

            response.StatusCode = 200;
            response.ContentType = GetContentType(fullPath);

            FileInfo fi = new FileInfo(fullPath);
            response.ContentLength64 = fi.Length;

            await using (FileStream fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                await fs.CopyToAsync(response.OutputStream);
            }

            response.Close();
            return 200;
        }
        catch
        {
            return await WriteTextResponseAsync(response, 500, "Internal Server Error.\n");
        }
    }

    private static async Task<int> WriteTextResponseAsync(HttpListenerResponse response, int statusCode, string message)
    {
        response.StatusCode = statusCode;

        byte[] buffer = Encoding.UTF8.GetBytes(message);
        response.ContentType = "text/plain; charset=utf-8";
        response.ContentLength64 = buffer.Length;

        await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
        response.Close();

        return statusCode;
    }

    private static void AppendLog(DateTimeOffset timestamp, string ip, string path, int statusCode)
    {
        string line = $"{timestamp:O}\t{ip}\t{path}\t{statusCode}";
        File.AppendAllText(LogFile, line + Environment.NewLine, Encoding.UTF8);
    }

    private static string GetContentType(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".html" or ".htm" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".txt" => "text/plain; charset=utf-8",
            ".png" => "image/png",
            _ => "application/octet-stream"
        };
    }
}