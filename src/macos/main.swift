// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import AppKit
import ServiceManagement
import ApplicationServices

let testing = CommandLine.arguments.contains("--self-test")
let defaults = testing ? UserDefaults(suiteName:"StellaTest-"+UUID().uuidString)! : UserDefaults.standard
func tr(_ ko: String,_ en: String,_ ja: String) -> String {
    let choice = defaults.string(forKey:"language") ?? "auto"
    let code = choice == "auto" ? String((Locale.preferredLanguages.first ?? "en").prefix(2)):choice
    return code == "ko" ? ko:code == "ja" ? ja:en
}
func label(_ name: String) -> String {
    guard let names = memberNames[name] else { return name }
    return tr(name,names[0],names[1])
}

final class Canvas: NSView {
    var layers = [(CGImage,CGRect,Bool)]()
    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        paint(ctx)
    }
    func paint(_ ctx:CGContext) {
        ctx.clear(bounds)
        ctx.interpolationQuality = .high
        for (im,rect,mirror) in layers {
            ctx.saveGState()
            if mirror { ctx.translateBy(x:rect.midX*2,y:0); ctx.scaleBy(x:-1,y:1) }
            ctx.draw(im,in:rect)
            ctx.restoreGState()
        }
    }
}

final class Controller: NSObject, NSApplicationDelegate, NSMenuDelegate {
    let broadcast = Broadcast()
    var low: Bool { defaults.bool(forKey:"lowMemory") }
    let pack: Resources
    let members: [Member]
    var id: String
    let canvas = Canvas(frame:NSRect(x:0,y:0,width:360,height:360))
    let panel = NSPanel(contentRect:NSRect(x:0,y:0,width:360,height:360),
                        styleMask:[.borderless,.nonactivatingPanel],backing:.buffered,defer:false)
    let status = NSStatusBar.system.statusItem(withLength:NSStatusItem.squareLength)
    var motion = Motion()
    var last: [Pose] = []
    var sounds = [String:NSSound]()
    var paused = false, menuOpen = false
    var mouse: Any?, keyboard: Any?, timer: Timer?
    var lastSound = 0.0, lastRoll = 0.0
    var now: Double { ProcessInfo.processInfo.systemUptime }
    var size: CGFloat { defaults.double(forKey:"size") }
    var reduced: Bool { NSWorkspace.shared.accessibilityDisplayShouldReduceMotion || defaults.bool(forKey:"reduced") }
    var editingPoint = false
    var active: Bool { !paused && !menuOpen && !editingPoint }
    var point = ClickPoint()
    var usesHand = false
    var released = -Double.infinity
    let intervals = [0,5,15,30,60]
    var deadline = Double.infinity
    var shuffle: Bool { defaults.bool(forKey:"shuffle") }
    let guests = ["gangji","kanna"]
    var showGuests: Bool { defaults.bool(forKey:"showGuests") }
    var visibleIDs: [String] {
        ids.filter { !guests.contains($0) } + (showGuests ? guests : [])
    }
    var minutes: Int {
        let n = defaults.integer(forKey:"minutes")
        return intervals.contains(n) ? n : 15
    }
    var pool: [String] {
        let excluded = defaults.stringArray(forKey:"excludedMembers") ?? []
        let visible = visibleIDs
        let valid = visible.filter { !excluded.contains($0) }
        return valid.isEmpty ? visible : valid
    }
    func schedule() {
        deadline = shuffle && minutes > 0 ? now + Double(minutes * 60) : .infinity
    }
    func drawMember() {
        let eligible = pool
        var remaining = (defaults.stringArray(forKey:"remaining") ?? []).filter { eligible.contains($0) && $0 != id }
        if remaining.isEmpty { remaining = eligible.shuffled() }
        if remaining.count > 1 && remaining.last == id {
            let i = Int.random(in:0..<(remaining.count-1))
            let j = remaining.count-1
            remaining.swapAt(i,j)
        }
        id = remaining.removeLast()
        point = ClickPoint.read(id)
        defaults.set(remaining,forKey:"remaining")
        defaults.set(id,forKey:"member")
        sounds.removeAll(); last = []; schedule()
    }

