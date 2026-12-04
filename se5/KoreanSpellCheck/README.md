# Korean Spell Check (Subtitle Edit 5 plugin)

Shows spelling and spacing suggestions from [Kiwi](https://github.com/bab2min/Kiwi) for Korean subtitles.

| Original | Suggestion |
| --- | --- |
| `그떄 그시절` | `그때 그 시절` |
| `가는길이있습니다` | `가는 길이 있습니다` |

## Use

Open **Plugins → Korean Spell Check** and choose **All lines** or **Selected lines** when prompted. The preview shows the full subtitle before and after, with the changes highlighted. Check the subtitles you want to correct. Subtitle Edit applies all changes on those rows as one undo step and preserves timing, styles, tags, and line breaks.

The plugin uses Kiwi’s built-in typo and spacing suggestions. Fuzzy typo matching also considers single-jamo edits when the original form is not already in the dictionary. Before checking, the plugin collects proper nouns recognized by Kiwi's basic analysis across the subtitle and protects matching words from fuzzy-only corrections. This is heuristic and may miss names or suppress valid corrections. A precision-first filter also skips uncertain spacing edits, such as splitting names, accepted auxiliary-verb spellings and common lexical compounds.
The preview UI follows Subtitle Edit’s Korean or English UI language.

## Install

Requires Subtitle Edit 5.4.0 or later. The ZIPs include the .NET runtime for Windows x64, Linux x64, Apple Silicon, and Intel Mac.
On first use, the plugin asks to download the pinned Kiwi release and its model from the official
[Kiwi releases](https://github.com/bab2min/Kiwi/releases). Downloads are
SHA-256 checked and stored in the plugin folder under `KoreanSpellCheck/kiwi-<version>`.
Subsequent runs work offline.

Choose **Download** in the prompt or use the download button in the plugin window.
If the download is interrupted, reopen the plugin or retry the download.

For a manual install, extract the `KoreanSpellCheck` folder from the ZIP into Subtitle Edit’s `Plugins` directory. Enable **Show Plugins menu** under **Options → Settings → Appearance**.

## Build

See the [GitHub Actions workflow](../../.github/workflows/korean-spell-check.yml) for platform builds. For a local Linux x64 build, including Subtitle Edit installed through Flatpak, run these commands from the repository root with the .NET 10 SDK.

```sh
dotnet publish se5/KoreanSpellCheck -c Release -r linux-x64 --self-contained -o /tmp/KoreanSpellCheck
```

For an optional offline/manual installation, prepare the verified assets in the
plugin's `kiwi-<version>` directory using `prepare-kiwi.sh linux-x64 /tmp/KoreanSpellCheck/kiwi-VERSION`
after replacing `VERSION` with the pinned version.
The library/model environment overrides are also supported.
CI exercises the same downloader as the plugin UI via `--prepare-kiwi`.

When updating Kiwi, change `Kiwi.Version` in `Kiwi.cs`. The UI, download URLs and default
installation folder use that version. Also verify and update the archive sizes and SHA-256
hashes in `KiwiAssets.cs`, the archive checksums in `prepare-kiwi.sh`, the model file hashes,
the native C API/ABI, and the bundled license notices before releasing the new version.

Kiwi’s license and third-party notices are included in [`kiwi-licenses`](kiwi-licenses/) and copied into the ZIP.

## Release (maintainers)

After merging into the upstream `main`, run **Build Korean Spell Check (SE5)** from the
Actions tab with `release: true`. Leave `version` blank to bump the minor version, or
specify the current manifest version (e.g. `0.1.0` for the first release or a retry).
The workflow tests and builds the resolved commit, then attaches all four platform ZIPs
to the GitHub release (e.g. `se5-korean-spell-check-v0.1`).

Once the release exists, add or update the Korean Spell Check entry in
[`se5-plugins.json`](../../se5-plugins.json) with the matching manifest version and
release date, and the four release asset URLs keyed by `win-x64`, `linux-x64`,
`osx-x64` and `osx-arm64`. This makes the release installable via Subtitle Edit's
online plugin manager. Keep the index unchanged until the release assets are available.
