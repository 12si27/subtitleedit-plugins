# Korean Spell Check · 한국어 맞춤법 검사

Subtitle Edit 5에서 선택한 자막 항목의 한국어 맞춤법, 띄어쓰기, 문법을 오프라인으로 검사한다. 미리보기에서 문제가 있는 부분과 수정안, 이유를 확인한 뒤 적용할 제안에 체크한다.

0.1.0 개발 빌드는 Kiwi 기본 오타 후보, 형태소 경계가 분명한 공백 추가 후보, `되요 → 돼요`, 목적격 조사 `을/를`, `됬어 → 됐어` 등 네 가지 과거형의 표기 교정 규칙을 제공한다. 장음화 보정은 꺼져 있다. 문장 문맥은 한 자막 항목 안에서 읽으며, 화자 표시나 빈 줄이 있는 곳에서는 나누어 읽는다.

## 개발 빌드 설치

Subtitle Edit 5.4.0 이상이 필요하다. GitHub Actions에서 받은 플랫폼별 ZIP에는 .NET 런타임이 들어 있다. 대상은 `linux-x64`, `win-x64`, `osx-arm64`(Apple Silicon), `osx-x64`(Intel)이다. 직접 빌드할 때는 .NET 10 SDK가, 그렇게 빌드한 플러그인을 실행할 때는 SE에서 찾을 수 있는 같은 아키텍처의 .NET 10 런타임이 필요하다.

1. Actions의 **Build Korean Spell Check (SE5)** 실행 결과에서 운영체제에 맞는 아티팩트를 받고, 그 안의 ZIP에서 `KoreanSpellCheck/` 폴더를 꺼낸다. 직접 빌드하려면 저장소 루트에서 `dotnet publish se5/KoreanSpellCheck -c Release -o /tmp/KoreanSpellCheck`를 실행한다. 준비한 폴더를 SE 설정 폴더의 `Plugins/KoreanSpellCheck/`에 복사한다. Fedora 기본 경로는 `~/.config/Subtitle Edit/Plugins/KoreanSpellCheck/`다.
2. [Kiwi v0.24.1 공식 릴리스](https://github.com/bab2min/Kiwi/releases/tag/v0.24.1)에서 플랫폼에 맞는 라이브러리와 `kiwi_model_v0.24.1_base.tgz`를 받는다. Fedora에서는 `kiwi_lnx_x86_64_v0.24.1.tgz`의 `lib/libkiwi.so.0.24.1`을 사용한다. macOS에서는 플러그인과 같은 아키텍처의 `kiwi_mac_arm64_v0.24.1.tgz` 또는 `kiwi_mac_x86_64_v0.24.1.tgz`에서 `lib/libkiwi.0.24.1.dylib`를 꺼낸다. 플러그인은 라이브러리 버전과 모델 파일의 SHA-256을 검사한다.
3. 설치 폴더에서 `plugin.json` 옆에 `kiwi-0.24.1/`을 만든다. 라이브러리 파일을 그 안에 `libkiwi.so`(Linux), `kiwi.dll`(Windows), `libkiwi.dylib`(macOS)라는 이름으로 두고, 모델은 `kiwi-0.24.1/models/cong/base/`에 둔다. 외부 경로를 사용하려면 아래처럼 환경 변수를 지정한 상태로 SE를 시작한다.
4. SE에서 **Options → Settings → Appearance → Show Plugins menu**를 켠다. 검사할 자막 항목을 선택하고 **Plugins → Korean Spell Check**를 연다. 범위 선택 창이 뜨면 **Selected lines**를 고른다. 적용할 제안에 체크해 **선택 적용**을 누르면 한 번에 실행 취소할 수 있다.

```sh
export KOREAN_SPELL_CHECK_KIWI_LIBRARY=/absolute/path/to/libkiwi.so.0.24.1
export KOREAN_SPELL_CHECK_KIWI_MODEL=/absolute/path/to/models/cong/base
```

Windows와 macOS의 실제 SE5 구동은 미검증이다.

## 검증

`dotnet test se5/KoreanSpellCheck.Tests`로 위치 매핑, 문맥 규칙, 선택 적용을 검사한다. 위 환경 변수 두 개를 지정하면 고정 버전의 Kiwi를 직접 호출하는 통합 테스트도 실행한다.

| 검사 입력 | 기대 결과 |
| --- | --- |
| `그떄 그시절` / `그때 그 시절` | 오타 1건, 띄어쓰기 1건 / 제안 없음 |
| `되요` / `돼요` | 어미 1건 / 제안 없음 |
| `됬어`, `됬다`, `됬습니다`, `됬다고` | 각각 `됐어`, `됐다`, `됐습니다`, `됐다고` 제안 |
| `됐.`, `됐어`, `됐다` | 제안 없음 |
| `책를 읽었어` / `책을 읽었어` | 조사 1건 / 제안 없음 |
| `사과을 먹었어` / `사과를 먹었어` | 조사 1건 / 제안 없음 |
| `오랫만이야!` / `오랜만이야!` | 오타 1건 / 제안 없음 |
| `떡볶이 맛있엉`, `진짜아 고마워!`, `신촌에서 박하랑 만났어.`, `Subtitle Edit에서 열었어.` | 구어체, 고유명사, 한영 혼합 예제에서 제안 없음 |
| SRT `<i>…</i>`, ASS `{\i1}…{\i0}\N` | 태그와 줄바꿈 유지, 원문에 정확히 매핑되는 제안만 적용 |

Kiwi가 `몇일이야?`를 `몇 일이야?`로 띄우는 후보는 제외했다. `며칠` 표기 규칙은 0.1.0의 검사 범위 밖이다.

### Fedora 45 x64 · Subtitle Edit 5.4.0

- 임시 SE 설정 폴더에 플러그인을 수동 설치하고 SRT와 ASS를 각각 열었다.
- SRT에서 1번·4번을 비연속 선택했다. 1번의 오타와 공백 제안만 체크해 적용했다. 체크를 풀어둔 `되요`와 선택 밖 2번의 `책를 읽었어`는 원문 그대로였고, 실행 취소 한 번으로 두 수정이 복구됐다.
- ASS에서 선택한 1번의 `책를`과 `되요`를 고쳤다. 저장한 파일에서 스타일 정의, 타임코드, 레이어, 화자, 여백, 효과, 태그와 줄바꿈을 대조했다. 선택 밖 행은 그대로였고, 실행 취소 한 번으로 원래 대사가 복구됐다. 네트워크가 차단된 환경에서도 체크 후 취소, 선택 적용, 실행 취소를 확인했다.

## Kiwi 재배포

개발 빌드는 Kiwi 코드와 모델을 로컬에서 읽는다. 추후 묶어서 배포할 때 [Kiwi LICENSE](https://github.com/bab2min/Kiwi/blob/v0.24.1/LICENSE)와 [Kiwi NOTICE](https://github.com/bab2min/Kiwi/blob/v0.24.1/NOTICE)를 함께 제공하고, 채택한 바이너리에 해당하는 제3자 라이선스와 고지를 보존한다.