    init(_ resources: Resources) throws {
        pack = resources
        members = try resources.members()
        let saved = defaults.string(forKey:"member") ?? "mashiro"
        id = "mashiro"
        super.init()
        if visibleIDs.contains(saved) { id = saved }
        else if !testing { defaults.set(id,forKey:"member") }
        point = ClickPoint.read(id)
    }
    func applicationDidFinishLaunching(_ note: Notification) {
        panel.isOpaque = false; panel.backgroundColor = .clear; panel.hasShadow = false
        panel.ignoresMouseEvents = true; panel.hidesOnDeactivate = false
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces,.fullScreenAuxiliary,.ignoresCycle,.stationary]
        panel.contentView = canvas
        status.button?.image = NSImage(named:"MenuTemplate")
        status.button?.image?.isTemplate = true
        status.button?.image?.size = NSSize(width:19,height:19)
        status.button?.setAccessibilityLabel("Stella Cursor")
        status.button?.toolTip = "Stella Cursor 0.66 β"
        let menu = NSMenu()
        if !testing && shuffle { drawMember() }
        menu.delegate = self; status.menu = menu
        rebuild(menu)

        if testing {
            do { try verify(); print("PASS macOS panel, menu, motion and encrypted resources"); exit(0) }
            catch { print("FAIL",error); exit(1) }
        }
        if !defaults.bool(forKey:"guideSeen") {
            guide(); defaults.set(true,forKey:"guideSeen")
        }
        mouse = NSEvent.addGlobalMonitorForEvents(matching:[.leftMouseDown,.leftMouseUp,.rightMouseDown,.otherMouseDown,.scrollWheel]) { [weak self] e in
            self?.input(e)
        }
        updateKeys()
        restartTimer()
    }
    func restartTimer() {
        timer?.invalidate()
        let timer = Timer(timeInterval:1.0/(low ? 30:60),repeats:true) { [weak self] _ in self?.tick() }
        RunLoop.main.add(timer,forMode:.common); self.timer = timer
        tick()
    }
    func applicationWillTerminate(_ notification: Notification) {
        timer?.invalidate();broadcast.stop()
        if let mouse = mouse { NSEvent.removeMonitor(mouse) }
        if let keyboard = keyboard { NSEvent.removeMonitor(keyboard) }
        NSStatusBar.system.removeStatusItem(status)
    }
    func updateKeys() {
        if let old = keyboard { NSEvent.removeMonitor(old); keyboard = nil }
        guard defaults.bool(forKey:"typing"), AXIsProcessTrusted() else { return }
        keyboard = NSEvent.addGlobalMonitorForEvents(matching:.keyDown) { [weak self] _ in
            guard let s = self, s.active, s.motion.down == nil else { return }
            s.motion.typingStep = (s.motion.typingStep+1)%4
            s.motion.start("type",s.now,0.38)
            s.sound("key"+String(s.motion.typingStep%2+1))
        }
    }
    func sound(_ key: String, voice: Bool = false) {
        guard !testing, defaults.bool(forKey:voice ? "voice":"effects"), now-lastSound > 0.065 else { return }
        if voice && key == "dizzy" && guests.contains(id) { return }
        let path = (voice ? "assets/"+id+"/":"effects/")+key+".wav"
        if sounds[path] == nil, let data = try? pack.load(path) { sounds[path] = NSSound(data:data) }
        if let sound = sounds[path], !sound.isPlaying {
            lastSound = now; sound.volume = voice ? 0.5:0.23; sound.play()
        }
    }
    func input(_ e: NSEvent) {
        guard active else { return }
        let t = now
        switch e.type {
        case .leftMouseDown:
            motion.down = NSEvent.mouseLocation
            motion.start("tap",t,0.31); sound("tap")
        case .leftMouseUp:
            motion.down = nil
            if motion.action == "carry" { motion.until = t; released = t }
        case .rightMouseDown: motion.start("right",t,0.31); sound("tap")
        case .otherMouseDown: motion.start("both",t,0.30); sound("tap")
        case .scrollWheel:
            guard !reduced, motion.down == nil, e.scrollingDeltaY != 0, t-lastRoll > 0.32 else { return }
            lastRoll = t; motion.reverse = e.scrollingDeltaY < 0
            motion.start("roll",t,0.4)
        default: break
        }
    }
    func render(_ poses:[Pose]) throws {
        var layers = [(CGImage,CGRect,Bool)]()
        usesHand = false
        for p in poses {
            let reach = p.name == "tap" && point.upper && !guests.contains(id)
            let s = try pack.sheet(id,reach ? "reach" : p.name)
            let col = reach && reduced && !testing ? 2 : p.col
            guard s.grid.rows.indices.contains(p.row), s.grid.rows[p.row].indices.contains(col) else { throw PackError.invalid(p.name) }
            let f = s.grid.rows[p.row][col]
            guard let im = s.image.cropping(to:f.rect) else { throw PackError.invalid(p.name) }
            let u = size*s.grid.units[p.row]
            let hand = reach || p.name == "carry" || (p.name == "tap" && point.mode <= 1)
            usesHand = usesHand || hand
            let x = hand ? (f.hx ?? f.ax):f.ax
            let y = hand ? (f.hy ?? f.ay):f.ay
            let rect = CGRect(x:180+p.offset*size-CGFloat(p.mirror ? f.w-x:x)*u,
                              y:180-CGFloat(f.h-y)*u,width:CGFloat(f.w)*u,height:CGFloat(f.h)*u)
            layers.append((im,rect,p.mirror))
        }
        canvas.layers = layers; canvas.needsDisplay = true
        last = poses
    }
    func placement(_ p: CGPoint, _ screen: CGRect, _ time: Double) -> CGPoint {
        let phase = min(1.0,max(0.0,(time-released)/0.105))
        let blend: CGFloat = phase == 1 || reduced ? 1 : CGFloat(phase*phase*(3-2*phase))
        let dx = usesHand ? 0 : CGFloat(point.x+10)*size*blend
        let dy = usesHand ? 0 : CGFloat(point.y)*size*blend
        var pos = CGPoint(x:p.x+dx,y:p.y-dy)
        // AppKit has an upward Y axis. Constrain the art, leaving the system cursor untouched.
        for layer in canvas.layers {
            let r = layer.1.offsetBy(dx:-180,dy:-180)
            let box = r.width > 165*size && usesHand
                ? CGRect(x:-6*size,y:-120*size,width:130*size,height:160*size) : r
            pos.x = min(screen.maxX-box.maxX,max(screen.minX-box.minX,pos.x))
            pos.y = min(screen.maxY-box.maxY,max(screen.minY-box.minY,pos.y))
        }
        return pos
    }
    func tick() {
        guard active else { broadcast.clear(); if panel.isVisible { panel.orderOut(nil) }; return }
        let t = now, p = NSEvent.mouseLocation
        if t >= deadline && motion.down == nil && NSEvent.pressedMouseButtons == 0 &&
            (motion.action != "type" || t >= motion.until) { drawMember() }
        guard let screen = NSScreen.screens.first(where:{$0.frame.insetBy(dx:-0.5,dy:-0.5).contains(p)}) else { return }
        if motion.down != nil && NSEvent.pressedMouseButtons & 1 == 0 {
            motion.down = nil
            if motion.action == "carry" { motion.until = t; released = t }
        }
        let reduce = reduced
        if let cue = motion.move(p,t,screen.frame,reduced:reduce) {
            sound(cue,voice:cue=="dizzy" && defaults.bool(forKey:"voice"))
        }
        let poses = motion.poses(t,reduced:reduce,visits:defaults.bool(forKey:"visits"))
        if poses != last {
            do { try render(poses) }
            catch { paused = true; panel.orderOut(nil); showError(error); return }
        }
        let a = placement(t < motion.until ? motion.fixed ?? p:p, screen.frame,t)
        let origin = CGPoint(x:round(a.x-180),y:round(a.y-180))
        if panel.frame.origin != origin { panel.setFrameOrigin(origin) }
        if !panel.isVisible { panel.orderFrontRegardless() }
        if broadcast.running {
            if screen == NSScreen.screens.first { broadcast.push(canvas,origin,screen.frame,low) }
            else { broadcast.clear() }
        }
    }
    func menuWillOpen(_ menu: NSMenu) {
        menuOpen = true; panel.orderOut(nil); motion = Motion(); rebuild(menu)
    }
    func menuDidClose(_ menu: NSMenu) { menuOpen = false }
    func rebuild(_ menu: NSMenu) {
        menu.removeAllItems()
        func item(_ parent:NSMenu,_ title:String,_ key:String,_ selected:Bool = false) -> NSMenuItem {
            let m = NSMenuItem(title:title,action:#selector(choose(_:)),keyEquivalent:"")
            m.target = self; m.representedObject = key; m.state = selected ? .on:.off
            parent.addItem(m); return m
        }
        func group(_ title:String) -> NSMenu {
            let sub = NSMenu(title:title)
            let entry = NSMenuItem(title:title,action:nil,keyEquivalent:"")
            menu.addItem(entry); entry.submenu = sub; return sub
        }
        menu.addItem(withTitle:"Stella Cursor 0.66 β",action:nil,keyEquivalent:"")
        _ = item(menu,Preferences.title,"settings")
        _ = item(menu,tr("저사양 모드","Low memory mode","省メモリモード"),"lowMemory",low)
        let obs = group("OBS")
        _ = item(obs,tr("로컬 소스 사용","Enable local source","ローカルソースを有効化"),"obs",broadcast.running)
        item(obs,tr("브라우저 주소 복사 (실험용)","Copy browser URL (experimental)","ブラウザURLをコピー（実験版）"),"copyOBS").isEnabled = broadcast.url != nil
        item(obs,tr("미디어 소스 주소 복사","Copy Media Source URL","メディアソースURLをコピー"),"mediaOBS").isEnabled = broadcast.url != nil
        let people = group(tr("캐릭터","Character","キャラクター")+" · "+label(members.first{$0.id==id}!.name))
        func nested(_ parent:NSMenu,_ title:String) -> NSMenu {
            let entry = parent.addItem(withTitle:title,action:nil,keyEquivalent:"")
            let child = NSMenu(title:title)
            entry.submenu = child
            return child
        }
        let random = nested(people,tr("랜덤","Shuffle","ランダム"))
        people.items.first?.state = shuffle ? .on : .off
        _ = item(random,tr("랜덤 사용","Enable shuffle","ランダムを有効にする"),"shuffle",shuffle)
        random.addItem(.separator())
        for n in intervals {
            let title = n == 0 ? tr("실행할 때마다","On launch","起動時のみ") :
                n == 60 ? tr("1시간마다","Every hour","1時間ごと") :
                tr("\(n)분마다","Every \(n) minutes","\(n)分ごと")
            _ = item(random,title,"minutes:"+String(n),minutes==n)
        }
        random.addItem(.separator())
        let participants = nested(random,tr("참여 캐릭터 설정","Included characters","対象キャラクター"))
        participants.autoenablesItems = false
        let eligible = pool
        people.addItem(.separator())
        func addMember(_ m:Member) {
            let included = eligible.contains(m.id)
            item(participants,label(m.name),"pool:"+m.id,included).isEnabled = !included || eligible.count>1
            _ = item(people,label(m.name),"id:"+m.id,!shuffle && m.id==id)
        }
        for m in members where !guests.contains(m.id) { addMember(m) }
        people.addItem(.separator())
        _ = item(people,tr("특별출연 보기","Show special guests","ゲストを表示"),"showGuests",showGuests)
        if showGuests {
            for guest in guests {
                if let m = members.first(where: { $0.id == guest }) { addMember(m) }
            }
        }
        _ = item(menu,paused ? tr("다시 시작","Resume","再開"):tr("일시 정지","Pause","一時停止"),"pause")
        let points = group(ClickPoint.title+" · "+ClickPoint.options[point.mode])
        for (index,title) in ClickPoint.options.enumerated() {
            _ = item(points,title,"point:"+String(index),point.mode == index)
        }
        points.addItem(.separator())
        _ = item(points,ClickPoint.applyAll,"pointAll")
        let sizes = group(tr("크기","Size","サイズ"))
        for n in [35,50,75,100,125] { _ = item(sizes,"\(n)%","size:\(n)",size == Double(n)/100) }
        menu.addItem(.separator())
        for (k,title) in [
            ("visits",tr("팬캐릭터 방문","Mascot visits","マスコットの訪問")),
            ("reduced",tr("동작 줄이기","Reduce motion","動きを減らす")),
            ("effects",tr("효과음","Sound effects","効果音")),
            ("voice",tr("멤버 음성","Character voices","ボイス")),
            ("typing",tr("타이핑 반응 (손쉬운 사용)","Typing (Accessibility)","タイピング（アクセシビリティ）"))
        ] { _ = item(menu,title,k,defaults.bool(forKey:k)) }
        menu.addItem(.separator())
        let login = SMAppService.mainApp.status
        let loginTitle = login == .requiresApproval ? tr("로그인 항목 승인…","Approve in Login Items…","ログイン項目を許可…"):tr("로그인 시 자동 실행","Open at login","ログイン時に開く")
        _ = item(menu,loginTitle,"login",login == .enabled)
        let langs = group("언어 / Language / 言語")
        for (k,title) in [("auto",tr("자동","Automatic","自動")),("ko","한국어"),("en","English"),("ja","日本語")] {
            _ = item(langs,title,"lang:"+k,(defaults.string(forKey:"language") ?? "auto")==k)
        }
        let support = group(tr("도움말 및 업데이트","Help and updates","ヘルプと更新"))
        for (key,title) in [
            ("guide",tr("사용 방법","Quick start","使い方")),
            ("about",tr("프로그램 정보","About Stella Cursor","このアプリについて")),
            ("update",tr("업데이트 확인","Check for updates","更新を確認")),
            ("site",tr("프로젝트 페이지","Project page","プロジェクトページ")),
            ("privacy",tr("개인정보 안내","Privacy","プライバシー")),
            ("issues",tr("버그 제보","Report a bug","不具合の報告")),
            ("reset",tr("설정 초기화…","Reset preferences…","設定をリセット…"))
        ] { _ = item(support,title,key) }
        item(menu,tr("종료","Quit","終了"),"quit").keyEquivalent = "q"
    }
    @objc func choose(_ sender:NSMenuItem) {
        guard let key = sender.representedObject as? String else { return }
        switch key {
        case "settings":
            editingPoint = true;panel.orderOut(nil);broadcast.clear()
            do { try Preferences(self).run(self) } catch { _ = showNotice("Stella Cursor",error.localizedDescription) }
            editingPoint = false
        case "lowMemory":
            defaults.set(!low,forKey:"lowMemory");pack.configureCache();restartTimer()
        case "obs":
            if broadcast.running { broadcast.stop() }
            else { do { try broadcast.start() } catch { _ = showNotice("OBS",error.localizedDescription) } }
        case "mediaOBS":
            if let url=broadcast.url { NSPasteboard.general.clearContents();NSPasteboard.general.setString(url+"live.png",forType:.string) }
        case "copyOBS":
            if let url = broadcast.url { NSPasteboard.general.clearContents(); NSPasteboard.general.setString(url,forType:.string) }
        case "pointAll": point.save(id,all:true)
        case "point:0","point:1","point:2":
            ClickPoint(Int(key.suffix(1)) ?? 0).save(id)
        case "point:3":
            editingPoint = true
            panel.orderOut(nil)
            defer { editingPoint = false }
            do {
                let editor = PointEditor(frame:.zero)
                try editor.load(pack.sheet(id,"rest"),point)
                if let all = editor.edit(label(members.first{$0.id==id}?.name ?? id)) {
                    editor.value.save(id,all:all)
                }
            } catch { showError(error) }
        case "guide": guide()
        case "about": about()
        case "site": openPage(site)
        case "privacy": openPage(site+"#privacy")
        case "issues": openPage(issues)
        case "update": checkUpdate()
        case "reset":
            if showNotice(tr("설정 초기화","Reset preferences","設定のリセット"),tr("로그인 항목은 유지하고 앱 설정을 초기화할까요?","Reset preferences and keep the login item unchanged?","ログイン項目を残してアプリの設定をリセットしますか？"),follow:tr("초기화","Reset","リセット")) {
                for k in ["lowMemory","member","size","language","visits","reduced","typing","effects","voice","guideSeen","shuffle","minutes","excludedMembers","remaining","showGuests"] { defaults.removeObject(forKey:k) }
                defaults.removeObject(forKey:"clickPoints")
                broadcast.stop();pack.configureCache();restartTimer()
                schedule()
                id = "mashiro"; sounds.removeAll(); updateKeys()
            }
        case "quit": NSApp.terminate(nil)
        case "pause": paused.toggle()
        case "showGuests":
            defaults.set(!showGuests,forKey:"showGuests")
            defaults.removeObject(forKey:"remaining")
            if !showGuests {
                let excluded = defaults.stringArray(forKey:"excludedMembers") ?? []
                if visibleIDs.allSatisfy({ excluded.contains($0) }) {
                    defaults.set(excluded.filter { guests.contains($0) },forKey:"excludedMembers")
                }
                if guests.contains(id) {
                    if shuffle { drawMember() }
                    else {
                        id = "mashiro"; defaults.set(id,forKey:"member"); sounds.removeAll()
                    }
                }
            }
        case "shuffle":
            defaults.set(!shuffle,forKey:"shuffle")
            defaults.removeObject(forKey:"remaining")
            if shuffle { drawMember() } else { schedule() }
        case "login":
            do {
                let service = SMAppService.mainApp
                if service.status == .enabled { try service.unregister() }
                else if service.status == .requiresApproval { SMAppService.openSystemSettingsLoginItems() }
                else { try service.register() }
            } catch { _ = showNotice("Stella Cursor",tr("시스템 설정의 로그인 항목을 확인하세요.","Check Login Items in System Settings.","システム設定でログイン項目を確認してください。")) }
        case "typing":
            if !defaults.bool(forKey:key) && !AXIsProcessTrusted() {
                let opt = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String:true] as CFDictionary
                _ = AXIsProcessTrustedWithOptions(opt)
                return
            }
            defaults.set(!defaults.bool(forKey:key),forKey:key); updateKeys()
        case "visits","effects","voice","reduced": defaults.set(!defaults.bool(forKey:key),forKey:key)
        default:
            if key.hasPrefix("minutes:"), let n = Int(key.dropFirst(8)), intervals.contains(n) {
                let start = !shuffle
                defaults.set(n,forKey:"minutes"); defaults.set(true,forKey:"shuffle")
                if start { drawMember() } else { schedule() }
            }
            if key.hasPrefix("pool:") {
                let target = String(key.dropFirst(5))
                var selected = Set(pool)
                if selected.contains(target) {
                    guard selected.count>1 else { return }
                    selected.remove(target)
                } else { selected.insert(target) }
                let hidden = (defaults.stringArray(forKey:"excludedMembers") ?? []).filter { !visibleIDs.contains($0) }
                defaults.set(hidden + visibleIDs.filter { !selected.contains($0) },forKey:"excludedMembers")
                defaults.removeObject(forKey:"remaining")
                if shuffle && !selected.contains(id) { drawMember() }
            }
            if key.hasPrefix("id:") {
                defaults.set(false,forKey:"shuffle"); defaults.removeObject(forKey:"remaining"); schedule()
                id = String(key.dropFirst(3)); defaults.set(id,forKey:"member"); sounds.removeAll(); sound("greeting",voice:true)
            }
            if key.hasPrefix("lang:") { defaults.set(String(key.dropFirst(5)),forKey:"language") }
            if key.hasPrefix("size:"), let n = Double(key.dropFirst(5)) { defaults.set(n/100,forKey:"size") }
        }
        point = ClickPoint.read(id)
        motion = Motion(); last = []
    }

    func verify() throws {
        guard status.button?.image != nil, Bundle.main.url(forResource:"AppIcon",withExtension:"icns") != nil,
              parseVersion("0.66") == currentVersion, parseVersion("0.66.1") != nil,
              parseVersion("https://example.com") == nil, status.menu?.items.contains(where:{$0.submenu?.items.count == 7}) == true
              else { throw PackError.invalid("release checks") }
        try pack.verify()
        guard !showGuests, pool.count == 14, !shuffle, minutes == 15 else { throw PackError.invalid("defaults") }
        func select(_ key:String) {
            let entry = NSMenuItem()
            entry.representedObject = key
            choose(entry)
        }
        select("point:2"); select("pointAll")
        select("id:tabi"); select("point:1")
        guard point.mode == 1, ClickPoint.read("hina").upper else { throw PackError.invalid("point settings") }
        let editor = PointEditor(frame:.zero)
        try editor.load(pack.sheet(id,"rest"),point)
        editor.place(CGPoint(x:72,y:280))
        guard editor.value == ClickPoint(3,56,112), editor.value.upper else { throw PackError.invalid("preview") }
        let test = CGPoint(x:500,y:500), screen = CGRect(x:0,y:0,width:1000,height:1000)
        var checked = 0
        for member in members {
            id = member.id
            point = ClickPoint(2)
            try render([Pose(name:"rest")])
            guard placement(test,screen,1) == CGPoint(x:549.5,y:416) else { throw PackError.invalid("upper left") }
            try render([Pose(name:"carry")])
            guard placement(test,screen,1) == test else { throw PackError.invalid("drag") }
            if guests.contains(id) { continue }
            for row in 0...1 {
                for col in 0..<5 {
                    try render([Pose(name:"tap",row:row,col:col)])
                    guard usesHand, placement(test,screen,1) == test, canvas.layers.first?.0.width == 384 else {
                        throw PackError.invalid("reach "+id)
                    }
                    checked += 1
                }
            }
        }
        guard checked == 140 else { throw PackError.invalid("reach count") }
        let settings = try Preferences(self)
        settings.preset.selectItem(at:2);settings.pick()
        guard settings.editor.value == ClickPoint(2),settings.toggles.count == 6 else { throw PackError.invalid("settings preview") }
        settings.editor.place(settings.editor.foot)
        guard settings.preset.indexOfSelectedItem==3 else { throw PackError.invalid("custom point") }
        print("PASS settings preview")
        print("PASS 140 upper-left frames, settings, editor and drag")
        select("id:mashiro"); select("point:0"); select("pointAll")
        select("showGuests")
        guard visibleIDs.suffix(2).elementsEqual(guests), pool.count == 16 else { throw PackError.invalid("guest order") }
        select("shuffle")
        var seen = Set([id])
        for _ in 1..<16 { drawMember(); seen.insert(id) }
        guard seen.count == 16 else { throw PackError.invalid("shuffle cycle") }
        select("id:kanna")
        select("showGuests")
        guard id == "mashiro", !shuffle else { throw PackError.invalid("manual fallback") }
        select("shuffle")
        defaults.set(guests,forKey:"remaining")
        for _ in 0..<28 {
            drawMember()
            guard !guests.contains(id) else { throw PackError.invalid("hidden guest") }
        }
        select("id:mashiro")
        print("PASS guest visibility, shuffle, fallback")
        guard members.count == 16, panel.ignoresMouseEvents, status.menu?.items.first(where:{$0.title.hasPrefix(tr("캐릭터","Character","キャラクター")+" · ")})?.submenu?.items.count == visibleIDs.count+4 else { throw PackError.invalid("menu") }
        for m in members {
            id = m.id
            guard memberNames[m.name] != nil else { throw PackError.invalid(m.id) }
            for key in ["tap","right","both","roll","type","carry","impact","pet","dizzy"] {
                motion.start(key,0,3)
                for t in [0.0,0.14,0.45,1.25] { try render(motion.poses(t,reduced:false,visits:true)) }
            }
            for t in [5.0,8.5,13.0,15.0,27.0] { try render(motion.poses(t,reduced:false,visits:true)) }
        }
        motion = Motion(); tick(); canvas.display()
        guard panel.isVisible, !canvas.layers.isEmpty else { throw PackError.invalid("panel") }
        panel.orderOut(nil)
    }
}
func showError(_ error: Error) {
    _ = showNotice("Stella Cursor",tr("캐릭터를 불러오지 못했습니다. 앱을 다시 열거나 공식 배포 페이지에서 다시 설치하세요.","Unable to load the character. Reopen the app or reinstall from the project page.","キャラクターを読み込めません。再起動するか配布ページから再インストールしてください。"))
}
defaults.register(defaults:["size":0.75,"visits":true,"effects":true,"minutes":15])
if ![0.35,0.5,0.75,1.0,1.25].contains(defaults.double(forKey:"size")) { defaults.removeObject(forKey:"size") }
let app = NSApplication.shared
app.setActivationPolicy(.accessory)
do {
    guard let url = Bundle.main.url(forResource:"Stella",withExtension:"scpack") else { throw PackError.invalid("resources") }
    let controller = try Controller(Resources(url:url,secret:packSecret))
    app.delegate = controller
    withExtendedLifetime(controller) { app.run() }
} catch {
    if testing { print("FAIL",error) } else { showError(error) }
    exit(1)
}
