# Stella Cursor 프로그램 소스

앱이 입력을 처리하는 방식, 로컬에 저장하는 설정, 네트워크 요청, 자동 실행 등록 코드를 확인할 수 있습니다.

| 플랫폼 | 공개 코드 | 다운로드와의 관계 |
|---|---|---|
| [Windows v0.60](windows-v0.60/) | C# · 복원 소스 | 배포본과 536개 메서드의 중간 코드를 대조했습니다. |
| [Windows v0.75](windows/) | C# · v0.75 | 화살표·로딩 커서 교체, 자동 복구와 커서 진단 코드를 포함합니다. |
| [macOS](macos/) | Swift · v0.66 베타 | 공개 소스에는 배포용 리소스가 없습니다. |

Windows v0.60은 새로 설치하면 타이핑 반응과 로그인 시 자동 실행이 기본으로 켜집니다. v0.75에서는 두 기능이 기본으로 꺼집니다. 구버전에서 키보드 동작이 켜져 있었고 동의 기록이 없다면 처음 한 번 동의를 요청합니다. 기존 자동 실행 등록은 유지합니다.

## Windows와 macOS 코드 찾아보기

| 확인할 동작 | Windows | macOS |
|---|---|---|
| 마우스와 키보드 처리 | [이벤트 처리](windows/StellaCursor.cs) · [Raw Input](windows/Typing.cs) | [이벤트 모니터](macos/main.swift) |
| 설정 저장과 로그인 등록 | [Settings, LoginStart](windows/StellaCursor.cs) · [설치 스크립트](windows/StellaCursor.iss) | [UserDefaults, SMAppService](macos/main.swift) |
| 설정창과 OBS 연결 | [Preferences](windows/Preferences.cs) · [Broadcast](windows/Broadcast.cs) | [Preferences](macos/Preferences.swift) · [Broadcast](macos/Broadcast.swift) |
| 수동 업데이트 확인과 외부 링크 | [Support.cs](windows/Support.cs) | [Support.swift](macos/Support.swift) |
| 리소스 읽기와 소리 재생 | [AssetBundle.cs](windows/AssetBundle.cs) · [Feedback.cs](windows/Feedback.cs) | [Resources.swift](macos/Resources.swift) · [main.swift](macos/main.swift) |

Windows의 [선택 영역 처리](windows/Selection.cs), [접근성 보조 프로세스](windows/SelectionHost.cs), [포인터 복구](windows/Laser.cs)도 확인할 수 있습니다.

## 공개 범위와 검증 방법

Windows 코드는 PACKED 및 RELEASE 조건으로 선택한 앱 실행 경로입니다. 개발용 테스트, 별도 제작판, 리소스 제작 도구와 배포 자동화는 제외했습니다. 캐릭터 원화, 스프라이트, 음성, 효과음, 아이콘, 리소스 팩, 실제 키는 이 소스에 없습니다. 그림을 직접 그리는 꼬리 코드와 생성된 키 선언은 각 플랫폼의 ReviewOnly 파일에서 필요한 부분만 빈 구현으로 대체했습니다.

Windows에서 .NET Framework 4.8이 설치되어 있다면 저장소 루트에서 PowerShell로 아래 명령을 실행해 C# 코드의 컴파일을 확인할 수 있습니다. 출력은 임시 폴더의 검토용 DLL입니다.

```powershell
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$target = Join-Path $env:TEMP ("StellaReview-" + [guid]::NewGuid() + ".dll")
& "$framework\csc.exe" /nologo /target:library /codepage:65001 "/out:$target" "/lib:$framework\WPF" /r:WindowsBase.dll /r:UIAutomationTypes.dll /r:UIAutomationClient.dll /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll .\src\windows\*.cs
```

이 파일만으로는 정식 앱을 실행하거나 배포 바이너리와 동일하게 빌드할 수 없습니다. 소스 공개가 배포 파일의 안전성이나 동일성을 보증하지 않습니다.

## English

Windows sources include [reconstructed v0.60](windows-v0.60/) and [v0.75](windows/). The v0.60 Windows download enabled typing reactions and startup by default on fresh installs. Version 0.75 defaults both off and requests consent for previously enabled typing without a consent record. Existing startup entries are preserved. The macOS snapshot is [v0.66](macos/). ReviewOnly files stand in for private dependencies. The repository excludes artwork, audio, resource packs and keys. These sources cannot reproduce the distributed binaries.

## 日本語

Windows のソースは[復元版 v0.60](windows-v0.60/)と[v0.75](windows/) です。配布版 v0.60 の新規インストールではタイピング反応と自動起動が初期状態で有効です。v0.75では両方とも初期状態で無効です。以前タイピング反応が有効で同意記録がない場合は再確認します。既存の自動起動設定は維持します。macOS のソースは [v0.66](macos/) です。画像・音声・リソースパック・鍵を除外しているため、配布ファイルをこのコードだけで再現することはできません。

## 코드 라이선스

[적용 범위와 에셋 제외 안내](../README.md#code-license-and-asset-rights) · [MIT 원문](../LICENSE)
