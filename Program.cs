using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var activeTokens = new ConcurrentDictionary<ulong, TokenData>();
const string SECRET_KEY = "dipip ebal vse devblogi kak sami topovi koder";

app.MapPost("/api/get-play-token", (PlayTokenRequest request) =>
{
    if (request.Steamid == 0)
        return Results.BadRequest(new { error = "Invalid SteamID" });

    string token = GenerateToken(request.Steamid);
    var tokenData = new TokenData
    {
        Token = token,
        SteamId = request.Steamid,
        ExpiresAt = DateTime.UtcNow.AddMinutes(5),
        Used = false
    };
    activeTokens[request.Steamid] = tokenData;
    CleanupExpiredTokens();
    return Results.Ok(new { token });
});

app.MapPost("/api/verify-token", (VerifyTokenRequest request) =>
{
    if (request.Steamid == 0 || string.IsNullOrEmpty(request.Token))
        return Results.Json(new { valid = false }, statusCode: 401);

    if (!activeTokens.TryGetValue(request.Steamid, out var tokenData))
        return Results.Json(new { valid = false, reason = "No session" }, statusCode: 401);

    if (tokenData.Token != request.Token || DateTime.UtcNow > tokenData.ExpiresAt || tokenData.Used)
        return Results.Json(new { valid = false, reason = "Invalid" }, statusCode: 401);

    tokenData.Used = true;
    return Results.Ok(new { valid = true, steamid = request.Steamid });
});

app.MapGet("/", () => "DLauncher Auth Server - OK");

app.Run();

string GenerateToken(ulong steamId)
{
    string data = $"{steamId}:{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}:{Guid.NewGuid()}:{SECRET_KEY}";
    using var sha256 = SHA256.Create();
    return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(data)));
}

void CleanupExpiredTokens()
{
    var expired = activeTokens.Where(kv => kv.Value.ExpiresAt < DateTime.UtcNow).Select(kv => kv.Key).ToList();
    foreach (var key in expired) activeTokens.TryRemove(key, out _);
}

record PlayTokenRequest(ulong Steamid);
record VerifyTokenRequest(ulong Steamid, string Token);
class TokenData
{
    public string Token { get; set; } = "";
    public ulong SteamId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool Used { get; set; }
}