using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Models;
namespace SOS.Tests.Services;
[TestClass]
public sealed class ReportSubjectQueryTests
{
    [TestMethod]
    [TestCategory("UT376-06")]
    public void UT376_06_SubjectSummaryQuery_SubjectSummaryIsTranslatedAndSortedInPostgresWithoutLoadingAllReports_SubjectSummaryIsTranslatedAndSortedInPostgresWithoutLoadingAllReports()
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var repository = new ReportRepository(db);
        var method = typeof(ReportRepository).GetMethod("SubjectSummaryQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<ReportSubjectData>)method.Invoke(repository, new object?[] { "test", "Customer", "active" })!;
        var sql = query.OrderByDescending(r => r.ReportCount).ThenByDescending(r => r.LastReportedAt)
            .ThenBy(r => r.AccountType).ThenBy(r => r.SubjectId).Skip(20).Take(20).ToQueryString();
        Assert.IsFalse(sql.Contains(">= 10"));
        StringAssert.Contains(sql, "GROUP BY"); StringAssert.Contains(sql, "ORDER BY");
        StringAssert.Contains(sql, "pending"); StringAssert.Contains(sql, "reviewing");
        StringAssert.Contains(sql, "LIMIT"); StringAssert.Contains(sql, "OFFSET");
    }
    [TestMethod]
    [TestCategory("UT376-05")]
    public void UT376_05_SubjectSummaryQuery_ApprovedSubjectsDoNotRequireTenReports_ApprovedSubjectsDoNotRequireTenReports()
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var repository = new ReportRepository(db);
        var method = typeof(ReportRepository).GetMethod("SubjectSummaryQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<ReportSubjectData>)method.Invoke(repository, new object?[] { null, null, "valid" })!;
        var sql = query.ToQueryString();
        StringAssert.Contains(sql, "'valid'");
        Assert.IsFalse(sql.Contains(">= 10"));
    }
    [TestMethod]
    [DataRow("user", DisplayName = "UT375_03_SubjectReportsQuery_SubjectDrilldownTranslatesToAServerFilteredQueryUser_SubjectDrilldownTranslatesToAServerFilteredQuery")]
    [DataRow("staff", DisplayName = "UT375_01_SubjectReportsQuery_SubjectDrilldownTranslatesToAServerFilteredQueryStaff_SubjectDrilldownTranslatesToAServerFilteredQuery")]
    [DataRow("unassigned", DisplayName = "UT375_02_SubjectReportsQuery_SubjectDrilldownTranslatesToAServerFilteredQueryUnassigned_SubjectDrilldownTranslatesToAServerFilteredQuery")]
    public void SubjectDrilldown_TranslatesToAServerFilteredQuery(string type)
    {
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused", o => o.UseNetTopologySuite()).Options);
        var repository = new ReportRepository(db);
        var method = typeof(ReportRepository).GetMethod("SubjectReportsQuery", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var query = (IQueryable<SOS.DAL.Entities.Report>)method.Invoke(repository, new object?[] { type, type == "unassigned" ? Guid.Empty : Guid.NewGuid(), "active" })!;
        var sql = query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.ReportId).Take(20).ToQueryString();
        StringAssert.Contains(sql, "WHERE"); StringAssert.Contains(sql, "pending"); StringAssert.Contains(sql, "reviewing");
    }
}
