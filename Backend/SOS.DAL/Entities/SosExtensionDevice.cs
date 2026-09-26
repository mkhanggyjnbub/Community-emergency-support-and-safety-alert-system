using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class SosExtensionDevice
{
    public Guid ExtensionDeviceId { get; set; }

    public Guid OwnerUserId { get; set; }

    public string DeviceSerial { get; set; } = null!;

    public string DeviceName { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime PairedAt { get; set; }

    public DateTime? LastConnectedAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public virtual AppUser OwnerUser { get; set; } = null!;

    public virtual ICollection<SosRequest> SosRequests { get; set; } = new List<SosRequest>();
}
