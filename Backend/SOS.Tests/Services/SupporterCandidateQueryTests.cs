using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterCandidateQueryTests
{
    [TestMethod]
    public void CandidatesExcludePendingAndOngoingAssignmentsInDatabaseQuery()
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var repository = new SupporterCoordinationRepository(db);
        var method = typeof(SupporterCoordinationRepository).GetMethod("CandidatesQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<AppUser>)method.Invoke(repository, [DateTime.UtcNow.AddMinutes(-6)])!;
        var sql = query.ToQueryString();
        StringAssert.Contains(sql, "NOT EXISTS");
        StringAssert.Contains(sql, "'pending', 'accepted', 'en_route', 'arrived'");
        StringAssert.Contains(sql, "'active', 'pending'");
        StringAssert.Contains(sql, "supporter_user_id");
    }
}
