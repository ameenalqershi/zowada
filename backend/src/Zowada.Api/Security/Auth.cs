using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Security;

public sealed record Me(long Id, Role Role, string Name, long? RestaurantId)
{
    public bool IsStaff => Role is Role.Admin or Role.Support or Role.Manager;
    public bool IsOffice => Role is Role.Admin or Role.Support;
    /// <summary>Managers may only touch their own restaurant.</summary>
    public void EnsureRestaurant(long restaurantId)
    {
        if (Role == Role.Manager && RestaurantId != restaurantId) throw AppException.Forbidden();
    }
}

public static class MeExtensions
{
    public static Me Me(this HttpContext c) => (Me)(c.Items["me"] ?? throw new AppException("auth", "سجّل الدخول أولًا", 401));
}

public sealed record TokenPair(string AccessToken, string RefreshToken, long ExpiresAt, object User);

public interface ISmsSender { Task Send(string phone, string message); }

/// <summary>Posts {to, message} to the webhook in settings, or writes to the log when none is configured.</summary>
public sealed class SmsSender(IConfiguration cfg, IHttpClientFactory http, ILogger<SmsSender> log) : ISmsSender
{
    public async Task Send(string phone, string message)
    {
        var url = cfg["Sms:WebhookUrl"];
        if (string.IsNullOrWhiteSpace(url)) { log.LogInformation("SMS to {Phone}: {Message}", phone, message); return; }
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(new { to = phone, message }) };
        if (cfg["Sms:WebhookSecret"] is { Length: > 0 } secret) req.Headers.TryAddWithoutValidation("X-Webhook-Secret", secret);
        using var res = await http.CreateClient("sms").SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            log.LogError("SMS provider answered {Status}", res.StatusCode);
            throw new AppException("sms", "تعذّر إرسال الرمز الآن، حاول بعد دقيقة", 502);
        }
    }
}

public sealed class AuthService(Database db, IOptionsMonitor<BearerTokenOptions> bearer, ISmsSender sms, IConfiguration cfg)
{
    public static readonly TimeSpan AccessLife = TimeSpan.FromHours(2);
    private static readonly long RefreshLife = (long)TimeSpan.FromDays(60).TotalMilliseconds;
    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword(new User(), "not-a-real-password");

    public static string HashPassword(string p)
    {
        if (p is null || p.Length < 8) throw new AppException("password", "كلمة المرور 8 أحرف على الأقل");
        return Hasher.HashPassword(new User(), p);
    }

    private static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    public static object View(User u) => new { u.Id, u.Role, u.Name, u.Phone, u.RestaurantId, u.AvatarUrl, u.WalletBalance, u.CreatedAt };

