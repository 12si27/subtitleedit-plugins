using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed class Kiwi : IDisposable
{
    internal const string Version = "0.24.1";
    internal const string LibraryVariable = "KOREAN_SPELL_CHECK_KIWI_LIBRARY";
    internal const string ModelVariable = "KOREAN_SPELL_CHECK_KIWI_MODEL";
    private const int BuildDefaultWithCong = 15 | 0x0400;
    private const int MatchAll = 0x3f | (1 << 23);
    private const int BasicTypoSet = 1;

    private static readonly (string Name, string Hash)[] ModelFiles =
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

    private static UiStrings _resolverStrings = UiStrings.For(null);
    private readonly UiStrings _strings;
    private nint _handle;
    private nint _typos;

    static Kiwi()
    {
        NativeLibrary.SetDllImportResolver(typeof(Kiwi).Assembly, (name, _, _) =>
        {
            if (name != Native.Library)
            {
                return 0;
            }

            var libraryName = OperatingSystem.IsMacOS() ? "libkiwi.dylib" :
                OperatingSystem.IsWindows() ? "kiwi.dll" : "libkiwi.so";
            var path = GetAssetPath(LibraryVariable, libraryName);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    _resolverStrings.Format(_resolverStrings.MissingLibraryFormat, Version, LibraryVariable), path);
            }

            return NativeLibrary.Load(path);
        });
    }

    internal Kiwi(UiStrings strings)
    {
        _strings = strings;
        _resolverStrings = strings;

        var architecture = RuntimeInformation.ProcessArchitecture;
        var supported = OperatingSystem.IsMacOS()
            ? architecture is Architecture.Arm64 or Architecture.X64
            : architecture == Architecture.X64 && (OperatingSystem.IsLinux() || OperatingSystem.IsWindows());
        if (!supported)
        {
            throw new NotSupportedException(_strings.UnsupportedPlatform);
        }

        var version = Marshal.PtrToStringUTF8(Native.kiwi_version());
        if (version != Version)
        {
            throw new InvalidDataException(_strings.Format(_strings.LibraryVersionMismatchFormat, Version, version ?? string.Empty));
        }

        var model = GetAssetPath(ModelVariable, Path.Combine("models", "cong", "base"));
        foreach (var (name, hash) in ModelFiles)
        {
            var path = Path.Combine(model, name);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    _strings.Format(_strings.MissingModelFormat, Version, name, ModelVariable), path);
            }

            using var file = File.OpenRead(path);
            if (Convert.ToHexString(SHA256.HashData(file)) != hash)
            {
                throw new InvalidDataException(_strings.Format(_strings.ModelHashMismatchFormat, Version, name));
            }
        }

        _handle = RequireHandle(Native.kiwi_init(model, 1, BuildDefaultWithCong, 0));
        try
        {
            // The basic set excludes continual and lengthening corrections.
            _typos = RequireHandle(Native.kiwi_typo_prepare(RequireHandle(Native.kiwi_typo_get_default(BasicTypoSet))));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal string Space(string text)
    {
        var result = RequireHandle(Native.kiwi_space(_handle, text, 0));
        try
        {
            return Marshal.PtrToStringUTF8(result)!;
        }
        finally
        {
            Native.kiwi_free_string(result);
        }
    }

    internal List<Morpheme> Analyze(string text)
    {
        var options = new AnalyzeOptions
        {
            MatchOptions = MatchAll,
            DialectCost = 3,
            TypoTransformer = _typos,
            TypoThreshold = 2.5f,
        };

        // The wide API returns UTF-16 ranges, matching offsets in .NET strings.
        var result = RequireHandle(Native.kiwi_analyze_w(_handle, text, 1, options, 0));
        try
        {
            var count = Native.kiwi_res_word_num(result, 0);
            if (count < 0)
            {
                throw NativeError();
            }

            var tokens = new List<Morpheme>(count);
            for (var index = 0; index < count; index++)
            {
                tokens.Add(new Morpheme(
                    Native.kiwi_res_position(result, 0, index),
                    Native.kiwi_res_length(result, 0, index),
                    Marshal.PtrToStringUni(RequireHandle(Native.kiwi_res_form_w(result, 0, index)))!,
                    Marshal.PtrToStringUTF8(RequireHandle(Native.kiwi_res_tag(result, 0, index)))!,
                    Native.kiwi_res_typo_cost(result, 0, index)));
            }

            return tokens;
        }
        finally
        {
            Native.kiwi_res_close(result);
        }
    }

    public void Dispose()
    {
        if (_typos != 0)
        {
            Native.kiwi_prepared_typo_close(_typos);
            _typos = 0;
        }

        if (_handle != 0)
        {
            Native.kiwi_close(_handle);
            _handle = 0;
        }
    }

    private static string GetAssetPath(string variable, string relativePath) =>
        Path.GetFullPath(Environment.GetEnvironmentVariable(variable) is { Length: > 0 } path
            ? path : Path.Combine(AppContext.BaseDirectory, "kiwi-" + Version, relativePath));

    private nint RequireHandle(nint handle) => handle != 0 ? handle : throw NativeError();

    private InvalidOperationException NativeError() =>
        new(_strings.Format(
            _strings.NativeErrorFormat,
            Marshal.PtrToStringUTF8(Native.kiwi_error()) ?? _strings.UnknownNativeError));

    // kiwi_analyze_option_t is passed by value. Keep the v0.24.1 field order and native alignment.
    [StructLayout(LayoutKind.Sequential)]
    private struct AnalyzeOptions
    {
        public int MatchOptions;
        public nint Blocklist;
        public int OpenEnding;
        public int AllowedDialects;
        public float DialectCost;
        public nint TypoTransformer;
        public float TypoThreshold;
    }

    private static class Native
    {
        public const string Library = "KoreanSpellCheck.Kiwi";

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_version();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_error();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_init([MarshalAs(UnmanagedType.LPUTF8Str)] string modelPath, int threads, int options, int dialects);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_typo_get_default(int set);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_typo_prepare(nint typos);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_prepared_typo_close(nint typos);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_close(nint handle);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_space(nint handle, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, int resetWhitespace);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_free_string(nint value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_analyze_w(nint handle, [MarshalAs(UnmanagedType.LPWStr)] string text, int topN, AnalyzeOptions options, nint pretokenized);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_res_word_num(nint result, int analysis);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_res_position(nint result, int analysis, int token);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_res_length(nint result, int analysis, int token);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_res_form_w(nint result, int analysis, int token);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint kiwi_res_tag(nint result, int analysis, int token);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern float kiwi_res_typo_cost(nint result, int analysis, int token);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int kiwi_res_close(nint result);
    }
}

internal sealed record Morpheme(int Start, int Length, string Form, string Tag, float TypoCost)
{
    internal int End => Start + Length;
}
