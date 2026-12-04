using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed record KiwiPackage(
    string Rid, string Archive, string Sha256, long Size, string ArchiveEntry, string LibraryName);

internal static class KiwiAssets
{
    internal const string ModelArchive = "kiwi_model_v" + Kiwi.Version + "_base.tgz";
    internal const string ModelArchiveHash = "2b32096ce9f48da6aaaf486db01ff46834e7e3dcb92f507879d35e3d2180a2dc";
    internal const long ModelArchiveSize = 87967198;
    internal const string ReleaseUrl = "https://github.com/bab2min/Kiwi/releases/download/v" + Kiwi.Version + "/";
    internal static string ModelDirectory => Path.Combine("models", "cong", "base");

    internal static readonly (string Name, string Hash)[] ModelFiles =
    [
        ("combiningRule.txt", "B86B2AC68B570345CAA7C583A928A03D449A6C985D2F23C5DDE611DE978DD424"),
        ("cong.mdl", "5F64105E45F04E5313F41C0FF1DB5FE629780C8076C4A6FD3B1B2CF78C2CC934"),
        ("default.dict", "A9DDDF06A6E45CDEA7B76839CA3D7ECFE25682DA6240BD17E586CC3CC85129B6"),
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
            "8c192e59f0c9c9cead291acbdb5b78495a6f6a35f19d270abea161d26706a174", 76258307,
            "lib/libkiwi.so." + Kiwi.Version, "libkiwi.so"),
        "win-x64" => new(rid, "kiwi_win_x64_v" + Kiwi.Version + ".zip",
            "f7f38f04dcba1b5192c7bcc16e9d948620d44e603e80d296db0a5b60dc756d85", 39222663,
            "lib/kiwi.dll", "kiwi.dll"),
        "osx-arm64" => new(rid, "kiwi_mac_arm64_v" + Kiwi.Version + ".tgz",
            "969d20b34ba8706378f005cb3543f8183d5d0ed70cd35949c3dea09139c56272", 42867048,
            "lib/libkiwi." + Kiwi.Version + ".dylib", "libkiwi.dylib"),
        "osx-x64" => new(rid, "kiwi_mac_x86_64_v" + Kiwi.Version + ".tgz",
            "698e3130f9925384dd730cfbda66b075ce1aa48d9db256a191a7a5f1f681f1f2", 104932240,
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

    internal static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, "kiwi-" + Kiwi.Version);

    internal static bool IsComplete(string directory, KiwiPackage package) =>
        IsNonEmptyFile(Path.Combine(directory, package.LibraryName)) &&
        ModelFiles.All(file => IsNonEmptyFile(Path.Combine(directory, ModelDirectory, file.Name)));

    internal static bool HasLocalAssets(KiwiPackage package) =>
        HasEnvironmentOverride || IsComplete(DefaultDirectory, package);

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
