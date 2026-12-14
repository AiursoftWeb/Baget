using Aiursoft.BaGet.Core.Entities;
using Aiursoft.BaGet.Core.Indexing;
using Aiursoft.BaGet.Core.Upstream;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NuGet.Versioning;
using Xunit;
using Assert = Xunit.Assert;

// ReSharper disable InconsistentNaming

namespace Aiursoft.BaGet.Core.Tests.Services;

public class PackageServiceMirrorTests
{
    [Fact]
    public async Task ExistsAsync_WhenIndexerReportsAlreadyExists_ReturnsTrue()
    {
        var path = SqliteTestDb.NewDbPath();
        try
        {
            var target = await CreateServiceWithConcurrentWinnerAsync(path);

            Assert.True(await target.ExistsAsync(
                "Test.Package",
                NuGetVersion.Parse("1.0.0"),
                TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task FindPackageOrNullAsync_WhenIndexerReportsAlreadyExists_ReturnsPackage()
    {
        var path = SqliteTestDb.NewDbPath();
        try
        {
            var target = await CreateServiceWithConcurrentWinnerAsync(path);

            var found = await target.FindPackageOrNullAsync(
                "Test.Package",
                NuGetVersion.Parse("1.0.0"),
                TestContext.Current.CancellationToken);

            Assert.NotNull(found);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task<PackageService> CreateServiceWithConcurrentWinnerAsync(string path)
    {
        var context = SqliteTestDb.CreateContext(path);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);

        var db = new PackageDatabase(context);
        var winner = SqliteTestDb.MakePackage("Test.Package", "1.0.0");

        return new PackageService(
            db,
            new FakeUpstream(),
            new ConcurrentWinnerIndexer(db, winner),
            NullLogger<PackageService>.Instance);
    }

    /// <summary>
    /// Upstream that always serves a package stream, so MirrorAsync proceeds to indexing.
    /// </summary>
    private sealed class FakeUpstream : IUpstreamClient
    {
        public Task<IReadOnlyList<NuGetVersion>> ListPackageVersionsAsync(string id, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<NuGetVersion>>([]);

        public Task<IReadOnlyList<Package>> ListPackagesAsync(string id, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Package>>([]);

        public Task<Stream> DownloadPackageOrNullAsync(string id, NuGetVersion version, CancellationToken cancellationToken)
            => Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    }

    /// <summary>
    /// Simulates the concurrent-winner race: "another request" commits the row, and this
    /// request observes PackageAlreadyExists — exactly what happens during a cold restore
    /// when two clients fetch the same missing package at once.
    /// </summary>
    private sealed class ConcurrentWinnerIndexer(PackageDatabase db, Package winner) : IPackageIndexingService
    {
        public async Task<PackageIndexingResult> IndexAsync(Stream stream, CancellationToken cancellationToken)
        {
            await db.AddAsync(winner, cancellationToken);
            return PackageIndexingResult.PackageAlreadyExists;
        }
    }
}
