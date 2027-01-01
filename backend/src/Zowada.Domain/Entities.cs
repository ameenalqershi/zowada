namespace Zowada.Domain;

public enum Role { Customer, Captain, Manager, Support, Admin }
public enum OrderStatus { Placed, Preparing, Ready, OnTheWay, Arrived, Delivered, Cancelled }
public enum PaymentMethod { Cash, Wallet }
public enum CaptainStatus { Pending, Approved, Rejected, Suspended }
public enum OfferState { Pending, Accepted, Rejected, Expired }
public enum CouponKind { Percent, Fixed, FreeDelivery }
public enum TicketStatus { Open, Answered, Closed }

// All money is stored in minor units (1.00 = 100) and all times are Unix milliseconds (UTC).

public sealed class User
{
    public long Id { get; set; }
    public Role Role { get; set; }
    /// <summary>customer | captain | staff. A phone number is unique inside each realm.</summary>
    public string Realm { get; set; } = "customer";
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? PasswordHash { get; set; }
    public long? RestaurantId { get; set; }
    public string? AvatarUrl { get; set; }
    public long WalletBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public long CreatedAt { get; set; }
}

public sealed class Address
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string Label { get; set; } = "";
    public string Line { get; set; } = "";
    public string Details { get; set; } = "";
    public double Lat { get; set; }
    public double Lng { get; set; }
    public bool IsDefault { get; set; }
}

