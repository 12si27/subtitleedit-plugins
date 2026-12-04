using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal readonly record struct KiwiDownloadProgress(long Downloaded, long Total, bool Installing)
{
    internal double Percent => Total > 0 ? 100.0 * Downloaded / Total : 0;
}

internal static class KiwiInstaller
{
    internal static async Task InstallAsync(KiwiPackage package, string destination, UiStrings strings,
        IProgress<KiwiDownloadProgress>? progress, CancellationToken cancellationToken, bool replaceIncomplete = false)
    {
        destination = Path.GetFullPath(destination);
        var parent = Path.GetDirectoryName(destination) ?? throw new IOException("Invalid Kiwi installation directory.");
        Directory.CreateDirectory(parent);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));

        // Keep simultaneous plugin processes from replacing each other's installation.
        using var installLock = await AcquireLockAsync(destination + ".lock", timeout.Token);
        if (KiwiAssets.IsComplete(destination, package))
        {
            try
            {
                KiwiAssets.ValidateModel(Path.Combine(destination, KiwiAssets.ModelDirectory), strings, timeout.Token);
                return;
            }
            catch (InvalidDataException) when (replaceIncomplete)
            {
                // A damaged cache can be replaced; an explicitly supplied directory cannot.
            }
        }

        if (Directory.Exists(destination) && !replaceIncomplete && Directory.EnumerateFileSystemEntries(destination).Any())
        {
            throw new IOException("The Kiwi installation directory is not empty.");
        }

        var staging = Path.Combine(parent, ".kiwi-" + Guid.NewGuid().ToString("N"));
        var extracted = Path.Combine(staging, "extracted");
        var total = package.Size + KiwiAssets.ModelArchiveSize;
        try
        {
            Directory.CreateDirectory(extracted);
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            var library = Path.Combine(staging, package.Archive);
            var model = Path.Combine(staging, KiwiAssets.ModelArchive);

            await DownloadArchiveAsync(client, new Uri(KiwiAssets.ReleaseUrl + package.Archive), library,
                package.Size, package.Sha256, 0, total, progress, timeout.Token);
            await DownloadArchiveAsync(client, new Uri(KiwiAssets.ReleaseUrl + KiwiAssets.ModelArchive), model,
                KiwiAssets.ModelArchiveSize, KiwiAssets.ModelArchiveHash, package.Size, total, progress, timeout.Token);

            progress?.Report(new KiwiDownloadProgress(total, total, true));
            await ExtractLibraryAsync(library, package, extracted, timeout.Token);
            await ExtractModelAsync(model, extracted, timeout.Token);
            if (!KiwiAssets.IsComplete(extracted, package))
            {
                throw new InvalidDataException("The Kiwi release is missing required files.");
            }

            KiwiAssets.ValidateModel(Path.Combine(extracted, KiwiAssets.ModelDirectory), strings, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();

            // All network content is verified before it can reach the active directory.
            // The staging directory is on the same volume, so promotion is a rename.
            if (Directory.Exists(destination))
            {
                if (!replaceIncomplete && Directory.EnumerateFileSystemEntries(destination).Any())
                {
                    throw new IOException("The Kiwi installation directory is not empty.");
                }

                Directory.Delete(destination, recursive: replaceIncomplete);
            }

            Directory.Move(extracted, destination);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static async Task<FileStream> AcquireLockAsync(string path, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (File.Exists(path))
            {
                await Task.Delay(250, cancellationToken);
            }
        }
    }

    internal static async Task DownloadArchiveAsync(HttpClient client, Uri uri, string path, long expectedSize,
        string expectedHash, long offset, long total, IProgress<KiwiDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        progress?.Report(new KiwiDownloadProgress(offset, total, false));
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != expectedSize)
        {
            throw new InvalidDataException("Unexpected Kiwi archive size.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[128 * 1024];
        long received = 0;
        var lastPercent = -1;
        int count;
        while ((count = await source.ReadAsync(buffer, cancellationToken)) != 0)
        {
            received += count;
            if (received > expectedSize)
            {
                throw new InvalidDataException("Unexpected Kiwi archive size.");
            }

            hash.AppendData(buffer, 0, count);
            await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            var state = new KiwiDownloadProgress(offset + received, total, false);
            if ((int)state.Percent != lastPercent)
            {
                lastPercent = (int)state.Percent;
                progress?.Report(state);
            }
        }

        if (received != expectedSize ||
            !Convert.ToHexString(hash.GetHashAndReset()).Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Kiwi archive SHA-256 verification failed.");
        }
    }

    private static async Task ExtractLibraryAsync(string archive, KiwiPackage package, string destination,
        CancellationToken cancellationToken)
    {
        var target = Path.Combine(destination, package.LibraryName);
        if (package.Archive.EndsWith(".zip", StringComparison.Ordinal))
        {
            using var zip = ZipFile.OpenRead(archive);
            var entry = zip.GetEntry(package.ArchiveEntry) ?? throw new InvalidDataException("Kiwi library is missing.");
            await using var source = entry.Open();
            await CopyFileAsync(source, target, cancellationToken);
            return;
        }

        await using var file = File.OpenRead(archive);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        while (await tar.GetNextEntryAsync(cancellationToken: cancellationToken) is { } item)
        {
            if (ArchiveName(item.Name) == package.ArchiveEntry && IsRegularFile(item))
            {
                await CopyFileAsync(item.DataStream!, target, cancellationToken);
                return;
            }
        }

        throw new InvalidDataException("Kiwi library is missing.");
    }

    private static async Task ExtractModelAsync(string archive, string destination, CancellationToken cancellationToken)
    {
        var model = Path.Combine(destination, KiwiAssets.ModelDirectory);
        Directory.CreateDirectory(model);
        var wanted = KiwiAssets.ModelFiles.ToDictionary(file => "models/cong/base/" + file.Name, file => file.Name);
        await using var file = File.OpenRead(archive);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var tar = new TarReader(gzip);

        // Extract only the files the pinned model uses. Never trust archive paths as output paths.
        while (await tar.GetNextEntryAsync(cancellationToken: cancellationToken) is { } item)
        {
            if (IsRegularFile(item) && wanted.TryGetValue(ArchiveName(item.Name), out var name))
            {
                await CopyFileAsync(item.DataStream!, Path.Combine(model, name), cancellationToken);
            }
        }
    }

    private static string ArchiveName(string name) => name.StartsWith("./", StringComparison.Ordinal) ? name[2..] : name;

    private static bool IsRegularFile(TarEntry item) =>
        (item.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile) && item.DataStream is not null;

    private static async Task CopyFileAsync(Stream source, string path, CancellationToken cancellationToken)
    {
        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(target, cancellationToken);
    }
}
