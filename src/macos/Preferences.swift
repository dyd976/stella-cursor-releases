// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import AppKit

// Keep the preview independent from the menu's live model until Apply.
final class Preferences: NSObject {
    static var title:String { tr("설정…","Settings…","設定…") }
    let editor = PointEditor(frame:NSRect(x:0,y:40,width:368,height:338))
    let preset = NSPopUpButton(frame:.zero,pullsDown:false)
    let sizes = [35,50,75,100,125]
    let size = NSPopUpButton(frame:.zero,pullsDown:false)
    let all = NSButton(checkboxWithTitle:ClickPoint.applyAll,target:nil,action:nil)
    let alert = NSAlert()
    var toggles = [String:NSButton]()
    let id:String
    let initial:ClickPoint
    init(_ controller:Controller) throws {
        id = controller.id; initial = controller.point
        super.init()
        let current = label(controller.members.first{$0.id==id}?.name ?? id)
        alert.messageText = "Stella Cursor · "+current
        alert.informativeText = tr("미리보기에서 클릭점을 드래그하거나 방향키로 조절하세요.",
            "Drag the click point or fine-tune it with the arrow keys.","クリック位置をドラッグ、または矢印キーで微調整できます。")
        let root = NSView(frame:NSRect(x:0,y:0,width:638,height:382))
        try editor.load(controller.pack.sheet(id,"rest"),initial)
        root.addSubview(editor)
        all.frame = NSRect(x:8,y:5,width:350,height:28);root.addSubview(all)
        func field(_ text:String,_ button:NSPopUpButton,_ y:Int){
            let lbl=NSTextField(labelWithString:text)
            lbl.frame=NSRect(x:382,y:CGFloat(y+31),width:248,height:20)
            button.frame=NSRect(x:378,y:CGFloat(y),width:254,height:28)
            root.addSubview(lbl);root.addSubview(button)
        }
        preset.addItems(withTitles:ClickPoint.options)
        preset.selectItem(at:initial.mode)
        preset.target=self;preset.action=#selector(pick)
        editor.changed = { [weak self] mode in self?.preset.selectItem(at:mode) }
        field(ClickPoint.title,preset,324)
        size.addItems(withTitles:sizes.map{String($0)+"%"})
        size.selectItem(at:sizes.firstIndex(of:Int((controller.size*100).rounded())) ?? 2)
        field(tr("캐릭터 크기","Character size","キャラクターサイズ"),size,263)
        let rows = [("lowMemory",tr("저사양 모드","Low memory mode","省メモリモード")),
            ("visits",tr("팬캐릭터 방문","Mascot visits","マスコットの訪問")),
            ("reduced",tr("동작 줄이기","Reduce motion","動きを減らす")),
            ("effects",tr("효과음","Sound effects","効果音")),
            ("voice",tr("멤버 음성","Character voices","ボイス")),
            ("obs",tr("OBS 로컬 소스","OBS local source","OBS ローカルソース"))]
        for (index,row) in rows.enumerated(){
            let check=NSButton(checkboxWithTitle:row.1,target:nil,action:nil)
            check.frame=NSRect(x:382,y:CGFloat(226-index*29),width:250,height:26)
            check.state = (row.0=="obs" ? controller.broadcast.running : defaults.bool(forKey:row.0)) ? .on:.off
            root.addSubview(check);toggles[row.0]=check
        }
        let hint=NSTextField(wrappingLabelWithString:tr(
            "포인터 크기는 macOS 손쉬운 사용에서 변경합니다. OBS 주소는 적용 후 메뉴에서 복사하세요.",
            "Size the pointer in macOS Accessibility. Copy the OBS URL from the menu after applying.",
            "ポインタのサイズはmacOSのアクセシビリティで変更できます。適用後にメニューでOBSのURLをコピーしてください。"))
        hint.font=NSFont.systemFont(ofSize:12);hint.textColor = .secondaryLabelColor
        hint.frame=NSRect(x:382,y:0,width:244,height:76)
        root.addSubview(hint)
        alert.accessoryView=root
        alert.addButton(withTitle:tr("적용","Apply","適用"))
        alert.addButton(withTitle:tr("취소","Cancel","キャンセル"))
        alert.window.initialFirstResponder=editor
    }
    @objc func pick(){
        let kind=preset.indexOfSelectedItem
        let old=editor.value
        editor.value = kind==3 ? ClickPoint(3,old.x,old.y) : ClickPoint(kind)
        editor.window?.makeFirstResponder(editor)
    }
    func run(_ controller:Controller) throws {
        NSApp.activate(ignoringOtherApps:true)
        guard alert.runModal() == .alertFirstButtonReturn else { return }
        if toggles["obs"]?.state == .on {
            if !controller.broadcast.running { try controller.broadcast.start() }
        } else { controller.broadcast.stop() }
        for (key,button) in toggles where key != "obs" { defaults.set(button.state == .on,forKey:key) }
        defaults.set(Double(sizes[size.indexOfSelectedItem])/100,forKey:"size")
        if editor.value != initial || all.state == .on { editor.value.save(id,all:all.state == .on) }
        controller.pack.configureCache()
        controller.restartTimer()
    }
}
