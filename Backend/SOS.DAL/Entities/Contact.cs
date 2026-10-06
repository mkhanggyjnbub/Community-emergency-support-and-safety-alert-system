using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class Contact
{
    public Guid ContactId { get; set; }

    public Guid OwnerUserId { get; set; }

    public Guid? LinkedUserId { get; set; }

    public string ContactName { get; set; } = null!;

    public string? PhoneNumber { get; set; }

    public string? Email { get; set; }

    public bool NotifyOnSos { get; set; }

    public bool SmsEnabled { get; set; }

    public bool CallEnabled { get; set; }

    public bool ShareLocation { get; set; }

    public int PriorityOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual AppUser? LinkedUser { get; set; }

    public virtual AppUser OwnerUser { get; set; } = null!;
}
