// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import AppKit

// Character displacement relative to the left foot, in unscaled pose units.
struct ClickPoint: Equatable {
    let mode: Int
    let x: Int
    let y: Int
    init(_ kind: Int = 0, _ dx: Int = 0, _ dy: Int = 0) {
        mode = (0...3).contains(kind) ? kind : 0
        x = mode == 3 ? min(80,max(-80,dx)) : (mode == 2 ? 56 : mode == 1 ? -10 : 0)
        y = mode == 3 ? min(130,max(-18,dy)) : (mode == 2 ? 112 : 0)
    }
    var upper: Bool { mode == 2 || (mode == 3 && x >= 28 && y >= 78) }
    static func read(_ id: String) -> ClickPoint {
        let map = defaults.dictionary(forKey:"clickPoints") as? [String:[Int]] ?? [:]
        guard let v = map[id] ?? map["all"], v.count == 3 else { return ClickPoint() }
        return ClickPoint(v[0],v[1],v[2])
    }
    func save(_ id: String, all: Bool = false) {
        var map = defaults.dictionary(forKey:"clickPoints") as? [String:[Int]] ?? [:]
        if all { map.removeAll() }
        map[all ? "all" : id] = [mode,x,y]
        defaults.set(map,forKey:"clickPoints")
    }
    static var title: String { tr("클릭 기준점","Click point","クリック位置") }
    static var applyAll: String { tr("모든 캐릭터에 적용","Apply to all characters","全キャラクターに適用") }
    static var options: [String] {
        [tr("왼발","Left foot","左足"),tr("양발 중앙","Between feet","両足の中央"),
         tr("좌측 상단","Upper left","左上"),tr("사용자 지정…","Custom…","カスタム…")]
    }
}

final class PointEditor: NSView {
    var changed: ((Int) -> Void)?
    var value = ClickPoint() { didSet { needsDisplay = true;changed?(value.mode) } }
    var art: CGImage?
    var rect = CGRect.zero
    let foot = CGPoint(x:184,y:56)
    override var acceptsFirstResponder: Bool { true }
    func load(_ sheet: Sheet, _ initial: ClickPoint) throws {
        let f = sheet.grid.rows[0][0]
        guard let image = sheet.image.cropping(to:f.rect) else { throw PackError.invalid("preview") }
        art = image
        let u = 2 * sheet.grid.units[0]
        rect = CGRect(x:foot.x+20-CGFloat(f.ax)*u,y:foot.y-CGFloat(f.h-f.ay)*u,
                      width:CGFloat(f.w)*u,height:CGFloat(f.h)*u)
        value = initial
    }
    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext, let image = art else { return }
        ctx.setFillColor(NSColor.windowBackgroundColor.cgColor)
        ctx.fill(bounds)
        ctx.interpolationQuality = .high
        ctx.draw(image,in:rect)
        let p = CGPoint(x:foot.x-CGFloat(value.x)*2,y:foot.y+CGFloat(value.y)*2)
        ctx.setStrokeColor(NSColor.systemPink.cgColor)
        ctx.setLineWidth(2)
        ctx.strokeEllipse(in:CGRect(x:p.x-7,y:p.y-7,width:14,height:14))
        ctx.strokeLineSegments(between:[CGPoint(x:p.x-12,y:p.y),CGPoint(x:p.x+12,y:p.y),
                                       CGPoint(x:p.x,y:p.y-12),CGPoint(x:p.x,y:p.y+12)])
        let text = "X  \(-value.x)     Y  \(-value.y)" as NSString
        text.draw(at:CGPoint(x:8,y:2),withAttributes:[.foregroundColor:NSColor.labelColor])
    }
    func place(_ p: CGPoint) {
        value = ClickPoint(3,Int(((foot.x-p.x)/2).rounded()),Int(((p.y-foot.y)/2).rounded()))
    }
    override func mouseDown(with event: NSEvent) {
        window?.makeFirstResponder(self)
        place(convert(event.locationInWindow,from:nil))
    }
    override func mouseDragged(with event: NSEvent) { place(convert(event.locationInWindow,from:nil)) }
    override func keyDown(with event: NSEvent) {
        switch event.keyCode {
        case 123: value = ClickPoint(3,value.x+1,value.y)
        case 124: value = ClickPoint(3,value.x-1,value.y)
        case 125: value = ClickPoint(3,value.x,value.y-1)
        case 126: value = ClickPoint(3,value.x,value.y+1)
        default: super.keyDown(with:event)
        }
    }
    @objc func resetPoint() { value = ClickPoint(); window?.makeFirstResponder(self) }
    func edit(_ name: String) -> Bool? {
        let alert = NSAlert()
        alert.messageText = ClickPoint.title+" · "+name
        alert.informativeText = tr("클릭하거나 드래그하세요. 방향키로 미세 조정할 수 있어요.",
            "Click or drag to position. Use arrow keys to fine-tune.","クリックまたはドラッグで移動、矢印キーで微調整できます。")
        let all = NSButton(checkboxWithTitle:ClickPoint.applyAll,target:nil,action:nil)
        let reset = NSButton(title:tr("왼발로 초기화","Reset to left foot","左足に戻す"),target:self,action:#selector(resetPoint))
        let box = NSView(frame:NSRect(x:0,y:0,width:368,height:376))
        frame = NSRect(x:0,y:38,width:368,height:338)
        all.frame = NSRect(x:0,y:4,width:202,height:28)
        reset.frame = NSRect(x:206,y:0,width:162,height:32)
        box.addSubview(self); box.addSubview(all); box.addSubview(reset)
        alert.accessoryView = box
        alert.addButton(withTitle:tr("적용","Apply","適用"))
        alert.addButton(withTitle:tr("취소","Cancel","キャンセル"))
        alert.window.initialFirstResponder = self
        NSApp.activate(ignoringOtherApps:true)
        guard alert.runModal() == .alertFirstButtonReturn else { return nil }
        return all.state == .on
    }
}
