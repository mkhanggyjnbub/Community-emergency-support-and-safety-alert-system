using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Architecture;

[TestClass]
public sealed class SupportPointSchemaContractTests
{
    private static readonly string[] ExpectedEventTypes =
    [
        "account_initialization",
        "manual_adjustment",
        "rescue_reward",
        "violation_penalty",
        "restoration",
        "reinstatement_adjustment"
    ];

    [TestMethod]
    public void BackendEventVocabulary_IsCanonicalAndComplete()
    {
        CollectionAssert.AreEquivalent(
            ExpectedEventTypes,
            SupportPointHistoryEventTypes.All.ToArray());
    }

    [TestMethod]
    public async Task DatabaseScripts_UseTheSameEventAndSourceVocabulary()
    {
        var root = FindRepositoryRoot();
        var paths = new[]
        {
            Path.Combine(root, "Database", "production_migration.sql"),
            Path.Combine(root, "Database", "migrations", "20261125_align_support_point_history_constraints.sql"),
            Path.Combine(root, "Backend", "Database", "20261123_supporter_lifecycle_json.sql")
        };

        foreach (var path in paths)
        {
            var sql = await File.ReadAllTextAsync(path);
            var eventConstraint = ConstraintDefinition(sql, "ck_support_history_event_type");
            var sourceConstraint = ConstraintDefinition(sql, "ck_support_history_source");

            foreach (var eventType in ExpectedEventTypes)
            {
                StringAssert.Contains(eventConstraint, $"'{eventType}'", path);
                StringAssert.Contains(sourceConstraint, $"event_type = '{eventType}'", path);
            }
        }
    }

    [TestMethod]
    public async Task DatabaseScripts_DoNotCreateTheLegacyInitializationTrigger()
    {
        var root = FindRepositoryRoot();
        foreach (var path in new[]
        {
            Path.Combine(root, "Database", "migrations", "20261125_align_support_point_history_constraints.sql"),
            Path.Combine(root, "Backend", "Database", "20261123_supporter_lifecycle_json.sql")
        })
        {
            var sql = await File.ReadAllTextAsync(path);
            StringAssert.Contains(sql, "DROP TRIGGER IF EXISTS trg_initialize_supporter_points", path);
            Assert.IsFalse(
                sql.Contains("CREATE TRIGGER trg_initialize_supporter_points", StringComparison.OrdinalIgnoreCase),
                path);
        }
    }

    [TestMethod]
    public async Task DatabaseScripts_RestrictTheRescueSourceIndexToRescueRewards()
    {
        var root = FindRepositoryRoot();
        foreach (var path in new[]
        {
            Path.Combine(root, "Database", "production_migration.sql"),
            Path.Combine(root, "Database", "migrations", "20261125_align_support_point_history_constraints.sql")
        })
        {
            var sql = await File.ReadAllTextAsync(path);
            var index = DefinitionFrom(
                sql,
                "CREATE UNIQUE INDEX ux_support_history_rescue_event");
            StringAssert.Contains(index, "WHERE event_type = 'rescue_reward'", path);
            Assert.IsFalse(index.Contains("performance_bonus", StringComparison.OrdinalIgnoreCase), path);
        }
    }

    private static string ConstraintDefinition(string sql, string name)
    {
        var start = sql.IndexOf($"ADD CONSTRAINT {name}", StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            start = sql.IndexOf($"CONSTRAINT {name}", StringComparison.OrdinalIgnoreCase);
        Assert.IsGreaterThanOrEqualTo(0, start, $"Constraint {name} was not found.");

        var end = sql.IndexOf(";", start);
        Assert.IsGreaterThan(start, end, $"Constraint {name} is incomplete.");
        return sql[start..end];
    }

    private static string DefinitionFrom(string sql, string marker)
    {
        var start = sql.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        Assert.IsGreaterThanOrEqualTo(0, start, $"{marker} was not found.");
        var end = sql.IndexOf(";", start);
        Assert.IsGreaterThan(start, end, $"{marker} is incomplete.");
        return sql[start..end];
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "Database", "production_migration.sql")))
            directory = directory.Parent;
        Assert.IsNotNull(directory, "Repository root was not found from the test output directory.");
        return directory.FullName;
    }
}
