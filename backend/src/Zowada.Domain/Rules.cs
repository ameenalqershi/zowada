namespace Zowada.Domain;

/// <summary>A business error that is safe to show to the person using the app.</summary>
public sealed class AppException(string code, string message, int status = 400) : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
    public static AppException NotFound(string what) => new("not_found", $"{what} غير موجود", 404);
    public static AppException Forbidden() => new("forbidden", "ليست لديك صلاحية لهذا الإجراء", 403);
}

public static class Clock
{
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

/// <summary>The only place that knows which status can follow which, and who may do it.</summary>
public static class OrderFlow
{
    private static readonly Dictionary<(OrderStatus From, OrderStatus To), Role[]> Map = new()
    {
        [(OrderStatus.Placed, OrderStatus.Preparing)] = [Role.Manager, Role.Support, Role.Admin],
        [(OrderStatus.Preparing, OrderStatus.Ready)] = [Role.Manager, Role.Support, Role.Admin],
        [(OrderStatus.Ready, OrderStatus.OnTheWay)] = [Role.Captain, Role.Admin],
        [(OrderStatus.OnTheWay, OrderStatus.Arrived)] = [Role.Captain, Role.Admin],
        [(OrderStatus.Arrived, OrderStatus.Delivered)] = [Role.Captain, Role.Admin],
        [(OrderStatus.Placed, OrderStatus.Cancelled)] = [Role.Customer, Role.Manager, Role.Support, Role.Admin],
        [(OrderStatus.Preparing, OrderStatus.Cancelled)] = [Role.Manager, Role.Support, Role.Admin],
        [(OrderStatus.Ready, OrderStatus.Cancelled)] = [Role.Support, Role.Admin],
        [(OrderStatus.OnTheWay, OrderStatus.Cancelled)] = [Role.Support, Role.Admin],
        [(OrderStatus.Arrived, OrderStatus.Cancelled)] = [Role.Support, Role.Admin],
    };

    public static bool Can(OrderStatus from, OrderStatus to, Role by) =>
        Map.TryGetValue((from, to), out var roles) && roles.Contains(by);

    public static bool IsActive(OrderStatus s) => s is not (OrderStatus.Delivered or OrderStatus.Cancelled);

    public static string Label(OrderStatus s) => s switch
    {
        OrderStatus.Placed => "بانتظار المطعم",
        OrderStatus.Preparing => "قيد التحضير",
        OrderStatus.Ready => "جاهز للاستلام",
        OrderStatus.OnTheWay => "في الطريق إليك",
        OrderStatus.Arrived => "وصل الكابتن",
        OrderStatus.Delivered => "تم التسليم",
        _ => "ملغي"
    };
}

public static class Geo
{
    public static int DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double r = 6371000, d = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat2 - lat1) * d / 2), 2)
              + Math.Cos(lat1 * d) * Math.Cos(lat2 * d) * Math.Pow(Math.Sin((lng2 - lng1) * d / 2), 2);
        return (int)Math.Round(2 * r * Math.Asin(Math.Min(1, Math.Sqrt(a))));
    }

    public static bool Valid(double lat, double lng) =>
        double.IsFinite(lat) && double.IsFinite(lng) && Math.Abs(lat) <= 90 && Math.Abs(lng) <= 180 && (lat != 0 || lng != 0);
}

public sealed record Tariff(long BaseFee, long PerKm, double FreeKm, int ServiceBp, long CaptainBase, long CaptainPerKm, long Step = 5000);
public sealed record Quote(long Subtotal, long DeliveryFee, long ServiceFee, long Discount, long Tip, long Total, long CaptainFee, long Commission);

public static class Pricing
{
    /// <summary>Round to the smallest note people actually pay with (50 rials by default), so the captain can give change.</summary>
    private static long Nice(double v, long step) => (long)Math.Round(v / Math.Max(1, step), MidpointRounding.AwayFromZero) * Math.Max(1, step);

