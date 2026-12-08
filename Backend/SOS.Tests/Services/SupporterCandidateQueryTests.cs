using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterCandidateQueryTests
{
    [TestMethod]
    [TestCategory("UT377-01")]
    public void UT377_01_CandidatesQuery_CandidatesExcludePendingAndOngoingAssignmentsInDatabaseQuery_CandidatesExcludePendingAndOngoingAssignmentsInDatabaseQuery()
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var repository = new SupporterCoordinationRepository(db);
        var method = typeof(SupporterCoordinationRepository).GetMethod("CandidatesQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<AppUser>)method.Invoke(repository, [DateTime.UtcNow.AddMinutes(-6)])!;
        var sql = query.ToQueryString();

        StringAssert.Contains(sql, "NOT EXISTS");
        StringAssert.Contains(sql, "supporter_user_id");

        CollectionAssert.AreEquivalent(
            new[] { "pending", "accepted", "en_route", "arrived", "reserved" },
            ExtractInValues(sql, @"r\.status\s+IN\s*\((?<values>[^)]*)\)").Single());

        var sosStatusSets = ExtractInValues(sql, @"s\.status\s+IN\s*\((?<values>[^)]*)\)");
        Assert.IsTrue(
            sosStatusSets.Any(statuses =>
                statuses.ToHashSet(StringComparer.Ordinal).SetEquals(
                    new[] { "pending", "active", "pending_confirmation" })),
            "The busy subquery must exclude supporters assigned to a live SOS.");
        Assert.IsTrue(
            sosStatusSets.Any(statuses =>
                statuses.ToHashSet(StringComparer.Ordinal).SetEquals(
                    new[] { "pending", "active" })),
            "Pending invitations must remain busy only while their parent SOS can accept them.");
    }

    private static IReadOnlyList<string[]> ExtractInValues(string sql, string pattern) =>
        Regex.Matches(sql, pattern, RegexOptions.CultureInvariant)
            .Select(match => Regex.Matches(match.Groups["values"].Value, "'(?<value>[^']+)'", RegexOptions.CultureInvariant)
                .Select(value => value.Groups["value"].Value)
                .ToArray())
            .ToArray();
}
