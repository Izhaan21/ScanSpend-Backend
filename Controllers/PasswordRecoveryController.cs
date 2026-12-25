using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using ExpenseTrackerAPI.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTrackerAPI.Controllers;

public record RecoveryRequest([property: System.Text.Json.Serialization.JsonPropertyName("email")] string Email);
public record ResetRequest(string Email, string Code, string NewPassword);

[ApiController, Route("api/auth"), RequestSizeLimit(4096)]
public sealed class PasswordRecoveryController(RecoveryWorker worker, AppDbContext db) : ControllerBase
{
    [HttpPost("forgot-password")]
    public IActionResult RequestCode(RecoveryRequest input)
    {
        if (!ValidEmail(input.Email)) return BadRequest();
        if (!worker.Configured) return StatusCode(503);
        if (!worker.Enqueue(input.Email.Trim())) return StatusCode(429);
        return Accepted(new { message = "If the account exists, check your email for a code." });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> Reset(ResetRequest input, CancellationToken ct)
    {
        if (!ValidEmail(input.Email) || !ValidPassword(input.NewPassword) ||
            input.Code is not { Length: 8 } || !input.Code.All(char.IsAsciiDigit))
            return BadRequest();
        var ticket = worker.Codes.Consume(input.Email.Trim(), input.Code);
        if (ticket is null) return BadRequest();
        var hash = BCrypt.Net.BCrypt.HashPassword(input.NewPassword);
        // A concurrent change must invalidate this request, even across deployments.
        var changed = await db.Users.Where(u => u.Id == ticket.Id &&
            u.Email == ticket.Email && u.PasswordHash == ticket.PreviousHash)
            .ExecuteUpdateAsync(x => x.SetProperty(u => u.PasswordHash, hash), ct);
        if (changed != 1) return BadRequest();
        worker.Notify(ticket.Email);
        return NoContent();
    }

    internal static bool ValidEmail(string? s) => s is { Length: > 0 and <= 254 }
        && MailAddress.TryCreate(s.Trim(), out var m) && m.Address == s.Trim()
        && !s.Trim().Any(char.IsControl) && new EmailAddressAttribute().IsValid(m.Address);
    public static bool ValidPassword(string? s) => s is { Length: >= 12 and <= 72 }
        && s.Trim() == s && !s.Contains('\0') && Encoding.UTF8.GetByteCount(s) <= 72;
}

public record ResetTicket(int Id, string Email, string PreviousHash);

public sealed class RecoveryCodes(TimeProvider clock)
{
    private sealed record Entry(ResetTicket Ticket, byte[] Digest, DateTimeOffset Until, int Remaining);
    private readonly Dictionary<string, Entry> active = new(StringComparer.OrdinalIgnoreCase);
    private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
    private byte[] Digest(string code) => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(code));

    public string Issue(ResetTicket ticket)
    {
        var code = RandomNumberGenerator.GetInt32(100_000_000).ToString("D8",
            System.Globalization.CultureInfo.InvariantCulture);
        lock (active)
        {
            var now = clock.GetUtcNow();
            foreach (var pair in active.Where(p => p.Value.Until <= now).ToArray())
                active.Remove(pair.Key);
            active[ticket.Email] = new(ticket, Digest(code), now.AddMinutes(10), 5);
        }
        return code;
    }

    public ResetTicket? Consume(string email, string code)
    {
        lock (active)
        {
            if (!active.Remove(email, out var e) || e.Until <= clock.GetUtcNow()) return null;
            if (CryptographicOperations.FixedTimeEquals(e.Digest, Digest(code))) return e.Ticket;
            if (e.Remaining > 1) active[email] = e with { Remaining = e.Remaining - 1 };
            return null;
        }
    }
}

// One API instance. Restarting the service invalidates outstanding codes.
public sealed class RecoveryWorker(IServiceScopeFactory scopes, IHttpClientFactory clients,
    IConfiguration config, ILogger<RecoveryWorker> log, TimeProvider clock) : BackgroundService
{
    public RecoveryCodes SignupCodes { get; } = new(clock);
    public RecoveryCodes Codes { get; } = new(clock);
    public bool Configured => !string.IsNullOrWhiteSpace(config["Recovery:ApiKey"])
        && PasswordRecoveryController.ValidEmail(config["Recovery:Sender"]);
    private readonly Channel<(string Email, bool Notice, bool Signup)> queue =
        Channel.CreateBounded<(string, bool, bool)>(64);
    private readonly List<(string Email, DateTimeOffset Time, bool Signup)> recently = [];

    // Apply the same limits before account lookup for every address.
    public bool Enqueue(string email, bool signup = false)
    {
        lock (recently)
        {
            var now = clock.GetUtcNow();
            recently.RemoveAll(r => r.Time <= now.AddHours(-1));
            var matches = recently.Where(r => r.Signup == signup && string.Equals(r.Email, email, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count >= 4 || matches.Any(r => r.Time > now.AddMinutes(-1))) return true;
            if (recently.Count >= 100 || recently.Count(r => r.Time > now.AddMinutes(-1)) >= 15
                || !queue.Writer.TryWrite((email, false, signup))) return false;
            recently.Add((email, now, signup));
            return true;
        }
    }

    public void Notify(string email)
    {
        if (!queue.Writer.TryWrite((email, true, false))) log.LogWarning("Recovery notice queue full");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                if (job.Notice)
                {
                    await Send(job.Email, "ScanSpend password changed",
                        "Your ScanSpend password was changed. If this was not you, reset it immediately and secure your mailbox.", stoppingToken);
                    continue;
                }
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (job.Signup)
                {
                    if (await db.Users.AnyAsync(u => u.Email == job.Email, stoppingToken)) continue;
                    var signupCode = SignupCodes.Issue(new ResetTicket(0, job.Email, string.Empty));
                    await Send(job.Email, "Verify your ScanSpend email",
                        $"Enter {signupCode} in ScanSpend within 10 minutes to finish creating your account. Never share it. If this was not you, ignore this email.", stoppingToken);
                    continue;
                }
                var rows = await db.Users.AsNoTracking().Where(u => u.Email == job.Email)
                    .Select(u => new ResetTicket(u.Id, u.Email, u.PasswordHash)).Take(2).ToListAsync(stoppingToken);
                if (rows.Count != 1 || !string.Equals(rows[0].Email, job.Email, StringComparison.OrdinalIgnoreCase)) continue;
                var code = Codes.Issue(rows[0]);
                await Send(rows[0].Email, "Reset your ScanSpend password",
                    $"Enter {code} in ScanSpend within 10 minutes. Never share this code. If you did not request a reset, ignore this email.", stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { log.LogWarning("Recovery delivery failed ({Kind})", ex.GetType().Name); }
        }
    }

    private async Task Send(string email, string subject, string text, CancellationToken ct)
    {
        using var client = clients.CreateClient("recovery");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", config["Recovery:ApiKey"]);
        request.Content = JsonContent.Create(new {
            sender = new { name = "ScanSpend", email = config["Recovery:Sender"] },
            to = new[] { new { email } }, subject, textContent = text
        });
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) log.LogWarning("Recovery mail rejected ({Status})", (int)response.StatusCode);
    }
}

public static class SessionStamp
{
    public static string For(string key, string hash) => Convert.ToHexString(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes("session-v1:" + hash)));
}
