// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import AppKit

let site = "https://hpopeky.pages.dev/stella-cursor/"
let issues = "https://github.com/dyd976/stella-cursor-releases/issues/new"
let currentVersion = "0.66"

func showNotice(_ title: String, _ message: String, follow: String? = nil) -> Bool {
    NSApp.activate(ignoringOtherApps:true)
    let alert = NSAlert()
    alert.alertStyle = .informational
    alert.messageText = title
    alert.informativeText = message
    alert.addButton(withTitle:follow ?? tr("확인","OK","OK"))
    if follow != nil { alert.addButton(withTitle:tr("취소","Cancel","キャンセル")) }
    return alert.runModal() == .alertFirstButtonReturn
}
func guide() {
    let text = tr(
        "메뉴 막대의 별과 포인터 아이콘에서 멤버와 크기를 바꾸고 일시 정지하거나 종료할 수 있어요.\n\n휠을 굴리거나 좌우로 살살 흔들어 보세요. 잠시 멈추면 팬캐릭터가 찾아와요.\n\n타이핑 반응은 선택 사항입니다. 손쉬운 사용을 허용한 뒤 다시 켜세요. 입력한 글은 읽거나 저장하지 않습니다.",
        "Use the star and pointer in the menu bar to change character or size, pause or quit.\n\nScroll or move gently from side to side. Stay still for a mascot visit.\n\nTyping is optional. Allow Accessibility, then enable it again. Typed text is never read or saved.",
        "メニューバーの星とポインターからメンバー、サイズ、一時停止、終了を選べます。\n\nスクロールや左右に優しく揺らす動作を試してみましょう。待っているとマスコットが訪れます。\n\nタイピングは任意です。アクセシビリティの許可後にもう一度オンにしてください。入力内容は読み取り・保存しません。")
    _ = showNotice("Stella Cursor · macOS β", text)
}
func about() {
    _ = showNotice("Stella Cursor "+currentVersion+" · macOS β","Hpopeky\n"+tr(
        "비공식 팬 프로젝트 · 캐릭터 권리는 각 권리자에게 있습니다\nApple 미공증 베타입니다. 업데이트 확인은 선택할 때만 버전 번호를 조회합니다.",
        "Unofficial fan project · Character rights belong to their respective owners\nUnnotarized beta. Version checks only run on request.",
        "非公式ファンプロジェクト · キャラクターの権利は各権利者に帰属します\nApple 未公証のベータ版です。更新の確認は手動でのみ行います。"))
}
func openPage(_ url:String) {
    if !NSWorkspace.shared.open(URL(string:url)!) {
        _ = showNotice("Stella Cursor",tr("브라우저에서 열어 주세요.","Open in your browser.","ブラウザーで開いてください。")+"\n"+url)
    }
}
func parseVersion(_ raw:String) -> String? {
    let v = raw.trimmingCharacters(in:.whitespacesAndNewlines)
    guard v.range(of:"^[0-9]{1,4}[.][0-9]{1,4}([.][0-9]{1,4})?$",options:.regularExpression) != nil else { return nil }
    return v
}
private var checking = false
func checkUpdate() {
    guard !checking else { return }
    checking = true
    let request = URLRequest(url:URL(string:site+"version.txt")!, cachePolicy:.reloadIgnoringLocalCacheData, timeoutInterval:10)
    let session = URLSession(configuration:.ephemeral)
    session.dataTask(with:request) { data,response,error in
        DispatchQueue.main.async {
            checking = false
            let title = tr("업데이트 확인","Check for updates","更新を確認")
            guard error == nil, (response as? HTTPURLResponse)?.statusCode == 200,
                  let d = data, d.count <= 40, let value = String(data:d,encoding:.utf8),
                  let version = parseVersion(value) else {
                _ = showNotice(title,tr("최신 버전을 확인하지 못했어요. 연결을 확인하고 다시 시도해 주세요.","Could not check for updates. Check your connection and try again.","更新を確認できません。接続を確認して再試行してください。"))
                return
            }
            if version.compare(currentVersion,options:.numeric) == .orderedDescending {
                if showNotice(title,currentVersion+" → "+version,follow:tr("다운로드 페이지","Download page","ダウンロードページ")) { openPage(site) }
            } else {
                _ = showNotice(title,tr("최신 버전입니다.","You are up to date.","最新バージョンです。")+" ("+currentVersion+")")
            }
        }
    }.resume()
    session.finishTasksAndInvalidate()
}
