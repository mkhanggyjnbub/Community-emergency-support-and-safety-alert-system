using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Models;

public enum ReportStatusWriteOutcome { Updated, NotFound, Conflict }
public sealed record ReportStatusWriteResult(ReportStatusWriteOutcome Outcome, Report? Report = null, ReportPenaltyData? Penalty = null);
