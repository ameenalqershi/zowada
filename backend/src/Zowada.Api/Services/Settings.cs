using System.Text.Json;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Services;

/// <summary>Where customers send money to top up their wallet: a bank, an exchange office or an e-wallet.</summary>
public sealed record PayAccount(string Name, string Number, string Holder, bool IsActive);

public sealed record AppSettings
{
    public string AppName { get; init; } = "زوّادة";
    public string Currency { get; init; } = "ر.ي";
    public string SupportPhone { get; init; } = "01000000";
    public double CenterLat { get; init; } = 15.3460;
    public double CenterLng { get; init; } = 44.2000;
    public int UtcOffsetMinutes { get; init; } = 180;
    public long BaseFee { get; init; } = 50000;
    public long PerKm { get; init; } = 10000;
    public double FreeKm { get; init; } = 2;
    public double MaxRadiusKm { get; init; } = 15;
    public int ServiceBp { get; init; } = 0;
    public long CaptainBase { get; init; } = 40000;
    public long CaptainPerKm { get; init; } = 8000;
    public bool AutoDispatch { get; init; } = true;
    public int OfferSeconds { get; init; } = 30;
    public double DispatchRadiusKm { get; init; } = 10;
    public int MaxActivePerCaptain { get; init; } = 2;
    /// <summary>A captain who holds more collected cash than this gets no new offers until settling. 0 = no limit.</summary>
    public long CashLimit { get; init; } = 5000000;
    /// <summary>Totals are rounded to this, the smallest note in daily use.</summary>
    public long CashStep { get; init; } = 5000;
    public List<PayAccount> PayAccounts { get; init; } = [];
    public long MinTopUp { get; init; } = 100000;
    public long MaxTopUp { get; init; } = 20000000;
    public int AutoCancelMinutes { get; init; } = 15;
    public bool OrdersPaused { get; init; }
    public string PausedMessage { get; init; } = "نستقبل الطلبات بعد قليل";
    public string MapTileUrl { get; init; } = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
    public string MapAttribution { get; init; } = "© OpenStreetMap";

    public Tariff Tariff => new(BaseFee, PerKm, FreeKm, ServiceBp, CaptainBase, CaptainPerKm, CashStep);
    public int MinuteOfDay(long now) => (int)((now / 60000 + UtcOffsetMinutes) % 1440);
    public long DayStart(long now) { var o = UtcOffsetMinutes * 60000L; return (now + o) / 86400000 * 86400000 - o; }
}

public sealed class SettingsService(Database db)
{
    private AppSettings? _cache;
    public AppSettings Get()
    {
        if (_cache is { } c) return c;
        var json = db.Read(s => s.Scalar<string>("SELECT Value FROM Settings WHERE Key='app'"));
        return _cache = json is null ? new() : JsonSerializer.Deserialize<AppSettings>(json) ?? new();
    }

    public void Save(AppSettings v)
    {
        void Need(bool ok, string m) { if (!ok) throw new AppException("settings", m); }
        Need(!string.IsNullOrWhiteSpace(v.AppName) && !string.IsNullOrWhiteSpace(v.Currency), "اسم التطبيق والعملة مطلوبان");
        Need(v.BaseFee >= 0 && v.PerKm >= 0 && v.FreeKm >= 0 && v.CaptainBase >= 0 && v.CaptainPerKm >= 0 && v.CashLimit >= 0, "الرسوم لا تكون سالبة");
        Need(v.ServiceBp is >= 0 and <= 3000, "رسوم الخدمة بين 0 و 30%");
        Need(v.OfferSeconds is >= 10 and <= 180, "مدة العرض بين 10 و 180 ثانية");
        Need(v.MaxRadiusKm is > 0 and <= 200 && v.DispatchRadiusKm is > 0 and <= 200, "نطاق المسافة غير صحيح");
        Need(v.MaxActivePerCaptain is >= 1 and <= 10, "عدد الطلبات للكابتن بين 1 و 10");
        Need(v.AutoCancelMinutes is >= 0 and <= 240, "مدة الإلغاء التلقائي غير صحيحة");
        Need(Geo.Valid(v.CenterLat, v.CenterLng), "موقع مركز المدينة غير صحيح");
        Need(v.UtcOffsetMinutes is >= -720 and <= 840, "فرق التوقيت غير صحيح");
        Need(v.CashStep is >= 1 and <= 100000, "تقريب النقد غير صحيح");
        Need(v.MinTopUp > 0 && v.MaxTopUp >= v.MinTopUp, "حدود شحن المحفظة غير صحيحة");
        Need(v.PayAccounts is { Count: <= 12 } && v.PayAccounts.All(a => !string.IsNullOrWhiteSpace(a.Name) && !string.IsNullOrWhiteSpace(a.Number) && a.Name.Length <= 40 && a.Number.Length <= 40 && (a.Holder ?? "").Length <= 60), "اكتب اسم الجهة ورقم الحساب لكل حساب");
        Need(v.PayAccounts.Select(a => a.Name.Trim()).Distinct().Count() == v.PayAccounts.Count, "لا تكرر اسم الجهة نفسها");
        db.Write(s => { s.Exec("INSERT INTO Settings (Key,Value) VALUES ('app',@J) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value", new { J = JsonSerializer.Serialize(v) }); });
        _cache = v;
    }
}
