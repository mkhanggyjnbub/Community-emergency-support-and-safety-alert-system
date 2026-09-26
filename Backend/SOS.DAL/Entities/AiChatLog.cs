using System;
using System.Collections.Generic;

namespace SOS.DAL.Entities;

public partial class AiChatLog
{
    public Guid AiChatLogId { get; set; }

    public Guid UserId { get; set; }

    public Guid SessionKey { get; set; }

    public string UserMessage { get; set; } = null!;

    public string? AiResponse { get; set; }

    public string ModelName { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public virtual AppUser User { get; set; } = null!;
}
