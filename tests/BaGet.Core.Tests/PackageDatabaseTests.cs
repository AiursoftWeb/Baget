using Aiursoft.BaGet.Core;
using Aiursoft.BaGet.Core.Entities;
using Aiursoft.BaGet.Database.Sqlite;
using Microsoft.EntityFrameworkCore;
using NuGet.Versioning;
using Xunit;
using Assert = Xunit.Assert;

// ReSharper disable InconsistentNaming

namespace Aiursoft.BaGet.Core.Tests;

public class PackageDatabaseTests
{
    [Fact]
    public async Task AddAsync_DuplicateRow_ReturnsPackageAlreadyExists()
    {
        var path = SqliteTestDb.NewDbPath();
        try
        {
            using var context = SqliteTestDb.CreateContext(path);
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            var db = new PackageDatabase(context);

            Assert.Equal(
                PackageAddResult.Success,
                await db.AddAsync(
                    SqliteTestDb.MakePackage("Test.Package", "1.0.0"),
                    TestContext.Current.CancellationToken));

            // Second insert hits the unique index (Id, Version) → DbUpdateException →
            // exists-recheck path must recognize it as a real duplicate.
            Assert.Equal(
                PackageAddResult.PackageAlreadyExists,
                await db.AddAsync(
                    SqliteTestDb.MakePackage("Test.Package", "1.0.0"),
                    TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task AddAsync_NonDuplicateFailure_ThrowsOriginalException()
    {
        var path = SqliteTestDb.NewDbPath();
        try
        {
            using var context = SqliteTestDb.CreateContext(path);
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            var db = new PackageDatabase(context);

            // NOT NULL violation: no row is created, so this must NOT be reported as
            // PackageAlreadyExists (the old code masked it that way).
            var package = SqliteTestDb.MakePackage("Test.Package", "1.0.0");
            package.Id = null;

            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.AddAsync(package, TestContext.Current.CancellationToken));

            Assert.False(await db.ExistsAsync(
                "Test.Package",
                NuGetVersion.Parse("1.0.0"),
                TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

/// <summary>
/// Temp-file SQLite helpers shared by the Core tests that need a real database.
/// </summary>
internal static class SqliteTestDb
{
    public static string NewDbPath() =>
        Path.Combine(Path.GetTempPath(), $"baget-test-{Guid.NewGuid():N}.db");

    // Pooling=False so the file handle is released on dispose and File.Delete works on Windows.
    public static SqliteContext CreateContext(string path) => new(
        new DbContextOptionsBuilder<SqliteContext>()
            .UseSqlite($"Data Source={path};Pooling=False")
            .Options);

    public static Package MakePackage(string id, string version) => new()
    {
        Id = id,
        Version = NuGetVersion.Parse(version),
        Authors = [],
        Tags = [],
        Description = "test",
        Dependencies = [],
        PackageTypes = [],
        TargetFrameworks = [],
        Listed = true,
        Published = DateTime.UtcNow,
    };
}
