# Stella Cursor v0.66

> [!WARNING]
> ⚠ VirusTotal에서 Windows 설치 파일과 ZIP 안의 실행 파일을 67개 엔진 중 4개가, macOS DMG를 60개 엔진 중 1개가 탐지했습니다. 오탐 여부는 확인되지 않았습니다. 다운로드 전 검사 결과를 확인하세요.
>
> ⚠ VirusTotal flagged the executable inside both Windows packages (4/67) and the macOS DMG (1/60). False positives are unconfirmed. Review the reports before downloading.
>
> ⚠ VirusTotalでWindowsインストーラーとZIP内の実行ファイル（4/67）、macOS DMG（1/60）が検出されました。誤検出かどうかは未確認です。ダウンロード前に検査結果をご確認ください。

[Windows 10/11 · EXE](https://github.com/dyd976/stella-cursor-releases/releases/download/v0.66/StellaCursor-v0.66-Windows-Setup.exe) · [Windows · ZIP](https://github.com/dyd976/stella-cursor-releases/releases/download/v0.66/StellaCursor-v0.66-Release-Windows.zip) · [macOS 13+ Beta · DMG](https://github.com/dyd976/stella-cursor-releases/releases/download/v0.66/StellaCursor-v0.66-macOS-Beta.dmg) · [Demo](https://hpopeky.pages.dev/stella-cursor/) · [FAQ](https://hpopeky.pages.dev/stella-cursor/#help) · [Source](https://github.com/dyd976/stella-cursor-releases/tree/main/src)

## 한국어

스텔라이브 팬이 만든 비공식 프로젝트입니다. 캐릭터 권리는 각 권리자에게 있습니다. 한국어·영어·일본어를 지원합니다.

**v0.66** · 전용 설정창, 저사양 모드, OBS 연동과 Windows 포인터 모양·크기 조절

Windows 트레이 또는 Mac 메뉴 막대에서 설정을 여세요. Windows 하이브리드 모드에서는 삼각형과 화살표를 선택하고 캐릭터와 별개로 크기를 조절할 수 있어요. Mac은 시스템 포인터를 유지합니다.

**OBS**

- Windows에서 OBS → 브라우저 소스 사용을 켜고 복사한 주소를 OBS 브라우저 소스에 붙여 넣으세요.
- Mac에서 OBS → 로컬 소스 사용을 켜고 미디어 소스 주소를 복사하세요. OBS 미디어 소스에서 로컬 파일을 끄고 입력에 붙여 넣으세요. 입력 형식은 png_pipe, 네트워크 버퍼링은 0 MB, FFmpeg 옵션은 probesize=32 analyzeduration=1입니다. 브라우저 소스는 빈 화면이 나타날 수 있어요.
- OBS 기능을 켜면 이 기기 안에서만 캐릭터 그림과 위치를 전달합니다. 소스를 주 화면에 맞추고 다시 켤 때마다 새 주소를 복사하세요. 주소는 공유하지 마세요.

이 PC의 Microsoft Defender는 아래 네 파일에서 위협을 탐지하지 않았습니다. VirusTotal 수치는 탐지 엔진 수와 판정에 참여한 엔진 수입니다. 결과는 바뀔 수 있으며 안전을 보장하지 않습니다. 아래 엔진에서 탐지했습니다. 오탐 여부는 확인되지 않았습니다.

Windows 트레이의 포인터 → 클릭 기준점 또는 Mac 메뉴 막대의 클릭 기준점에서 왼발, 양발 중앙, 좌측 상단, 사용자 지정을 선택하세요. 미리보기에서 드래그하거나 방향키로 조정하면 멤버별로 저장돼요. 모든 캐릭터에 적용하면 개별 설정을 덮어씁니다.

새로 설치하면 Windows 로그인 시 자동 실행과 타이핑 반응은 꺼져 있어요. 기존 자동 실행 설정은 유지되며 키보드 동작을 사용하던 분은 처음 한 번 동의 여부를 선택할 수 있어요.

- **Windows** · 트레이에서 이전 앱을 종료한 후 설치하세요. 실행 중에는 업데이트 설치를 차단합니다. 제거 시 설정을 유지하거나 삭제할 수 있습니다. 미서명 설치 파일이며 .NET Framework 4.8이 필요합니다.
- **macOS 베타** · Apple silicon과 Intel을 지원합니다. **Developer ID 서명과 Apple 공증이 없어 실행이 차단될 수 있습니다.** 기존 앱을 종료하고 DMG에서 응용 프로그램으로 옮기세요. 메뉴 막대에서 설정하며, 타이핑 반응을 켜려면 손쉬운 사용 권한이 필요합니다. 기본 포인터가 유지되며 글 선택 밑줄과 앱별 숨김은 Windows 전용입니다.

## English

Unofficial fan project. Character rights belong to their respective owners. Available in Korean, English and Japanese.

**v0.66** · Settings window, low memory mode, OBS integration and Windows marker shapes and sizes

Open Settings from the Windows tray or Mac menu bar. In Windows hybrid mode, choose a triangle or arrow and adjust its size independently. Mac keeps the system pointer.

**OBS**

- On Windows enable OBS → Enable browser source. Copy the URL into an OBS Browser source.
- On Mac enable the OBS local source and copy the Media Source URL. In OBS Media Source turn off Local File and paste into Input. Use png_pipe, 0 MB network buffering and FFmpeg options probesize=32 analyzeduration=1. Browser Source may appear blank.
- When enabled, OBS receives the sprite and position on this device only. Fit the source to the primary display and copy a fresh URL after each activation. Keep the URL private.

Local Microsoft Defender detected no threats in these four files. VirusTotal counts show detections out of engines returning verdicts. Results may change and do not guarantee safety. The engines listed below flagged files. False positives have not been confirmed.

Choose Pointer → Click point in the Windows tray or Click point in the Mac menu bar. Pick Left foot, Between feet, Upper left or Custom. Drag or use the arrow keys in the preview, then apply. Settings are saved per member. Apply to all characters replaces individual settings.

On new Windows installs, login startup and typing reactions are off. Upgrades preserve login settings and ask once for consent if typing was enabled without a consent record.

- **Windows** · Quit from the tray before installing. Setup blocks updates while the app is running. Choose whether to remove preferences during uninstall. Unsigned installer. Requires .NET Framework 4.8.
- **macOS beta** · Apple silicon and Intel. **No Developer ID signature or Apple notarization. macOS may block launch.** Quit the old app, then drag the app from the DMG to Applications. Use the menu bar icon for settings. Optional typing reactions require Accessibility permission. Your system pointer stays visible. Selection underlines and app exclusions are Windows-only.

## 日本語

ステライヴの非公式ファンプロジェクトです。キャラクターの権利は各権利者に帰属します。韓国語・英語・日本語に対応しています。

**v0.66** · 設定画面、省メモリモード、OBS連携、Windowsのマーカー形状とサイズ調整

Windowsの通知領域またはMacのメニューバーから設定を開きます。Windowsのハイブリッドでは三角形または矢印のサイズを個別に調整できます。Macではシステムポインタを使用します。

**OBS**

- WindowsではOBSのブラウザソースを有効にし、URLをコピーしてOBSのブラウザソースに貼り付けます。
- MacではOBSのローカルソースを有効にしてメディアソースURLをコピーし、OBSのメディアソースでローカルファイルをオフにして入力に貼り付けます。入力形式は png_pipe、バッファは 0 MB、FFmpeg オプションは probesize=32 analyzeduration=1 です。ブラウザソースでは表示されない場合があります。
- OBS連携を有効にすると端末内でキャラクター画像と位置を送信します。メイン画面に合わせ、毎回新しいURLをコピーしてください。URLは共有しないでください。

ローカルのMicrosoft Defenderでは4ファイルとも脅威は検出されませんでした。VirusTotalの数値は検出数と判定したエンジン数です。結果は変わる場合があり、安全を保証するものではありません。 以下のエンジンで検出されました。誤検出かどうかは未確認です。

Windowsはトレイの「ポインター → クリック位置」、Macはメニューバーの「クリック位置」で左足、両足の中央、左上、カスタムを選べます。プレビューでドラッグや矢印キーを使って調整し、適用するとメンバー別に保存されます。全キャラクターに適用すると個別設定を上書きします。

Windowsの新規インストールでは自動起動とタイピング反応はオフです。更新時は自動起動設定を維持し、タイピング反応が有効で同意記録がなければ初回に確認します。

- **Windows** · 旧版を通知領域から終了してインストールしてください。実行中は更新できません。アンインストール時に設定を削除するか選べます。未署名のインストーラーです。.NET Framework 4.8 が必要です。
- **macOS ベータ版** · Apple シリコンと Intel に対応します。**Developer ID 署名と Apple の公証がないため起動がブロックされる場合があります。** 旧版を終了し、DMG からアプリケーションに移動してください。メニューバーから設定できます。任意のタイピング反応にはアクセシビリティの許可が必要です。標準ポインターを維持し、文字選択の下線とアプリ別の非表示は Windows 限定です。

## VirusTotal

- [Windows Setup.exe · 0/65 · 2026-12-29 KST](https://www.virustotal.com/gui/file/44e30b6c6c92e216cfd866d7cd6c5f957c845904646bf632eb947d41ac9f27e2)
- [Windows ZIP · 0/61 · 2026-12-29 KST](https://www.virustotal.com/gui/file/dd5d100123644324bbfc43747a02dbd5be8acab303175d2ad3702cffac6afb70)
- [StellaCursor.exe · 4/67 · 2026-12-29 KST](https://www.virustotal.com/gui/file/84592faac56dfb54115fc25858c1a2cd3e556d98b0e35f0cd21bc35d5c03922d)
- [macOS DMG · 1/60 · 2026-12-29 KST](https://www.virustotal.com/gui/file/a32861715c686b3659b233ed032ada0f34cf9ee4b8fc6b2ace9f85b584ce1099)

- StellaCursor.exe · McAfeeD (ti!84592FAAC56D), Trapmine (malicious.high.ml.score), Cylance (Unsafe), Fortinet (MSIL/MALD2.5967!tr)
- macOS DMG · Microsoft (Trojan:Script/Wacatac.B!ml)

## SHA-256

[Windows 10/11 · EXE](https://github.com/dyd976/stella-cursor-releases/releases/download/v0.66/StellaCursor-v0.66-Windows-Setup.exe.sha256) · [Windows · ZIP](https://github.com/dyd976/stella-cursor-releases/releases/download/v0.66/StellaCursor-v0.66-Release-Windows.zip.sha256) · [macOS 13+ Beta · DMG](https://github.com/dyd976/stella-cursor-releases/releases/download/v0.66/StellaCursor-v0.66-macOS-Beta.dmg.sha256)

~~~text
44e30b6c6c92e216cfd866d7cd6c5f957c845904646bf632eb947d41ac9f27e2  StellaCursor-v0.66-Windows-Setup.exe
dd5d100123644324bbfc43747a02dbd5be8acab303175d2ad3702cffac6afb70  StellaCursor-v0.66-Release-Windows.zip
a32861715c686b3659b233ed032ada0f34cf9ee4b8fc6b2ace9f85b584ce1099  StellaCursor-v0.66-macOS-Beta.dmg
~~~

## Code license and asset rights

[MIT](LICENSE) applies only to original code by hpopeky marked with `SPDX-License-Identifier: MIT` under `src/windows/`, `src/windows-v0.60/` and `src/macos/`. Keep the copyright and license notice with copies and substantial portions of that code.

Character designs, sprites, illustrations, audio, videos, icons, names, trademarks, data tables, private resource packs and third-party material are outside this grant. Their respective owners retain their rights. This license does not grant permission to redistribute complete application packages containing excluded materials.

MIT는 소스 파일에 MIT 표시가 있는 hpopeky의 자체 작성 코드에만 적용됩니다. 캐릭터·그림·음성·영상·명칭·상표·데이터·리소스 팩·제3자 자료는 제외됩니다. 에셋이 포함된 배포본 전체에 대한 재배포 권한은 부여하지 않습니다.

MIT は hpopeky が作成した MIT 表記のあるコードにのみ適用されます。キャラクター、画像、音声、動画、名称、商標、データ、リソースパック、第三者の素材およびこれらを含む配布物全体の権利は対象外です。

## Code signing policy

The current public Windows packages are unsigned. The macOS beta is not signed with an Apple Developer ID or notarized. No release is currently signed by SignPath Foundation. The public source snapshots support code review. They omit private resources and cannot reproduce the complete desktop packages.

[hpopeky](https://github.com/dyd976) maintains the code, reviews changes and approves releases manually. The [privacy policy](https://hpopeky.pages.dev/stella-cursor/#privacy) describes the app's data handling. [Release checksums and scan reports](https://hpopeky.pages.dev/stella-cursor/#scan) are available separately.
