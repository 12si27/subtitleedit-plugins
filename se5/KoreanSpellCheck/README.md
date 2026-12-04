# Korean Spell Check (Subtitle Edit 5 plugin)

Checks Korean subtitles for spelling, spacing, and grammar using [Kiwi](https://github.com/bab2min/Kiwi). The preview highlights each issue and shows a suggested correction with a short explanation.

| Original | Suggestion |
| --- | --- |
| `그떄 그시절` | `그때 그 시절` |
| `되요` | `돼요` |
| `됬어` | `됐어` |
| `책를 읽었어` | `책을 읽었어` |

## Use

Select the subtitles you want to check and open **Plugins → Korean Spell Check**. Check the suggestions you want to apply. Subtitle Edit applies them as one undo step and preserves timing, styles, tags, and line breaks.

The plugin checks each subtitle entry independently. The spacing check suggests missing spaces at clear word boundaries.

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
