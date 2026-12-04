using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed record KiwiPackage(
    string Rid, string Archive, string Sha256, long Size, string ArchiveEntry, string LibraryName);

internal static class KiwiAssets
{
    internal const string ModelArchive = "kiwi_model_v" + Kiwi.Version + "_base.tgz";
    internal const string ModelArchiveHash = "50d163e1af817444ef21f7ec5ea07ef69fb347282d57a6b49260f2039d4dc346";
    internal const long ModelArchiveSize = 87967233;
    internal const string ReleaseUrl = "https://github.com/bab2min/Kiwi/releases/download/v" + Kiwi.Version + "/";
    internal static string ModelDirectory => Path.Combine("models", "cong", "base");

    internal static readonly (string Name, string Hash)[] ModelFiles =
    [
        ("combiningRule.txt", "4F78771DAA3DD8A52AA0B5C8824396578ECE8E8BBAA11CF3ADD82721B046BC15"),
        ("cong.mdl", "5F64105E45F04E5313F41C0FF1DB5FE629780C8076C4A6FD3B1B2CF78C2CC934"),
        ("default.dict", "D4293E44B2588D0C3AABBCE607A0F41AD3534ABD31B34139847B127254E01549"),
        ("dialect.dict", "BB6F0AB37DBFCC0FD33DC679121218D24725AE438F31BB362F9B24703E93CDA2"),
        ("extract.mdl", "A0C92FFC051E43AE497845CDB8D4C8B9E2F359893CB55C67279C76D1D531EE17"),
        ("multi.dict", "E9EFF7712D163B214C750333A5D388AB77B50EC386AE55B360BABCD24C0C3195"),
        ("nounchr.mdl", "4B687E36836DD60DCB7ADDCFCF369AC082B339BAB76549574AC1CE2B7CCD6836"),
        ("sj.morph", "D0AF27B3863799CC2058F66C8058CB2BC0D16E8AE0DAAF42C7739B4E375523D7"),
        ("typo.dict", "AA15E48FCD32886441FC1FF9719A3109D3192E91D4B67EFBD64260610D68322D"),
    ];


    // Archives and SHA-256 digests from the official, pinned Kiwi release.
    internal static KiwiPackage? PackageFor(string rid) => rid switch
    {
        "linux-x64" => new(rid, "kiwi_lnx_x86_64_v" + Kiwi.Version + ".tgz",
            "534f3b507784ea0f2c26884a13c22f2bfa573f86b6c20b9856feb9050a88f47a", 75394334,
            "lib/libkiwi.so." + Kiwi.Version, "libkiwi.so"),
        "win-x64" => new(rid, "kiwi_win_x64_v" + Kiwi.Version + ".zip",
            "857576c5e8492ec66f8327e35572b20f286b092a8e760fe780ace1a99afc3b30", 38261195,
            "lib/kiwi.dll", "kiwi.dll"),
        "osx-arm64" => new(rid, "kiwi_mac_arm64_v" + Kiwi.Version + ".tgz",
            "510680643980c4af94bee57151020b6373a098bac809084e7cb26080fc5bd9b9", 41371847,
            "lib/libkiwi." + Kiwi.Version + ".dylib", "libkiwi.dylib"),
        "osx-x64" => new(rid, "kiwi_mac_x86_64_v" + Kiwi.Version + ".tgz",
            "9042ea4ca99bbb57c8bd3574b2cb1542958734e1f1de8ff8fe6a6ad05e5f077a", 102887487,
            "lib/libkiwi." + Kiwi.Version + ".dylib", "libkiwi.dylib"),
        _ => null,
    };

    internal static KiwiPackage? CurrentPackage
    {
        get
        {
            var architecture = RuntimeInformation.ProcessArchitecture;
            var os = OperatingSystem.IsWindows() ? "win" :
                OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsMacOS() ? "osx" : "";
            return PackageFor(os + "-" + architecture.ToString().ToLowerInvariant());
        }
    }

    internal static bool HasEnvironmentOverride =>
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Kiwi.LibraryVariable)) ||
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Kiwi.ModelVariable));

    internal static string BundledDirectory => Path.Combine(AppContext.BaseDirectory, "kiwi-" + Kiwi.Version);

    internal static string CacheDirectory(KiwiPackage package)
    {
        var data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrWhiteSpace(data))
        {
            throw new IOException("The local application data directory is unavailable.");
        }

        return Path.Combine(data, "Subtitle Edit", "KoreanSpellCheck", "kiwi-" + Kiwi.Version, package.Rid);
    }

    internal static string DefaultDirectory => CurrentPackage is { } package
        ? IsComplete(BundledDirectory, package) ? BundledDirectory : CacheDirectory(package)
        : BundledDirectory;

    internal static bool IsComplete(string directory, KiwiPackage package) =>
        IsNonEmptyFile(Path.Combine(directory, package.LibraryName)) &&
        ModelFiles.All(file => IsNonEmptyFile(Path.Combine(directory, ModelDirectory, file.Name)));

    internal static bool HasLocalAssets(KiwiPackage package) =>
        HasEnvironmentOverride || IsComplete(BundledDirectory, package) || IsComplete(CacheDirectory(package), package);

    private static bool IsNonEmptyFile(string path) => File.Exists(path) && new FileInfo(path).Length > 0;

    internal static void ValidateModel(string model, UiStrings strings, CancellationToken cancellationToken = default)
    {
        foreach (var (name, hash) in ModelFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.Combine(model, name);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(strings.Format(strings.MissingModelFormat,
                    Kiwi.Version, name, Kiwi.ModelVariable), path);
            }

            using var file = File.OpenRead(path);
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(hash, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(strings.Format(strings.ModelHashMismatchFormat, Kiwi.Version, name));
            }
        }
    }
}
