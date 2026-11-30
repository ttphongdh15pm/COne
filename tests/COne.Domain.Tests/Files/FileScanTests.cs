using COne.Domain.Files;

namespace COne.Domain.Tests.Files;

public sealed class FileScanTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);

    private static FileScan Create() => FileScan.Create("attachments/c/u/0123.pdf", Guid.CreateVersion7(), Guid.CreateVersion7(), "rules.pdf", Now);

    [Fact]
    public void Create_starts_pending_and_blocked()
    {
        var scan = Create();

        scan.Status.ShouldBe(FileScanStatus.Pending);
        scan.IsDownloadable.ShouldBeFalse();
        scan.FileName.ShouldBe("rules.pdf");
    }

    [Fact]
    public void Create_falls_back_to_the_key_for_a_missing_name()
    {
        FileScan.Create("covers/c/u/abc.png", Guid.Empty, Guid.Empty, " ", Now).FileName.ShouldBe("abc.png");
    }

    [Fact]
    public void MarkClean_makes_it_downloadable()
    {
        var scan = Create();

        scan.MarkClean(Now);

        scan.IsDownloadable.ShouldBeTrue();
        scan.ScannedAt.ShouldBe(Now);
    }

    [Fact]
    public void MarkInfected_keeps_it_blocked_with_the_virus_name()
    {
        var scan = Create();

        scan.MarkInfected("Eicar-Test-Signature", Now);

        scan.Status.ShouldBe(FileScanStatus.Infected);
        scan.VirusName.ShouldBe("Eicar-Test-Signature");
        scan.IsDownloadable.ShouldBeFalse();
    }

    [Fact]
    public void Errors_keep_it_pending_until_it_is_marked_failed()
    {
        var scan = Create();

        scan.RecordError("SocketException", Now);
        scan.Status.ShouldBe(FileScanStatus.Pending);
        scan.Attempts.ShouldBe(1);

        scan.MarkFailed(Now);

        scan.Status.ShouldBe(FileScanStatus.Failed);
        scan.IsDownloadable.ShouldBeFalse();
    }

    [Fact]
    public void Rescan_only_restarts_a_failed_scan()
    {
        var failed = Create();
        failed.RecordError("SocketException", Now);
        failed.MarkFailed(Now);
        var infected = Create();
        infected.MarkInfected("Eicar-Test-Signature", Now);

        failed.Rescan(Now).ShouldBeTrue();
        infected.Rescan(Now).ShouldBeFalse();

        failed.Status.ShouldBe(FileScanStatus.Pending);
        failed.Attempts.ShouldBe(0);
        infected.Status.ShouldBe(FileScanStatus.Infected);
    }

    [Fact]
    public void MarkFailed_does_not_undo_a_result()
    {
        var scan = Create();
        scan.MarkClean(Now);

        scan.MarkFailed(Now);

        scan.Status.ShouldBe(FileScanStatus.Clean);
    }
}