public sealed class Category
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public int Sort { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Restaurant
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public long CategoryId { get; set; }
    public string Icon { get; set; } = "";
    public string Color { get; set; } = "#A3123A";
    /// <summary>Square logo.</summary>
    public string? ImageUrl { get; set; }
    /// <summary>Wide 16:9 cover.</summary>
    public string? CoverUrl { get; set; }
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public double Lat { get; set; }
    public double Lng { get; set; }
    public bool IsOpen { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public int OpenFrom { get; set; }
    public int OpenTo { get; set; } = 1440;
    public int PrepMinutes { get; set; } = 20;
    public long MinOrder { get; set; }
    /// <summary>Commission in basis points (1500 = 15%).</summary>
    public int CommissionBp { get; set; } = 1500;
    public long RatingSum { get; set; }
    public long RatingCount { get; set; }
    public long CreatedAt { get; set; }

    /// <summary>True when the manual switch is on and the local time is inside opening hours (which may cross midnight).</summary>
    public bool IsOpenAt(int minuteOfDay) => IsActive && IsOpen && (
        OpenFrom == OpenTo || (OpenFrom < OpenTo
            ? minuteOfDay >= OpenFrom && minuteOfDay < OpenTo
            : minuteOfDay >= OpenFrom || minuteOfDay < OpenTo));
}

public sealed class MenuSection
{
    public long Id { get; set; }
    public long RestaurantId { get; set; }
    public string Name { get; set; } = "";
    public int Sort { get; set; }
}

public sealed class MenuItem
{
    public long Id { get; set; }
    public long RestaurantId { get; set; }
    public long SectionId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public long Price { get; set; }
    public long OldPrice { get; set; }
    public string Icon { get; set; } = "";
    public string? ImageUrl { get; set; }
    public int Calories { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool IsPopular { get; set; }
    public int Sort { get; set; }
    public string OptionsJson { get; set; } = "[]";
    /// <summary>Gallery, main picture first. ImageUrl always repeats the first one.</summary>
    public string ImagesJson { get; set; } = "[]";
}

public sealed record OptionGroup(string Id, string Name, int Min, int Max, List<OptionChoice> Choices);
public sealed record OptionChoice(string Id, string Name, long Price);

public sealed class Captain
{
    public long UserId { get; set; }
    public string Vehicle { get; set; } = "motorcycle";
    public string PlateNo { get; set; } = "";
    public string NationalId { get; set; } = "";
    public CaptainStatus Status { get; set; }
    public bool IsOnline { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public long LocationAt { get; set; }
    public long CashInHand { get; set; }
    public long Balance { get; set; }
    public long RatingSum { get; set; }
    public long RatingCount { get; set; }
    public long CompletedCount { get; set; }
}

public sealed class Order
{
    public long Id { get; set; }
    public string Number { get; set; } = "";
    public string RequestId { get; set; } = "";
    public long CustomerId { get; set; }
    public long RestaurantId { get; set; }
    public long? CaptainId { get; set; }
    public OrderStatus Status { get; set; }
    public PaymentMethod Payment { get; set; }
    public long Subtotal { get; set; }
    public long DeliveryFee { get; set; }
    public long ServiceFee { get; set; }
    public long Discount { get; set; }
    public long Tip { get; set; }
    public long Total { get; set; }
    public long CaptainFee { get; set; }
    public long Commission { get; set; }
    public string? CouponCode { get; set; }
    public string Notes { get; set; } = "";
    public string AddressLine { get; set; } = "";
    public string AddressDetails { get; set; } = "";
    public double Lat { get; set; }
    public double Lng { get; set; }
    public int DistanceM { get; set; }
    public string DeliveryPin { get; set; } = "";
    public int PinAttempts { get; set; }
    public int EtaMinutes { get; set; }
    public long CreatedAt { get; set; }
    public long? AcceptedAt { get; set; }
    public long? ReadyAt { get; set; }
    public long? PickedAt { get; set; }
    public long? DeliveredAt { get; set; }
    public long? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public bool NoCaptainAlerted { get; set; }
}

public sealed class OrderItem
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public long ItemId { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public string? ImageUrl { get; set; }
    public int Qty { get; set; }
    public long UnitPrice { get; set; }
    public string OptionsText { get; set; } = "";
    /// <summary>Comma separated choice ids so an order can be repeated exactly.</summary>
    public string OptionIds { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class Offer
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public long CaptainId { get; set; }
    public OfferState State { get; set; }
    public long CreatedAt { get; set; }
    public long ExpiresAt { get; set; }
}

public sealed class Coupon
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public CouponKind Kind { get; set; }
    /// <summary>Percent: whole percent. Fixed: minor units. FreeDelivery: ignored.</summary>
    public long Value { get; set; }
    public long MinOrder { get; set; }
    public long MaxDiscount { get; set; }
    public long StartsAt { get; set; }
    public long EndsAt { get; set; }
    public int UsageLimit { get; set; }
    public int PerUserLimit { get; set; } = 1;
    public int UsedCount { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Banner
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Color { get; set; } = "#A3123A";
    public long? RestaurantId { get; set; }
    public string? CouponCode { get; set; }
    public int Sort { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ImageUrl { get; set; }
    /// <summary>icon: colour and 3D icon. photo: picture with the text over it. full: the picture is the whole design.</summary>
    public string Layout { get; set; } = "icon";
    public long StartsAt { get; set; }
    public long EndsAt { get; set; }
    public AdStatus Status { get; set; }
    public string? RejectReason { get; set; }
    /// <summary>The restaurant that ordered the ad, or null for the platform's own.</summary>
    public long? OwnerId { get; set; }
    public long Views { get; set; }
    public long Clicks { get; set; }
    public long CreatedAt { get; set; }
}

public enum AdStatus { Approved, Pending, Rejected }

/// <summary>An uploaded picture. The small copy sits next to it with "_t" before the extension.</summary>
public sealed class Media
{
    public long Id { get; set; }
    public string Url { get; set; } = "";
    public long? UserId { get; set; }
    public long? RestaurantId { get; set; }
    public string Kind { get; set; } = "";
    public long Bytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public long CreatedAt { get; set; }
}

public enum TopUpStatus { Pending, Approved, Rejected }

/// <summary>A transfer the customer made through a bank or an e-wallet, waiting for someone to match it with the account.</summary>
public sealed class TopUp
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string Provider { get; set; } = "";
    public long Amount { get; set; }
    public string Reference { get; set; } = "";
    public string? ReceiptUrl { get; set; }
    public TopUpStatus Status { get; set; }
    public string? Reason { get; set; }
    public long CreatedAt { get; set; }
    public long? ReviewedAt { get; set; }
    public long? ReviewedBy { get; set; }
}

public sealed class Notification
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Kind { get; set; } = "info";
    public long? RefId { get; set; }
    public bool IsRead { get; set; }
    public long CreatedAt { get; set; }
}

public sealed class Ticket
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long? OrderId { get; set; }
    public string Subject { get; set; } = "";
    public TicketStatus Status { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }
}
