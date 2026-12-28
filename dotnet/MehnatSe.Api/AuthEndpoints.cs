
/// <summary>
/// Request body for POST /api/login.php.
/// </summary>
public sealed class AdminLoginRequest
{
    /// <summary>Registered admin email address.</summary>
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Admin account password.</summary>
    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;
}

using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

static class AuthEndpoints
{
    public static void Map(WebApplication app, IConfiguration config)
    {
        app.MapPost("/api/auth/register.php", Register).Accepts<RegisterBody>("application/json").Accepts<RegisterBody>("application/x-www-form-urlencoded");
        app.MapPost("/api/auth/userlogin.php", Login).Accepts<UserLoginBody>("application/json").Accepts<UserLoginBody>("application/x-www-form-urlencoded");
        app.MapPost("/api/login.php", AdminLogin)
            .Accepts<AdminLoginForm>("application/x-www-form-urlencoded")
            .Produces(StatusCodes.Status200OK)
            .WithSummary("Admin login")
            .WithDescription("Send a JSON body containing email and password. The endpoint also continues to accept form-urlencoded and multipart form submissions for legacy clients.");
        app.MapPost("/api/auth/userlogout.php", async (HttpContext ctx) =>
        {
            var user = await RequireUser(ctx, config);
            if (user is null) return Results.Json(new { success = false, message = "Unauthorized" }, statusCode: 401);
            await using var db = await Db.OpenAsync();
            await using var cmd = new SqlCommand("UPDATE dbo.userregister SET session_version=session_version+1, updated_at=SYSUTCDATETIME() WHERE id=@id", db);
            Db.Add(cmd, "@id", user.Value.Id);
            await cmd.ExecuteNonQueryAsync();
            return Results.Ok(new { success = true, message = "Logout successful" });
        });
        app.MapGet("/api/auth/profile.php", async (HttpContext ctx) =>
        {
            var user = await RequireUser(ctx, config);
            if (user is null) return Results.Json(new { success = false, message = "Unauthorized" }, statusCode: 401);
            await using var db = await Db.OpenAsync();
            await using var cmd = new SqlCommand("SELECT id,name,email,mobile,user_type FROM dbo.userregister WHERE id=@id AND status=1", db);
            Db.Add(cmd, "@id", user.Value.Id);
            var row = await Db.Row(cmd);
            return row is null ? Results.NotFound(new { success = false, message = "User not found" })
                : Results.Ok(new { success = true, message = "Profile loaded", user = row });
        });
    }

