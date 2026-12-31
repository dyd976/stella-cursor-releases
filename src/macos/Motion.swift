// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import Foundation

struct Pose: Equatable {
    let name: String
    var row = 0, col = 0
    var mirror = false
    var offset: CGFloat = 0
}
struct Motion {
    var previous: CGPoint?
    var lastMove = 0.0, lastInput = 0.0, clock = 0.0, stride = 0.0
    var speed = 0.0, direction = 0, lastSign = 0
    var turns: [(Double,Double)] = []
    var distance = 0.0
    var action = "", since = 0.0, until = 0.0
    var down: CGPoint?
    var reverse = false
    var fixed: CGPoint?
    var lastImpact = -10.0
    var typingStep = 0
    mutating func start(_ key: String, _ now: Double, _ duration: Double) {
        action = key; since = now; until = now+duration; lastInput = now
        fixed = nil; turns.removeAll(); distance = 0
    }
    mutating func move(_ p: CGPoint, _ now: Double, _ bounds: CGRect, reduced: Bool) -> String? {
        defer { previous = p; clock = now }
        guard let q = previous else { lastMove = now; return nil }
        let dx = p.x-q.x, dy = q.y-p.y, len = hypot(dx,dy)
        let dt = min(0.1, max(0.005,now-clock))
        guard len > 0 else { if now-lastMove > 0.12 { speed = 0 }; return nil }
        if now-lastMove > 0.22 { turns.removeAll(); distance = 0; lastSign = 0 }
        lastMove = now
        speed = 0.55*speed + 0.45*len/dt
        direction = (Int((atan2(dx,dy)*4/Double.pi).rounded())+8)%8
        stride = (stride + len/18).truncatingRemainder(dividingBy: 4)
        if let origin = down {
            if hypot(origin.x-p.x,origin.y-p.y) > 4 && action != "carry" { start("carry",now,3600) }
            return nil
        }
        if action == "type" { until = now }
        if let anchor = fixed, now < until {
            if hypot(p.x-anchor.x,p.y-anchor.y) < 85 { return nil }
            fixed = nil; until = now
        }
        guard !reduced, len < 260 else { return nil }
        if !bounds.insetBy(dx: 2,dy: 2).contains(p), bounds.insetBy(dx: 2,dy: 2).contains(q),
           speed > 460, now-lastImpact > 0.55 {
            lastImpact = now; start("impact",now,0.44); return "bonk"
        }
        guard abs(dx) > abs(dy)*1.4, abs(dx) > 1 else { return nil }
        let sign = dx > 0 ? 1 : -1
        if sign != lastSign {
            if distance > 6 { turns.append((now,distance)) }
            distance = 0; lastSign = sign
        }
        distance += abs(dx)
        turns.removeAll { now-$0.0 > 0.85 }
        if turns.count >= 4 {
            let strong = turns.reduce(0.0) { $0+$1.1 } > 245
            start(strong ? "dizzy":"pet",now,strong ? 2.6:1.5)
            fixed = p
            return strong ? "dizzy":"sparkle"
        }
        return nil
    }
    func poses(_ now: Double, reduced: Bool, visits: Bool) -> [Pose] {
        let t = max(0,now-since), age = max(0,now-max(lastMove,lastInput))
        let left = direction > 4
        func frame(_ n: Int,_ rate: Double) -> Int { min(n-1,Int(t*rate)) }
        if now < until {
            switch action {
            case "tap","right": return [Pose(name:"tap",row:action == "right" ? 1:0,col:frame(5,17))]
            case "both": return [Pose(name:"both",col:frame(4,15))]
            case "roll":
                let i = reverse ? 15-frame(16,40):frame(16,40)
                return [Pose(name:"tumble",row:i/4,col:i%4)]
            case "type":
                let i = (typingStep*4+frame(4,20))%16
                return [Pose(name:"type",row:i/4,col:i%4)]
            case "carry": return [Pose(name:"carry",col:Int(t*12)%8,mirror:left)]
            case "impact": return [Pose(name:"impact",col:frame(8,18),mirror:left)]
            case "pet": return [Pose(name:"gesture",row:3,col:1+Int(t*5)%2)]
            case "dizzy": return [Pose(name:"gesture",row:t<1 ? 1:2,col:Int(t*5)%4)]
            default: break
            }
        }
        if now-lastMove < 0.11 && speed > 0 {
            let d = left ? 8-direction:direction
            let run = d==3 || (speed>550 && (d==1 || d==2))
            return [Pose(name:run ? "run":"walk",row:run ? d-1:min(3,d),col:reduced ? 1:Int(stride),mirror:left)]
        }
        if !reduced && visits && age >= 8 && age < 18 {
            let s = age-8
            if s < 2 || s > 8 {
                let x = min(s,10-s)
                return [Pose(name:"rest"),Pose(name:"fan",col:Int(s*6)%4,offset:110-34*x)]
            }
            // The companion is already painted in the character's arms.
            return [Pose(name:"bond",row:s<5 ? 0:1,col:Int(s*3)%4)]
        }
        if !reduced && age > 26 { return [Pose(name:"rest",row:2,col:2+Int(age)%2)] }
        return [Pose(name:"rest",row:age>4 ? 1:0,col:age>4 ? 2:(age.truncatingRemainder(dividingBy:4)>3.8 ? 2:0))]
    }
}