    public static Quote Calculate(long subtotal, int distanceM, long tip, Tariff t, int commissionBp, Coupon? coupon)
    {
        var km = distanceM / 1000d;
        var delivery = Nice(t.BaseFee + Math.Max(0, km - t.FreeKm) * t.PerKm, t.Step);
        var service = Nice(subtotal * t.ServiceBp / 10000d, t.Step);
        var discount = coupon is null ? 0 : DiscountFor(coupon, subtotal, delivery, t.Step);
        var captain = Nice(t.CaptainBase + km * t.CaptainPerKm, t.Step);
        var commission = Nice(subtotal * commissionBp / 10000d, 100);
        return new(subtotal, delivery, service, discount, tip, subtotal + delivery + service - discount + tip, captain, commission);
    }

    public static long DiscountFor(Coupon c, long subtotal, long delivery, long step = 1)
    {
        var raw = c.Kind switch
        {
            CouponKind.Percent => Nice(subtotal * Math.Clamp(c.Value, 0, 100) / 100d, step),
            CouponKind.Fixed => c.Value,
            _ => delivery
        };
        if (c.MaxDiscount > 0) raw = Math.Min(raw, c.MaxDiscount);
        return Math.Clamp(raw, 0, c.Kind == CouponKind.FreeDelivery ? delivery : subtotal);
    }

    /// <summary>Checks the coupon itself. Returns null when it can be used, otherwise the reason in plain words.</summary>
    public static string? WhyInvalid(Coupon c, long subtotal, int usedByCustomer, long now)
    {
        if (!c.IsActive || now < c.StartsAt) return "هذا الكوبون غير مفعّل";
        if (c.EndsAt > 0 && now > c.EndsAt) return "انتهت صلاحية هذا الكوبون";
        if (c.UsageLimit > 0 && c.UsedCount >= c.UsageLimit) return "وصل الكوبون إلى الحد الأقصى للاستخدام";
        if (c.PerUserLimit > 0 && usedByCustomer >= c.PerUserLimit) return "استخدمت هذا الكوبون من قبل";
        if (subtotal < c.MinOrder) return $"يعمل الكوبون للطلبات من {c.MinOrder / 100m:#,0.##} فأكثر";
        return null;
    }
}

public static class Text
{
    /// <summary>Normalises Arabic so that "برجر" finds "بُرجَر" and "مشويات" finds "مشويّات".</summary>
    public static string Normalize(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var c in s.Trim().ToLowerInvariant())
        {
            if (c is >= '\u064B' and <= '\u065F' or '\u0640' or '\u0670') continue;
            sb.Append(c switch { 'أ' or 'إ' or 'آ' or 'ٱ' => 'ا', 'ة' => 'ه', 'ى' => 'ي', 'ؤ' => 'و', 'ئ' => 'ي', 'غ' or 'ج' => 'ج', _ => c });
        }
        return sb.ToString();
    }

    private static string Digits(string? s) => new((s ?? "").Select(c => c is >= '٠' and <= '٩' ? (char)(c - '٠' + '0') : c is >= '۰' and <= '۹' ? (char)(c - '۰' + '0') : c).Where(char.IsAsciiDigit).ToArray());

    /// <summary>A Yemeni mobile number as nine digits: +967 777 123 456, 00967777123456 and 0777123456 all become 777123456.</summary>
    public static string Phone(string? s)
    {
        var d = Digits(s);
        if (d.StartsWith("00")) d = d[2..];
        if (d.Length == 12 && d.StartsWith("967")) d = d[3..];
        if (d.Length == 10 && d[0] == '0') d = d[1..];
        if (d.Length != 9 || d[0] != '7' || !"01378".Contains(d[1])) throw new AppException("phone", "اكتب رقم جوال يمني من 9 أرقام يبدأ بـ 77 أو 78 أو 73 أو 71 أو 70");
        return d;
    }

    /// <summary>For signing in: accounts created before the Yemeni rule existed still work with their old number.</summary>
    public static string LoginPhone(string? s) { try { return Phone(s); } catch (AppException) { var d = Digits(s); return d.Length is >= 8 and <= 15 ? d : throw new AppException("phone", "اكتب رقم جوال صحيحًا"); } }
}
