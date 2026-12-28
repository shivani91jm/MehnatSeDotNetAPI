using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;

static class Db
{
    public static string ConnectionString { get; set; } = "";
    public static ILogger? Logger { get; set; }
    public static SqlConnection Open()
    {
        var c = new SqlConnection(ConnectionString);
        c.Open();
        return c;
    }
    public static async Task<SqlConnection> OpenAsync()
    {
        var c = new SqlConnection(ConnectionString);
        await c.OpenAsync();
        return c;
    }
    public static void Add(SqlCommand cmd, string name, object? value)
        => cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
    public static async Task<List<Dictionary<string, object?>>> Rows(SqlCommand cmd)
    {
        var result = new List<Dictionary<string, object?>>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
            result.Add(row);
        }
        return result;
    }
    public static async Task<Dictionary<string, object?>?> Row(SqlCommand cmd)
        => (await Rows(cmd)).FirstOrDefault();
    public static async Task<int> Exec(SqlCommand cmd) => await cmd.ExecuteNonQueryAsync();
    public static async Task<object?> Scalar(SqlCommand cmd) => await cmd.ExecuteScalarAsync();
    public static object? Get(IFormCollection form, string key, object? fallback = null)
        => form.TryGetValue(key, out var v) && !StringValuesIsEmpty(v) ? v.ToString() : fallback;
    private static bool StringValuesIsEmpty(Microsoft.Extensions.Primitives.StringValues v) => string.IsNullOrWhiteSpace(v.ToString());
    public static async Task<JsonDocument> Json(HttpRequest request)
    {
        try { return await JsonDocument.ParseAsync(request.Body); }
        catch { return JsonDocument.Parse("{}"); }
    }
    public static async Task<JsonDocument> RequestJson(HttpRequest request)
    {
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync();
            var values = form.ToDictionary(x => x.Key, x => (object?)x.Value.ToString(), StringComparer.OrdinalIgnoreCase);
            return JsonDocument.Parse(JsonSerializer.Serialize(values));
        }
        return await Json(request);
    }
    public static string S(JsonElement e, string name, string fallback = "")
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v.ToString() : fallback;
    public static int I(JsonElement e, string name, int fallback = 0)
        => int.TryParse(S(e, name), out var n) ? n : fallback;
    public static List<int> IntList(JsonElement e, string name)
    {
        var list = new List<int>();
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array)
            foreach (var x in a.EnumerateArray()) if (x.TryGetInt32(out var n) && n > 0) list.Add(n);
        return list;
    }
    public static IResult Error(ILogger logger, Exception ex, string message)
    {
        logger.LogError(ex, "{Message}", message);
        return Results.Json(new { success = false, message }, statusCode: 500);
    }
    public static string? Config(IConfiguration c, string key, string? env = null)
    {
        var value = c[key];
        if (!string.IsNullOrWhiteSpace(value)) return value;
        return env is null ? null : Environment.GetEnvironmentVariable(env);
    }
    public static async Task<string?> SaveUpload(IFormFile? file, string folder, string[] extensions, long maxBytes = 10 * 1024 * 1024)
    {
        if (file is null || file.Length == 0) return null;
        if (file.Length > maxBytes) throw new InvalidOperationException("Uploaded file is too large.");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!extensions.Contains(ext)) throw new InvalidOperationException("Unsupported file type.");
        var root = Path.Combine(AppContext.BaseDirectory, "wwwroot", folder.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(root);
        var name = Guid.NewGuid().ToString("N") + ext;
        await using var stream = File.Create(Path.Combine(root, name));
        await file.CopyToAsync(stream);
        return folder.TrimEnd('/') + "/" + name;
    }
}
