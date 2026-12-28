# Windows v0.60 배포본 검토용 C# 복원 소스

배포 당시의 원본 소스 커밋은 확인하지 못했습니다. 남아 있는 이전 버전과 개발본의 C# 코드에서 v0.60의 실행 경로를 복원하고 실제 배포 파일과 비교했습니다.

- [설치 파일](https://www.virustotal.com/gui/file/cf1e18e5aabbaf8d9c5d6b6748563cbfa52aeb95e8b111e0a8a5f40a58fee0ff) SHA-256은 `cf1e18e5aabbaf8d9c5d6b6748563cbfa52aeb95e8b111e0a8a5f40a58fee0ff`입니다.
- 비교한 [StellaCursor.exe](https://www.virustotal.com/gui/file/5bd3392e21ffbb147b8d32f2d8b2bfbea8c027160ff5ecdf9b6e10bb77eea9c9)의 SHA-256은 `5bd3392e21ffbb147b8d32f2d8b2bfbea8c027160ff5ecdf9b6e10bb77eea9c9`입니다. 설치 파일 안의 실행 파일과 전체 바이트가 일치했습니다.

## 확인할 동작

새로 설치하면 타이핑 반응과 로그인 시 자동 실행이 기본으로 켜집니다. [설정과 로그인 등록](StellaCursor.cs), [키보드 입력 처리](Typing.cs), [선택 영역 처리](Selection.cs), [업데이트 확인](Support.cs)을 확인할 수 있습니다.

## 비교 방법과 한계

.NET Framework의 csc로 최적화 빌드한 뒤 ILSpyCmd 9.1.0.7988의 -il 출력에서 메서드별 중간 코드(IL)를 비교했습니다. 빌드별 주소와 모듈 ID를 정규화하고 컴파일러가 만든 배열 필드 이름 대신 참조한 데이터로 비교했습니다. 비공개 키와 꼬리 그림 처리 코드를 제외한 536개 메서드가 일치했습니다. 일부 COM 인터페이스의 특성 순서에는 차이가 있었습니다.

[ReviewOnly.cs](ReviewOnly.cs)는 비공개 부분을 대체합니다. 캐릭터 이미지, 음성, 효과음, 아이콘, 리소스 팩과 키는 포함하지 않습니다. 설치 스크립트도 당시 원본을 확인하지 못해 제외했습니다. 이 자료만으로 배포 파일을 재현하거나 안전성을 보증할 수 없습니다.

[컴파일 확인 방법](../README.md)에서 폴더 이름을 windows-v0.60으로 바꾸면 됩니다.

**English** — Reconstructed C# for the Windows v0.60 application. The original source commit is unavailable. The comparison covered 536 methods, excluding private keys and tail artwork. Media and installer scripts are omitted.

**日本語** — Windows v0.60 の実行ファイルと照合した復元コードです。元のコミットは未確認です。鍵と尻尾の描画を除く536メソッドを比較しました。画像・音声・インストールスクリプトは含みません。
