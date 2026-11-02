using System;
using System.Collections.Generic;
using System.Net;

namespace SOS.DAL.Entities;

public partial class LoginDevice
{
    public Guid LoginDeviceId { get; set; }

    public Guid? AppUserId { get; set; }

    public Guid? StaffId { get; set; }

    public string DeviceIdentifier { get; set; } = null!;

    public string? DeviceName { get; set; }

    public string Platform { get; set; } = null!;

    public string RefreshTokenHash { get; set; } = null!;

    public IPAddress? IpAddress { get; set; }

    public DateTime LastSeenAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? PushToken { get; set; }

    public DateTime? PushTokenUpdatedAt { get; set; }

    public virtual AppUser? AppUser { get; set; }

    public virtual Staff? Staff { get; set; }
}
