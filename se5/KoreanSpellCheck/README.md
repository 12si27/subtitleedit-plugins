# Korean Spell Check (Subtitle Edit 5 plugin)

Shows spelling and spacing suggestions from [Kiwi](https://github.com/bab2min/Kiwi) for Korean subtitles.

| Original | Suggestion |
| --- | --- |
| `그떄 그시절` | `그때 그 시절` |
| `가는길이있습니다` | `가는 길이 있습니다` |

## Use

Open **Plugins → Korean Spell Check** and choose **All lines** or **Selected lines** when prompted. The preview shows the full subtitle before and after, with the changes highlighted. Check the subtitles you want to correct. Subtitle Edit applies all changes on those rows as one undo step and preserves timing, styles, tags, and line breaks.

The plugin checks each subtitle entry independently and uses Kiwi’s built-in typo and spacing suggestions. A precision-first filter skips uncertain edits, such as splitting names, accepted auxiliary-verb spellings and common lexical compounds.
The preview UI follows Subtitle Edit’s Korean or English UI language.

## Install

Requires Subtitle Edit 5.4.0 or later. The ZIPs include the .NET runtime, Kiwi 0.24.1, and its model for Windows x64, Linux x64, Apple Silicon, and Intel Mac. The plugin works offline after installation.

For a manual install, extract the `KoreanSpellCheck` folder from the ZIP into Subtitle Edit’s `Plugins` directory. Enable **Show Plugins menu** under **Options → Settings → Appearance**.

## Build

See the [GitHub Actions workflow](../../.github/workflows/korean-spell-check.yml) for platform builds. For a local Linux x64 build, including Subtitle Edit installed through Flatpak, run these commands from the repository root with the .NET 10 SDK.

```sh
dotnet publish se5/KoreanSpellCheck -c Release -r linux-x64 --self-contained -o /tmp/KoreanSpellCheck
bash se5/KoreanSpellCheck/prepare-kiwi.sh linux-x64 /tmp/KoreanSpellCheck/kiwi-0.24.1
```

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
