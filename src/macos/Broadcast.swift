// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import AppKit
import Network

// Transmit the rendered sprite only. No window or display capture.
final class Broadcast {
    private let queue = DispatchQueue(label:"stella.obs")
    private let path = "/"+UUID().uuidString+"/"
    private var listener: NWListener?
    private var clients = [ObjectIdentifier:NWConnection]()
    private var lastRequest = -Double.infinity
    private var lastFrame = -Double.infinity
    private var frame = "null"
    private var cached = ""
    private var previous = [(CGImage,CGRect,Bool)]()
    var url: String? { listener?.port.map { "http://127.0.0.1:\($0.rawValue)"+path } }
    var running: Bool { listener != nil }
    func start() throws {
        let params = NWParameters.tcp
        params.requiredLocalEndpoint = .hostPort(host:"127.0.0.1",port:.any)
        let service = try NWListener(using:params)
        listener = service
        service.stateUpdateHandler = { [weak self,weak service] state in
            if case .failed = state, self?.listener === service { self?.stop(); NSSound.beep() }
        }
        service.newConnectionHandler = { [weak self] c in
            guard let self = self, self.running, self.clients.count < 8 else { c.cancel(); return }

            let key = ObjectIdentifier(c)
            self.clients[key] = c
            c.start(queue:self.queue)
            DispatchQueue.main.asyncAfter(deadline:.now()+2) { [weak self,weak c] in
                if let c = c, self?.media !== c { self?.clients.removeValue(forKey:ObjectIdentifier(c)); c.cancel() }
            }
            self.read(c,Data())
        }
        service.start(queue:.main)
    }
    private func read(_ c:NWConnection,_ prefix:Data) {
        c.receive(minimumIncompleteLength:1,maximumLength:8192) { [weak self] part,_,done,err in
            guard let part = part,err == nil,part.count+prefix.count <= 8192 else { c.cancel();return }
            let data = prefix+part
            guard let end = data.range(of:Data("\r\n\r\n".utf8)) else {
                if !done { self?.read(c,data) };return
            }
            let lines = String(decoding:data[..<end.lowerBound],as:UTF8.self).components(separatedBy:"\r\n")
            DispatchQueue.main.async {

                guard let self = self,let port = self.listener?.port,
                      lines.contains(where:{$0.lowercased()=="host: 127.0.0.1:\(port.rawValue)"}) else { c.cancel();return }

                if lines.first=="GET "+self.path+"live.png HTTP/1.1" {
                    if let old = self.media { self.clients.removeValue(forKey:ObjectIdentifier(old));old.cancel() }
                    self.media=c
                    let headers="HTTP/1.1 200 OK\r\nContent-Type: image/png\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"
                    c.send(content:Data(headers.utf8),completion:.contentProcessed { _ in })
                    self.stream(c);return
                }
                var body = "",type = "text/html"
                if lines.first=="GET "+self.path+" HTTP/1.1" { body = Self.html }
                else if lines.first=="GET "+self.path+"frame HTTP/1.1" {
                    self.lastRequest = ProcessInfo.processInfo.systemUptime
                    body = self.lastRequest-self.lastFrame < 0.35 ? self.frame:"null"
                    type = "application/json"
                }
                let status = body.isEmpty ? "404 Not Found":"200 OK"
                let response = "HTTP/1.1 \(status)\r\nContent-Type: \(type)\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\nContent-Length: \(body.utf8.count)\r\nConnection: close\r\n\r\n"+body
                c.send(content:Data(response.utf8),completion:.contentProcessed { [weak self] _ in
                    c.cancel()
                    DispatchQueue.main.async { self?.clients.removeValue(forKey:ObjectIdentifier(c)) }
                })
            }
        }
    }
    // OBS Media Source uses FFmpeg's png_pipe demuxer at 25 fps.
    // Generate one alpha frame at a time off the event loop, applying backpressure.
    private var media:NWConnection?
    private var image:CGImage?
    private var rect=CGRect.zero
    private var encoded:(CGImage?,CGRect,Data)?

