using System.Text.RegularExpressions;
using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;
using Zowada.Infrastructure.Sqlite;

namespace Zowada.Api.Endpoints;

/// <summary>
/// Topping up the wallet by transfer, the way people pay in Yemen: send the money to one of the platform's accounts,
/// write the transfer number, attach the receipt; an admin matches it with the account and approves.
/// </summary>
public static partial class TopUpEndpoints
{
    public sealed record TopUpBody(string Provider, long Amount, string Reference, string? ReceiptUrl);
    public sealed record ReviewBody(bool Approve, string? Reason);
    [GeneratedRegex("^[A-Z0-9-]{4,40}$")] private static partial Regex Ref();

    private static void Name(Dictionary<string, object?> r) => r["status"] = ((TopUpStatus)(long)r["status"]!).ToString();

    public static void MapTopUps(this RouteGroupBuilder api)
    {
        var u = api.MapGroup("/wallet/topups").RequireAuthorization().Only(Role.Customer);
        u.MapGet("/options", (SettingsService st) => { var c = st.Get(); return new { accounts = c.PayAccounts.Where(a => a.IsActive).Select(a => new { a.Name, a.Number, a.Holder }), c.MinTopUp, c.MaxTopUp }; });
        u.MapGet("", (HttpContext c, int? page, Database db) => db.Read(s => s.Page("SELECT Id,Provider,Amount,Reference,Status,Reason,CreatedAt FROM TopUps WHERE UserId=@Id ORDER BY Id DESC", new { c.Me().Id }, page, Name)));
        u.MapPost("", (TopUpBody b, HttpContext c, Database db, SettingsService st, Live live) =>
        {
            var me = c.Me(); var cfg = st.Get();
            Check.That(cfg.PayAccounts.Any(a => a.IsActive && a.Name == b.Provider), "اختر الجهة التي حوّلت إليها");
            Check.That(b.Amount >= cfg.MinTopUp && b.Amount <= cfg.MaxTopUp, $"المبلغ بين {cfg.MinTopUp / 100m:#,0} و {cfg.MaxTopUp / 100m:#,0} {cfg.Currency}");
            Check.That(b.Amount % 100 == 0, "اكتب المبلغ دون كسور");
            var reference = new string((b.Reference ?? "").ToUpperInvariant().Select(x => x is >= '٠' and <= '٩' ? (char)(x - '٠' + '0') : x).Where(x => !char.IsWhiteSpace(x)).ToArray());
            Check.That(Ref().IsMatch(reference), "اكتب رقم الحوالة كما في الإيصال");
            try
            {
                var id = db.Write(s =>
                {
                    Check.That(s.Scalar<long>("SELECT COUNT(*) FROM TopUps WHERE UserId=@Id AND Status=0", new { me.Id }) < 3, "لديك 3 حوالات قيد المراجعة، انتظر مراجعتها أولًا");
                    Check.That(b.ReceiptUrl is null || s.Scalar<long>("SELECT COUNT(*) FROM Media WHERE Url=@ReceiptUrl AND UserId=@Id AND Kind='receipt'", new { b.ReceiptUrl, me.Id }) == 1, "ارفع الإيصال من التطبيق");
                    return s.Insert("TopUps", new TopUp { UserId = me.Id, Provider = b.Provider, Amount = b.Amount, Reference = reference, ReceiptUrl = b.ReceiptUrl, CreatedAt = Clock.Now });
                });
                live.NotifyStaff("حوالة بانتظار المراجعة", $"{me.Name}: {b.Amount / 100m:#,0} {cfg.Currency} عبر {b.Provider}", "topup", id);
                return new { id };
            }
            catch (SqliteException e) when (e.IsUnique) { throw new AppException("used", "رقم الحوالة هذا مسجّل من قبل"); }
        });

        var office = api.MapGroup("/admin/topups").RequireAuthorization().Only(Role.Admin, Role.Support);
        office.MapGet("", (int? page, TopUpStatus? status, Database db) => db.Read(s => s.Page("SELECT t.*,u.Name AS UserName,u.Phone,r.Name AS ReviewerName FROM TopUps t JOIN Users u ON u.Id=t.UserId LEFT JOIN Users r ON r.Id=t.ReviewedBy WHERE @st IS NULL OR t.Status=@st ORDER BY t.Status=0 DESC, t.Id DESC", new { st = (long?)status }, page, Name)));
        api.MapGroup("/admin/topups").RequireAuthorization().Only(Role.Admin).MapPost("/{id:long}/review", (long id, ReviewBody b, HttpContext c, Database db, SettingsService st, Live live) =>
        {
            var me = c.Me(); var reason = b.Approve ? null : Check.Text(b.Reason, "سبب الرفض", 200); var cur = st.Get().Currency;
            var t = db.Write(s =>
            {
                var t = s.One<TopUp>("SELECT * FROM TopUps WHERE Id=@id", new { id }) ?? throw AppException.NotFound("الحوالة");
                if (t.Status != TopUpStatus.Pending) throw new AppException("done", "راجع شخص آخر هذه الحوالة بالفعل", 409);
                s.Exec("UPDATE TopUps SET Status=@S, Reason=@reason, ReviewedAt=@Now, ReviewedBy=@By WHERE Id=@id", new { S = b.Approve ? TopUpStatus.Approved : TopUpStatus.Rejected, reason, Clock.Now, By = me.Id, id });
                if (b.Approve) OrderService.Wallet(s, t.UserId, t.Amount, $"شحن عبر {t.Provider}، حوالة {t.Reference}", null);
                s.Exec("INSERT INTO Audit (UserId,UserName,Action,Details,CreatedAt) VALUES (@Id,@Name,@A,@D,@Now)", new { me.Id, me.Name, A = b.Approve ? "اعتماد حوالة" : "رفض حوالة", D = $"{t.Provider} {t.Reference}: {t.Amount / 100m:#,0}", Clock.Now });
                return t;
            });
            live.Notify(t.UserId, b.Approve ? "وصل رصيدك إلى المحفظة" : "لم تُقبل الحوالة", b.Approve ? $"أضفنا {t.Amount / 100m:#,0} {cur}" : reason!, "wallet");
        });
    }
}