    public TokenPair Issue(Session s, User u)
    {
        var id = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, u.Id.ToString())], BearerTokenDefaults.AuthenticationScheme);
        var exp = DateTimeOffset.UtcNow + AccessLife;
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(id), new AuthenticationProperties { ExpiresUtc = exp }, BearerTokenDefaults.AuthenticationScheme);
        var access = bearer.Get(BearerTokenDefaults.AuthenticationScheme).BearerTokenProtector.Protect(ticket);
        var refresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        s.Exec("DELETE FROM RefreshTokens WHERE ExpiresAt < @Now", new { Clock.Now });
        s.Exec("INSERT INTO RefreshTokens (Hash,UserId,ExpiresAt) VALUES (@H,@Id,@E)", new { H = Sha(refresh), u.Id, E = Clock.Now + RefreshLife });
        return new(access, refresh, exp.ToUnixTimeMilliseconds(), View(u));
    }

    public async Task<object> SendOtp(string rawPhone)
    {
        var phone = Text.Phone(rawPhone);
        var code = RandomNumberGenerator.GetInt32(1000, 10000).ToString();
        db.Write(s =>
        {
            var last = s.Scalar<long>("SELECT SentAt FROM Otps WHERE Phone=@phone", new { phone });
            if (Clock.Now - last < 20_000) throw new AppException("wait", "انتظر قليلًا قبل طلب رمز جديد", 429);
            s.Exec("INSERT INTO Otps (Phone,CodeHash,ExpiresAt,SentAt,Attempts) VALUES (@phone,@H,@E,@Now,0) ON CONFLICT(Phone) DO UPDATE SET CodeHash=excluded.CodeHash, ExpiresAt=excluded.ExpiresAt, SentAt=excluded.SentAt, Attempts=0",
                new { phone, H = Sha(phone + code), E = Clock.Now + 5 * 60_000, Clock.Now });
        });
        await sms.Send(phone, $"رمز الدخول إلى زوّادة: {code}");
        return new { sent = true, devCode = cfg.GetValue<bool>("Otp:ExposeCode") ? code : null };
    }

    public object VerifyOtp(string rawPhone, string code, string? name)
    {
        var phone = Text.Phone(rawPhone);
        // The attempt counter is committed on its own so a failed try is never rolled back.
        var ok = db.Write(s =>
        {
            s.Exec("UPDATE Otps SET Attempts=Attempts+1 WHERE Phone=@phone", new { phone });
            return s.Scalar<long>("SELECT COUNT(*) FROM Otps WHERE Phone=@phone AND CodeHash=@H AND ExpiresAt>@Now AND Attempts<=5", new { phone, H = Sha(phone + code), Clock.Now }) > 0;
        });
        if (!ok) throw new AppException("otp", "الرمز غير صحيح أو انتهت مدته");
        return db.Write<object>(s =>
        {
            var u = s.One<User>("SELECT * FROM Users WHERE Phone=@phone AND Realm='customer'", new { phone });
            if (u is null)
            {
                if (string.IsNullOrWhiteSpace(name)) return new { needsName = true };
                u = new User { Role = Role.Customer, Realm = "customer", Name = name.Trim(), Phone = phone, CreatedAt = Clock.Now };
                u.Id = s.Insert("Users", u);
            }
            if (!u.IsActive) throw new AppException("blocked", "هذا الحساب موقوف، تواصل مع الدعم", 403);
            s.Exec("DELETE FROM Otps WHERE Phone=@phone", new { phone });
            return Issue(s, u);
        });
    }

    public TokenPair Login(string rawPhone, string password, string realm)
    {
        if (realm is not ("captain" or "staff")) throw new AppException("realm", "نوع الحساب غير معروف");
        var phone = Text.LoginPhone(rawPhone);
        var u = db.Read(s => s.One<User>("SELECT * FROM Users WHERE Phone=@phone AND Realm=@realm", new { phone, realm }));
        var good = Hasher.VerifyHashedPassword(new User(), u?.PasswordHash ?? DummyHash, password ?? "") != PasswordVerificationResult.Failed;
        if (u is null || !good) throw new AppException("login", "رقم الجوال أو كلمة المرور غير صحيحة", 401);
        if (!u.IsActive) throw new AppException("blocked", "هذا الحساب موقوف، تواصل مع الإدارة", 403);
        return db.Write(s => Issue(s, u));
    }

    public TokenPair Refresh(string token) => db.Write(s =>
    {
        var h = Sha(token ?? "");
        var u = s.One<User>("SELECT u.* FROM Users u JOIN RefreshTokens r ON r.UserId=u.Id WHERE r.Hash=@h AND r.ExpiresAt>@Now AND u.IsActive=1", new { h, Clock.Now })
            ?? throw new AppException("refresh", "انتهت الجلسة، سجّل الدخول من جديد", 401);
        s.Exec("DELETE FROM RefreshTokens WHERE Hash=@h", new { h });
        return Issue(s, u);
    });

    public void Logout(string token) => db.Write(s => { s.Exec("DELETE FROM RefreshTokens WHERE Hash=@H", new { H = Sha(token ?? "") }); });

    public static void EndSessions(Session s, long userId) => s.Exec("DELETE FROM RefreshTokens WHERE UserId=@userId", new { userId });

    public void ChangePassword(long id, string current, string next) => db.Write(s =>
    {
        var u = s.One<User>("SELECT * FROM Users WHERE Id=@id", new { id })!;
        if (u.PasswordHash is null || Hasher.VerifyHashedPassword(u, u.PasswordHash, current ?? "") == PasswordVerificationResult.Failed)
            throw new AppException("password", "كلمة المرور الحالية غير صحيحة");
        s.Exec("UPDATE Users SET PasswordHash=@H WHERE Id=@id", new { id, H = HashPassword(next) });
    });
}

/// <summary>Loads the live user on every authenticated request, so blocking someone works at once.</summary>
public sealed class CurrentUserMiddleware(RequestDelegate next, Database db)
{
    public async Task Invoke(HttpContext c)
    {
        if (long.TryParse(c.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            var u = db.Read(s => s.One<User>("SELECT * FROM Users WHERE Id=@id AND IsActive=1", new { id }));
            if (u is null) throw new AppException("blocked", "هذا الحساب موقوف أو محذوف", 401);
            c.Items["me"] = new Me(u.Id, u.Role, u.Name, u.RestaurantId);
        }
        await next(c);
    }
}

/// <summary>Endpoint filter: only the listed roles get through.</summary>
public static class RoleFilter
{
    public static T Only<T>(this T b, params Role[] roles) where T : IEndpointConventionBuilder
    {
        b.AddEndpointFilter((ctx, next) =>
        {
            var me = ctx.HttpContext.Me();
            if (!roles.Contains(me.Role)) throw AppException.Forbidden();
            return next(ctx);
        });
        b.WithMetadata(new RolesMeta(roles));
        return b;
    }
}
public sealed record RolesMeta(Role[] Roles);