    private func stream(_ c:NWConnection) {
        guard media === c else { return }
        let began = ProcessInfo.processInfo.systemUptime
        lastRequest = began
        let sprite = frame != "null" && began-lastFrame < 0.35 ? image:nil
        let dest = rect
        let unchanged:Data?
        if let last=encoded,last.0 === sprite,last.1 == dest { unchanged=last.2 }
        else { unchanged=nil }
        queue.async { [weak self] in
            let bytes:Data? = unchanged ?? autoreleasepool {
                guard let ctx=CGContext(data:nil,width:1280,height:720,bitsPerComponent:8,bytesPerRow:0,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
                ctx.clear(CGRect(x:0,y:0,width:1280,height:720))
                if let sprite = sprite { ctx.draw(sprite,in:dest) }
                guard let result=ctx.makeImage() else { return nil }
                return NSBitmapImageRep(cgImage:result).representation(using:.png,properties:[:])
            }
            c.send(content:bytes,completion:.contentProcessed { error in
                DispatchQueue.main.async {
                    guard let self=self, self.media === c else {return}
                    guard let bytes=bytes,error == nil else {
                        self.media=nil;self.encoded=nil;self.clients.removeValue(forKey:ObjectIdentifier(c));c.cancel();return
                    }
                    self.encoded=(sprite,dest,bytes)
                    let wait=max(0,0.04-(ProcessInfo.processInfo.systemUptime-began))
                    DispatchQueue.main.asyncAfter(deadline:.now()+wait) { [weak self] in self?.stream(c) }
                }
            })
        }
    }
    func stop() {
        media=nil;image=nil;encoded=nil
        listener?.cancel();listener = nil
        for c in clients.values { c.cancel() }
        clients.removeAll();previous.removeAll();cached = "";clear()
    }
    func clear() { frame = "null" }
    func push(_ canvas:Canvas,_ origin:CGPoint,_ screen:CGRect,_ low:Bool) {
        let now = ProcessInfo.processInfo.systemUptime
        guard running,now-lastRequest < 1,now-lastFrame >= (low ? 0.06:0.029) else { return }
        lastFrame = now
        if !canvas.layers.elementsEqual(previous,by:{ $0.0 === $1.0 && $0.1 == $1.1 && $0.2 == $1.2 }) {
            guard let ctx = CGContext(data:nil,width:360,height:360,bitsPerComponent:8,bytesPerRow:0,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue) else { return }
            canvas.paint(ctx)
            guard let image = ctx.makeImage(),let png = NSBitmapImageRep(cgImage:image).representation(using:.png,properties:[:]) else { return }
            self.image = image;cached = png.base64EncodedString();previous = canvas.layers
        }
        let x = (origin.x-screen.minX)/screen.width, y = (screen.maxY-origin.y-360)/screen.height
        rect=CGRect(x:x*1280,y:(origin.y-screen.minY)*720/screen.height,width:360*1280/screen.width,height:360*720/screen.height)
        frame = "[\(x),\(y),\(360/screen.width),\(360/screen.height),1,\"\(cached)\"]"
    }
    static let html = """
<!doctype html><meta charset=utf-8><style>body{margin:0;overflow:hidden;background:transparent}img{position:fixed}</style><img hidden><script>
const im=document.querySelector('img');let last=0;
setInterval(()=>{if(performance.now()-last>450)im.hidden=true},100);
async function tick(){
 try{
 const r=await fetch('frame',{cache:'no-store',signal:AbortSignal.timeout(800)});
 if(!r.ok)throw Error();
 const f=await r.json();
 if(!f)im.hidden=true;
 else{
 const [x,y,w,h,a,png]=f;
 im.src='data:image/png;base64,'+png;
 await im.decode();
 Object.assign(im.style,{left:x*100+'%',top:y*100+'%',width:w*100+'%',height:h*100+'%',opacity:a});
 last=performance.now();im.hidden=false;
 }
 }catch{im.hidden=true}
 setTimeout(tick,30)
}tick()
</script>
"""
}
