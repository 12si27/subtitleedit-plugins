using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SubtitleEdit.Plugins.KoreanSpellCheck.Tests;

public sealed class KiwiInstallerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kiwi-test-" + Guid.NewGuid().ToString("N"));

    public KiwiInstallerTests() => Directory.CreateDirectory(_directory);

    [Theory]
    [InlineData("linux-x64", "libkiwi.so")]
    [InlineData("win-x64", "kiwi.dll")]
    [InlineData("osx-arm64", "libkiwi.dylib")]
    [InlineData("osx-x64", "libkiwi.dylib")]
    public void UsesPinnedPlatformPackages(string rid, string libraryName)
    {
        var package = Assert.IsType<KiwiPackage>(KiwiAssets.PackageFor(rid));
        Assert.Equal(libraryName, package.LibraryName);
        Assert.Contains(Kiwi.Version, package.Archive);
        Assert.Equal(64, package.Sha256.Length);
        Assert.True(package.Size > 0);
    }

    [Fact]
    public void UnsupportedPlatformHasNoPackage() => Assert.Null(KiwiAssets.PackageFor("win-arm64"));

    [Fact]
    public async Task DownloadChecksDigestAndReportsCombinedProgress()
    {
        var bytes = Encoding.UTF8.GetBytes("test archive");
        using var client = new HttpClient(new ResponseHandler(bytes));
        var path = Path.Combine(_directory, "archive");
        var updates = new List<KiwiDownloadProgress>();
        await KiwiInstaller.DownloadArchiveAsync(client, new Uri("https://example.invalid/archive"), path,
            bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)), 100, 100 + bytes.Length,
            new InlineProgress(updates.Add), CancellationToken.None);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(100, updates[0].Downloaded);
        Assert.Equal(100 + bytes.Length, updates[^1].Downloaded);
        Assert.Equal(100.0, updates[^1].Percent);
    }

    [Fact]
    public async Task DownloadRejectsWrongDigest()
    {
        var bytes = Encoding.UTF8.GetBytes("unexpected archive");
        using var client = new HttpClient(new ResponseHandler(bytes));
        await Assert.ThrowsAsync<InvalidDataException>(() => KiwiInstaller.DownloadArchiveAsync(
            client, new Uri("https://example.invalid/archive"), Path.Combine(_directory, "archive"),
            bytes.Length, new string('0', 64), 0, bytes.Length, null, CancellationToken.None));
    }

    [Fact]
    public async Task DownloadRejectsWrongSize()
    {
        var bytes = Encoding.UTF8.GetBytes("unexpected archive");
        using var client = new HttpClient(new ResponseHandler(bytes));
        await Assert.ThrowsAsync<InvalidDataException>(() => KiwiInstaller.DownloadArchiveAsync(
            client, new Uri("https://example.invalid/archive"), Path.Combine(_directory, "archive"),
            bytes.Length - 1, Convert.ToHexString(SHA256.HashData(bytes)), 0, bytes.Length, null, CancellationToken.None));
    }

    [Fact]
    public async Task ExplicitInstallationDoesNotReplaceAnUnrelatedDirectory()
    {
        var destination = Path.Combine(_directory, "occupied");
        Directory.CreateDirectory(destination);
        var sentinel = Path.Combine(destination, "keep.txt");
        File.WriteAllText(sentinel, "keep");
        await Assert.ThrowsAsync<IOException>(() => KiwiInstaller.InstallAsync(
            KiwiAssets.PackageFor("linux-x64")!, destination, UiStrings.For(null), null, CancellationToken.None));
        Assert.Equal("keep", File.ReadAllText(sentinel));
    }

    [Fact]
    public async Task CancelledInstallationDoesNotPublishAnAssetDirectory()
    {
        var destination = Path.Combine(_directory, "cancelled");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => KiwiInstaller.InstallAsync(
            KiwiAssets.PackageFor("linux-x64")!, destination, UiStrings.For(null), null, cancellation.Token));
        Assert.False(Directory.Exists(destination));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private sealed class ResponseHandler(byte[] bytes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
    }

    private sealed class InlineProgress(Action<KiwiDownloadProgress> report) : IProgress<KiwiDownloadProgress>
    {
        public void Report(KiwiDownloadProgress value) => report(value);
    }
}