    private static async Task<IResult> AdminLogin(HttpRequest request)
    {
        string email, password;
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync();
            email = form["email"].ToString().Trim();
            password = form["password"].ToString();
        }
        else
        {
            using var json = await Db.Json(request);
            email = Db.S(json.RootElement, "email").Trim();
            password = Db.S(json.RootElement, "password");
        }
        if (email.Length == 0 || password.Length == 0)
            return Results.Ok(new { status = false, message = "Email and Password are required", data = Array.Empty<object>() });
        try
        {
            await using var db = await Db.OpenAsync();
            await using var cmd = new SqlCommand("SELECT TOP (1) id,email,password FROM dbo.login WHERE email=@email", db);
            Db.Add(cmd, "@email", email);
            var row = await Db.Row(cmd);
            if (row is null) return Results.Ok(new { status = false, message = "User not found", data = Array.Empty<object>() });
            var stored = Convert.ToString(row["password"]) ?? "";
            var isBcryptHash = stored.StartsWith("$2", StringComparison.Ordinal);
            var valid = false;

            if (isBcryptHash)
            {
                try { valid = BCrypt.Net.BCrypt.Verify(password, stored); }
                catch (BCrypt.Net.SaltParseException) { valid = false; }
            }
            else
            {
                // One-time compatibility path for existing legacy plaintext passwords.
                // On a successful login, immediately replace the plaintext value with a BCrypt hash.
                valid = string.Equals(password, stored, StringComparison.Ordinal);
                if (valid)
                {
                    var hash = BCrypt.Net.BCrypt.HashPassword(password);
                    await using var migrate = new SqlCommand(
                        "UPDATE dbo.login SET password=@password WHERE id=@id AND password=@oldPassword", db);
                    Db.Add(migrate, "@password", hash);
                    Db.Add(migrate, "@id", row["id"]);
                    Db.Add(migrate, "@oldPassword", stored);
                    await migrate.ExecuteNonQueryAsync();
                }
            }

            if (!valid) return Results.Ok(new { status = false, message = "Invalid password", data = Array.Empty<object>() });
            return Results.Ok(new { status = true, message = "Login successful", data = new { id = row["id"], email = row["email"] } });
        }
        catch (Exception ex) { return Db.Error(Db.Logger!, ex, "Admin login failed"); }
    }

    private static async Task<IResult> Register(HttpRequest request, IConfiguration config)
    {
        using var json = await Db.Json(request);
        var name = Db.S(json.RootElement, "name").Trim();
        var email = Db.S(json.RootElement, "email").Trim().ToLowerInvariant();
        var mobile = Db.S(json.RootElement, "mobile").Trim();
        var password = Db.S(json.RootElement, "password");
        if (name.Length < 2 || !email.Contains('@') ||
            !System.Text.RegularExpressions.Regex.IsMatch(mobile, "^[6-9][0-9]{9}$") || password.Length < 6)
            return Results.BadRequest(new { success = false, message = "Please provide valid registration details" });
        try
        {
            await using var db = await Db.OpenAsync();
            await using (var check = new SqlCommand("SELECT TOP (1) id FROM dbo.userregister WHERE email=@email OR mobile=@mobile", db))
            {
                Db.Add(check, "@email", email); Db.Add(check, "@mobile", mobile);
                if (await check.ExecuteScalarAsync() is not null)
                    return Results.Conflict(new { success = false, message = "Email or mobile already registered" });
            }
            var hash = BCrypt.Net.BCrypt.HashPassword(password);
            await using var insert = new SqlCommand(@"INSERT INTO dbo.userregister(name,email,mobile,password,status,session_version,user_type,created_at,updated_at)
                OUTPUT INSERTED.id VALUES(@name,@email,@mobile,@password,1,1,N'student',SYSUTCDATETIME(),SYSUTCDATETIME())", db);
            Db.Add(insert, "@name", name); Db.Add(insert, "@email", email); Db.Add(insert, "@mobile", mobile); Db.Add(insert, "@password", hash);
            var id = Convert.ToInt32(await insert.ExecuteScalarAsync());
            var token = CreateToken(id, "student", 1, config);
            return Results.Json(new { success = true, message = "Registration successful", token,
                user = new { id, name, email, mobile, user_type = "student" } }, statusCode: 201);
        }
        catch (Exception ex) { return Db.Error(Db.Logger!, ex, "Registration failed"); }
    }

    private static async Task<IResult> Login(HttpRequest request, IConfiguration config)
    {
        using var json = await Db.Json(request);
        var identifier = Db.S(json.RootElement, "identifier", Db.S(json.RootElement, "login")).Trim();
        var password = Db.S(json.RootElement, "password");
        if (identifier.Length == 0 || password.Length == 0)
            return Results.BadRequest(new { success = false, message = "Email/mobile and password are required" });
        try
        {
            await using var db = await Db.OpenAsync();
            await using var cmd = new SqlCommand(@"SELECT TOP (1) id,name,email,mobile,password,status,session_version,user_type
                FROM dbo.userregister WHERE email=@identifier OR mobile=@identifier", db);
            Db.Add(cmd, "@identifier", identifier);
            var row = await Db.Row(cmd);
            if (row is null) return Results.Json(new { success = false, message = "Invalid email/mobile or password" }, statusCode: 401);
            if (Convert.ToInt32(row["status"]) != 1) return Results.Json(new { success = false, message = "Your account is inactive" }, statusCode: 403);
            var hash = Convert.ToString(row["password"]) ?? "";
            if (!BCrypt.Net.BCrypt.Verify(password, hash))
                return Results.Json(new { success = false, message = "Invalid email/mobile or password" }, statusCode: 401);
            var role = Convert.ToString(row["user_type"]) ?? "student";
            if (role is not ("student" or "teacher")) return Results.Json(new { success = false, message = "Invalid user role" }, statusCode: 403);
            var id = Convert.ToInt32(row["id"]);
            await using var tx = (SqlTransaction)await db.BeginTransactionAsync(IsolationLevel.Serializable);
            await using var update = new SqlCommand(@"UPDATE dbo.userregister SET session_version=session_version+1, updated_at=SYSUTCDATETIME()
                OUTPUT INSERTED.session_version WHERE id=@id AND status=1", db, tx);
            Db.Add(update, "@id", id);
            var next = await update.ExecuteScalarAsync();
            if (next is null) { await tx.RollbackAsync(); return Results.Json(new { success = false, message = "Login failed" }, statusCode: 401); }
            await tx.CommitAsync();
            var version = Convert.ToInt32(next);
            return Results.Ok(new { success = true, message = "Login successful", token = CreateToken(id, role, version, config),
                user = new { id, name = row["name"], email = row["email"], mobile = row["mobile"], user_type = role } });
        }
        catch (Exception ex) { return Db.Error(Db.Logger!, ex, "Login failed"); }
    }

    public static string CreateToken(int id, string role, int version, IConfiguration config)
    {
        var secret = Db.Config(config, "Jwt:Secret", "MEHNATSE_JWT_SECRET");
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException("Configure Jwt:Secret (minimum 32 bytes) on the server.");
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
        var head = B64(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\",\"typ\":\"SESSION\"}"));
        var payload = B64(JsonSerializer.SerializeToUtf8Bytes(new { user_id=id, user_type=role, session_version=version,
            iat=DateTimeOffset.UtcNow.ToUnixTimeSeconds(), exp=DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds() }));
        var body = head + "." + payload;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return body + "." + B64(hmac.ComputeHash(Encoding.UTF8.GetBytes(body)));
    }

    public static async Task<(int Id, string Role)?> RequireUser(HttpContext ctx, IConfiguration config)
    {
        var header = ctx.Request.Headers["Authorization"].ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var parts = header[7..].Split('.');
        if (parts.Length != 3) return null;
        var secret = Db.Config(config, "Jwt:Secret", "MEHNATSE_JWT_SECRET");
        if (string.IsNullOrWhiteSpace(secret)) return null;
        static byte[] Decode(string s) { s=s.Replace('-','+').Replace('_','/'); s+=new string('=',(4-s.Length%4)%4); return Convert.FromBase64String(s); }
        try
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var expected = hmac.ComputeHash(Encoding.UTF8.GetBytes(parts[0]+"."+parts[1]));
            if (!CryptographicOperations.FixedTimeEquals(expected, Decode(parts[2]))) return null;
            using var payload = JsonDocument.Parse(Decode(parts[1]));
            var p = payload.RootElement;
            var id = p.GetProperty("user_id").GetInt32();
            var version = p.GetProperty("session_version").GetInt32();
            var role = p.GetProperty("user_type").GetString() ?? "student";
            if (p.GetProperty("exp").GetInt64() <= DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return null;
            await using var db = await Db.OpenAsync();
            await using var cmd = new SqlCommand("SELECT session_version,status,user_type FROM dbo.userregister WHERE id=@id", db);
            Db.Add(cmd, "@id", id);
            var row = await Db.Row(cmd);
            if (row is null || Convert.ToInt32(row["status"]) != 1 ||
                Convert.ToInt32(row["session_version"]) != version ||
                !string.Equals(Convert.ToString(row["user_type"]), role, StringComparison.OrdinalIgnoreCase)) return null;
            return (id, role);
        }
        catch { return null; }
    }
}
