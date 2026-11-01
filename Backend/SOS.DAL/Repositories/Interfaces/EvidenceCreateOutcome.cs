using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public sealed record EvidenceCreateOutcome(Evidence? Existing, int? RetryAfterSeconds);
