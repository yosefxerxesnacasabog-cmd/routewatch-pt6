using System.Net;
using Microsoft.VisualBasic.FileIO;
using Microsoft.EntityFrameworkCore;
using RouteWatch.Core;
using RouteWatch.Desktop;
using Xunit;

namespace RouteWatch.Tests;

public sealed class ShipmentTests
{
    private const string Address = "http://example.test";
    private const string Branch = "BR-001";
    private const string OtherBranch = "BR-002";

    [Fact]
    public async Task TC01_ValidResponseAndWrongBranch()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();

        Assert.Equal(2, await Refresh(env, "branch-001.json"));
        Assert.Equal(Address + "/api/shipments?branchCode=BR-001", env.Handler.LastRequest?.AbsoluteUri);
        var saved = await env.Service.GetBranchAsync(Branch);
        AssertBranchOne(saved);

        await Assert.ThrowsAsync<InvalidDataException>(() => Refresh(env, "branch-002.json"));
        Assert.Equal(Snapshot(saved), Snapshot(await env.Service.GetBranchAsync(Branch)));
        Assert.Empty(await env.Service.GetBranchAsync(OtherBranch));

        env.Handler.Body = TestEnvironment.Fixture("branch-001.json")
            .Replace("\"trackingNumber\":\"TRACK-02\",\"branchCode\":\"BR-001\"",
                "\"trackingNumber\":\"TRACK-02\",\"branchCode\":\"BR-002\"");
        await Assert.ThrowsAsync<InvalidDataException>(() => env.Service.RefreshAsync(Address, Branch));
        Assert.Equal(Snapshot(saved), Snapshot(await env.Service.GetBranchAsync(Branch)));
        Assert.Empty(await env.Service.GetBranchAsync(OtherBranch));
    }

    [Fact]
    public async Task TC02_HttpErrorPreservesRecords()
    {
        await using var env = new TestEnvironment();
        await Seed(env);
        var before = Snapshot(await env.Service.GetBranchAsync(Branch));

        env.Handler.Status = HttpStatusCode.ServiceUnavailable;
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Refresh(env, "empty-001.json"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal(before, Snapshot(await env.Service.GetBranchAsync(Branch)));
    }

    [Fact]
    public async Task TC03_InvalidJsonPreservesRecords()
    {
        await using var env = new TestEnvironment();
        await Seed(env);
        var before = Snapshot(await env.Service.GetBranchAsync(Branch));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => Refresh(env, "invalid.json"));
        Assert.Contains("invalid JSON", error.Message);
        Assert.Equal(before, Snapshot(await env.Service.GetBranchAsync(Branch)));
    }

    [Fact]
    public async Task TC04_RepeatedUpdatedAndEmptyResponses()
    {
        await using var env = new TestEnvironment();
        await Seed(env);
        var first = await env.Service.GetBranchAsync(Branch);
        AssertBranchOne(first);

        Assert.Equal(2, await Refresh(env, "branch-001.json"));
        Assert.Equal(Snapshot(first), Snapshot(await env.Service.GetBranchAsync(Branch)));

        Assert.Equal(2, await Refresh(env, "branch-001-update.json"));
        var updated = await env.Service.GetBranchAsync(Branch);
        Assert.Collection(updated,
            s =>
            {
                Assert.Equal(first[0].Id, s.Id);
                AssertShipment(s, "TRACK-01", Branch, "Cagayan de Oro", "Valencia", "Delivered", Utc(12, 10));
            },
            s => Assert.Equal(Snapshot([first[1]])[0], Snapshot([s])[0]),
            s => AssertShipment(s, "TRACK-03", Branch, "Iligan", "Butuan", "Exception", Utc(12, 11)));
        Assert.Equal(3, updated.Select(s => (s.BranchCode, s.TrackingNumber)).Distinct().Count());

        Assert.Equal(0, await Refresh(env, "empty-001.json"));
        Assert.Equal(Snapshot(updated), Snapshot(await env.Service.GetBranchAsync(Branch)));
    }

    [Fact]
    public async Task TC05_BranchIsolation()
    {
        await using var env = new TestEnvironment();
        await Seed(env);
        Assert.Equal(1, await Refresh(env, "branch-002.json", OtherBranch));
        AssertBranchOne(await env.Service.GetBranchAsync(Branch));
        AssertShipment(Assert.Single(await env.Service.GetBranchAsync(OtherBranch)),
            "TRACK-01", OtherBranch, "Davao", "Tagum", "Delivered", Utc(11, 8));

        var vm = new MainViewModel(env.Service);
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.Equal("Branch BR-001", vm.LoadedBranchLabel);
        AssertCounts(vm, new(2, 1, 1, 0, 0));
        vm.SelectedStatus = "Delivered";
        Assert.Empty(vm.VisibleShipments);

        vm.BranchCode = OtherBranch;
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.Equal("Branch BR-002", vm.LoadedBranchLabel);
        AssertShipment(Assert.Single(vm.VisibleShipments),
            "TRACK-01", OtherBranch, "Davao", "Tagum", "Delivered", Utc(11, 8));
        AssertCounts(vm, new(1, 0, 0, 1, 0));
    }

    [Fact]
    public async Task TC06_FilterKeepsFullBranchSummary()
    {
        await using var env = new TestEnvironment();
        await Seed(env);
        var vm = new MainViewModel(env.Service);
        await vm.LoadCommand.ExecuteAsync(null);

        var expected = new ShipmentSummary(2, 1, 1, 0, 0);
        Assert.Equal(new[] { "TRACK-01", "TRACK-02" }, vm.VisibleShipments.Select(s => s.TrackingNumber));
        AssertCounts(vm, expected);

        vm.SelectedStatus = "InTransit";
        Assert.Equal("TRACK-02", Assert.Single(vm.VisibleShipments).TrackingNumber);
        Assert.Equal(1, vm.VisibleCount);
        AssertCounts(vm, expected);

        vm.SelectedStatus = "All";
        Assert.Equal(new[] { "TRACK-01", "TRACK-02" }, vm.VisibleShipments.Select(s => s.TrackingNumber));
        Assert.Equal(2, vm.VisibleCount);
        AssertCounts(vm, expected);
    }

    [Fact]
    public async Task TC07_CsvExportsOnlyDisplayedRows()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json")
            .Replace("Depot, North", "Depot, North\\nWarehouse");
        await env.Service.RefreshAsync(Address, Branch);
        var path = Path.Combine(Path.GetTempPath(), $"routewatch-{Guid.NewGuid():N}.csv");
        try
        {
            var vm = new MainViewModel(env.Service) { ChooseExportFileAsync = _ => Task.FromResult<string?>(path) };
            await vm.LoadCommand.ExecuteAsync(null);
            vm.SelectedStatus = "InTransit";
            await vm.ExportCommand.ExecuteAsync(null);

            using var csv = new TextFieldParser(path) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
            csv.SetDelimiters(",");
            Assert.Equal(new[] { "TrackingNumber", "Origin", "Destination", "Status", "LastUpdatedUtc" }, csv.ReadFields());
            Assert.Equal(new[] { "TRACK-02", "Depot, North\nWarehouse", "Dock \"A\"", "InTransit", "2026-11-10T09:15:00Z" },
                csv.ReadFields()!.Select(value => value.Replace("\r\n", "\n")));
            Assert.True(csv.EndOfData);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task TC08_RecordsPersistInNewSession()
    {
        await using var env = new TestEnvironment();
        await Seed(env);
        var saved = Snapshot(await env.Service.GetBranchAsync(Branch));
        env.Client.Dispose();

        // Each call uses a new context. This session also has its own client and service.
        using var newClient = new HttpClient(new FakeHttpHandler());
        var reopened = new ShipmentService(newClient, env.Options);
        await reopened.InitializeAsync();
        var records = await reopened.GetBranchAsync(Branch);
        AssertBranchOne(records);
        Assert.Equal(saved, Snapshot(records));
    }

    [Fact]
    public async Task LegacyDatabaseKeepsLatestRecordPerBranch()
    {
        await using var env = new TestEnvironment();
        await using (var db = new ShipmentDb(env.Options))
        {
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("""
                DROP INDEX UX_Shipments_BranchCode_TrackingNumber;
                CREATE INDEX IX_Shipments_BranchCode_TrackingNumber ON Shipments (BranchCode, TrackingNumber);
                """);
            db.AddRange(
                new Shipment { Id = 1, BranchCode = Branch, TrackingNumber = "SAME", LastUpdatedUtc = Utc(11, 8) },
                new Shipment { Id = 2, BranchCode = Branch, TrackingNumber = "SAME", LastUpdatedUtc = Utc(10, 8) },
                new Shipment { Id = 3, BranchCode = OtherBranch, TrackingNumber = "SAME", LastUpdatedUtc = Utc(10, 8) });
            await db.SaveChangesAsync();
        }

        await env.Service.InitializeAsync();
        await env.Service.InitializeAsync();
        Assert.Equal(1, Assert.Single(await env.Service.GetBranchAsync(Branch)).Id);
        Assert.Equal(3, Assert.Single(await env.Service.GetBranchAsync(OtherBranch)).Id);

        await using var reopened = new ShipmentDb(env.Options);
        reopened.Add(new Shipment { BranchCode = Branch, TrackingNumber = "SAME", LastUpdatedUtc = Utc(12, 8) });
        await Assert.ThrowsAsync<DbUpdateException>(() => reopened.SaveChangesAsync());
    }

    private static async Task Seed(TestEnvironment env)
    {
        await env.Service.InitializeAsync();
        await Refresh(env, "branch-001.json");
    }

    private static Task<int> Refresh(TestEnvironment env, string fixture, string branch = Branch)
    {
        env.Handler.Body = TestEnvironment.Fixture(fixture);
        return env.Service.RefreshAsync(Address, branch);
    }

    private static void AssertBranchOne(IEnumerable<Shipment> records) => Assert.Collection(records,
        s => AssertShipment(s, "TRACK-01", Branch, "Cagayan de Oro", "Valencia", "Pending", Utc(10, 8, 30)),
        s => AssertShipment(s, "TRACK-02", Branch, "Depot, North", "Dock \"A\"", "InTransit", Utc(10, 9, 15)));

    private static void AssertShipment(Shipment s, string number, string branch, string origin, string destination,
        string status, DateTimeOffset updated)
    {
        Assert.Equal((number, branch, origin, destination, status),
            (s.TrackingNumber, s.BranchCode, s.Origin, s.Destination, s.Status));
        Assert.True(updated.EqualsExact(s.LastUpdatedUtc));
    }

    private static DateTimeOffset Utc(int day, int hour, int minute = 0) =>
        new(2026, 11, day, hour, minute, 0, TimeSpan.Zero);

    private static ShipmentSummary Counts(MainViewModel vm) =>
        new(vm.TotalCount, vm.PendingCount, vm.InTransitCount, vm.DeliveredCount, vm.ExceptionCount);

    private static void AssertCounts(MainViewModel vm, ShipmentSummary expected) => Assert.Equal(expected, Counts(vm));

    private static (int, string, string, string, string, string, long, TimeSpan)[] Snapshot(IEnumerable<Shipment> shipments) =>
        shipments.Select(s => (s.Id, s.BranchCode, s.TrackingNumber, s.Origin, s.Destination, s.Status,
            s.LastUpdatedUtc.Ticks, s.LastUpdatedUtc.Offset)).ToArray();
}

