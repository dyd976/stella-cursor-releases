// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
import AppKit
import CryptoKit
import ImageIO

enum PackError: Error { case invalid(String) }
struct Cel: Decodable {
    let x, y, w, h, ax, ay: Int
    let hx, hy: Int?
    var rect: CGRect { CGRect(x: x, y: y, width: w, height: h) }
}
struct Grid: Decodable { let rows: [[Cel]]; let units: [Double] }
struct Member: Decodable { let id, name, fanName: String }
let ids = "huya yuni kanna hina lize mashiro tabi nana riko rin shibuki hiyori mary rang toa gangji".components(separatedBy: " ")
let sheets = "walk run rest gesture life tumble type tap both effort carry impact play write turn brake load volume fan bond".components(separatedBy: " ")

final class Resources {
    private let bytes: Data
    private let key: SymmetricKey
    private let entries: [String:[Int]]
    private let cache = NSCache<NSString,Sheet>()
    private var strideClips = [String:[[Int]]]()
    init(url: URL, secret: String) throws {
        guard let raw = Data(base64Encoded: secret), raw.count == 32 else { throw PackError.invalid("key") }
        key = SymmetricKey(data: raw)
        bytes = try Data(contentsOf: url, options: .mappedIfSafe)
        let end = bytes.count - 4
        let size = bytes.suffix(4).reversed().reduce(0) { $0 * 256 + Int($1) }
        guard size > 0, size < 100000, size <= end else { throw PackError.invalid("size") }
        entries = try JSONDecoder().decode([String:[Int]].self, from: bytes.subdata(in: end-size..<end))
        guard entries.count == 723 else { throw PackError.invalid("count") }
        for (path, pair) in entries {
            guard pair.count == 2, pair[0] >= 0, pair[1] > 28, pair[1] < 4200000,
                  pair[0] <= end-size-pair[1] else { throw PackError.invalid(path) }
        }
        strideClips = try JSONDecoder().decode([String:[[Int]]].self, from: load("StrideClips.json"))
        configureCache()
    }
    func configureCache() {
        cache.removeAllObjects()
        let low = defaults.bool(forKey:"lowMemory")
        cache.countLimit = low ? 2:6
        cache.totalCostLimit = (low ? 14:40) * 1024 * 1024
    }
    func load(_ path: String) throws -> Data {
        guard let item = entries[path] else { throw PackError.invalid(path) }
        let box = try AES.GCM.SealedBox(combined: bytes.subdata(in: item[0]..<(item[0]+item[1])))
        return try AES.GCM.open(box, using: key, authenticating: Data(path.utf8))
    }
    func members() throws -> [Member] {
        try ids.map { id in
            let member = try JSONDecoder().decode(Member.self, from: load("assets/"+id+"/character.json"))
            guard member.id == id else { throw PackError.invalid(id) }
            return member
        }
    }
    func sheet(_ id: String, _ name: String) throws -> Sheet {
        let path = "assets/"+id+"/"+name
        if let hit = cache.object(forKey: path as NSString) { return hit }
        let sheet = try Sheet(grid: load(path+".json"), png: load(path+".png"), clips: strideClips[id+"/"+name])
        cache.setObject(sheet, forKey: path as NSString, cost: sheet.image.bytesPerRow * sheet.image.height)
        return sheet
    }
    func verify() throws {
        for member in try members() {
            let greeting = "assets/"+member.id+"/greeting.wav"
            guard let sound = NSSound(data: try load(greeting)), sound.duration > 0 else {
                throw PackError.invalid(greeting)
            }
            if member.id == "gangji" || member.id == "kanna" {
                print("PASS greeting", member.id, sound.duration)
            }
            for name in sheets + (["gangji","kanna"].contains(member.id) ? [] : ["reach"]) {
                try autoreleasepool {
                    let s = try sheet(member.id, name)
                    for row in s.grid.rows {
                        for frame in row {
                            guard s.image.cropping(to: frame.rect) != nil else { throw PackError.invalid(name) }
                        }
                    }
                }
            }
        }
        for path in entries.keys where path.hasSuffix(".wav") {
            guard NSSound(data: try load(path)) != nil else { throw PackError.invalid(path) }
        }
    }
}
final class Sheet {
    let image: CGImage
    let grid: Grid
    init(grid data: Data, png: Data, clips: [[Int]]? = nil) throws {
        grid = try JSONDecoder().decode(Grid.self, from: data)
        guard let source = CGImageSourceCreateWithData(png as CFData, nil),
              let im = CGImageSourceCreateImageAtIndex(source, 0, nil),
              grid.rows.count == grid.units.count, !grid.rows.isEmpty else { throw PackError.invalid("sheet") }
        let bounds = CGRect(x: 0, y: 0, width: im.width, height: im.height)
        if let clips = clips {
            guard im.width == 1254, im.height == 1254,
                  let context = CGContext(data: nil, width: im.width, height: im.height,
                    bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
                    bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { throw PackError.invalid("stride sheet") }
            context.draw(im, in: bounds)
            context.setBlendMode(.clear)
            // Shared atlas coordinates start at the upper left. Core Graphics starts below.
            for xy in clips {
                guard xy.count >= 6, xy.count.isMultiple(of: 2) else { throw PackError.invalid("stride clip") }
                context.beginPath()
                context.move(to: CGPoint(x: xy[0], y: im.height - xy[1]))
                for i in stride(from: 2, to: xy.count, by: 2) {
                    context.addLine(to: CGPoint(x: xy[i], y: im.height - xy[i+1]))
                }
                context.closePath()
                context.fillPath(using: .evenOdd)
            }
            guard let result = context.makeImage() else { throw PackError.invalid("stride cache") }
            image = result
        } else {
            image = im
        }
        for (i,row) in grid.rows.enumerated() {
            guard !row.isEmpty, grid.units[i] > 0, grid.units[i] <= 4,
                row.allSatisfy({ $0.w > 0 && $0.h > 0 && bounds.contains($0.rect) }) else { throw PackError.invalid("frame") }
        }
    }
}
