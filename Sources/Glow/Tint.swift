import CoreGraphics
import Foundation

/// Maps a tint level (0 = none, 1 = pure red) to per-channel multipliers.
/// The path roughly follows the colour of warm light (blackbody) down to ~1500K,
/// then drops the remaining green to end at pure red.
enum Tint {
    struct Stop { let level: Double; let kelvin: Double; let r: Double; let g: Double; let b: Double }

    static let stops: [Stop] = [
        Stop(level: 0.00, kelvin: 6500, r: 1, g: 1.000, b: 1.000),
        Stop(level: 0.20, kelvin: 4000, r: 1, g: 0.829, b: 0.648),
        Stop(level: 0.40, kelvin: 3000, r: 1, g: 0.720, b: 0.429),
        Stop(level: 0.55, kelvin: 2500, r: 1, g: 0.644, b: 0.288),
        Stop(level: 0.70, kelvin: 2000, r: 1, g: 0.544, b: 0.087),
        Stop(level: 0.85, kelvin: 1500, r: 1, g: 0.395, b: 0.000),
        Stop(level: 1.00, kelvin: 0,    r: 1, g: 0.000, b: 0.000),
    ]

    static func rgb(_ level: Double) -> (r: Double, g: Double, b: Double) {
        let l = min(max(level, 0), 1)
        for i in 1..<stops.count where l <= stops[i].level {
            let a = stops[i - 1], b = stops[i]
            let t = (l - a.level) / (b.level - a.level)
            return (a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t)
        }
        return (1, 0, 0)
    }

    /// Human label for the slider, e.g. "≈ 2000 K" or "Pure red".
    static func label(_ level: Double) -> String {
        if level >= 0.95 { return "Pure red" }
        let l = min(max(level, 0), 0.85)
        for i in 1..<stops.count where l <= stops[i].level {
            let a = stops[i - 1], b = stops[i]
            let t = (l - a.level) / (b.level - a.level)
            let k = a.kelvin + (b.kelvin - a.kelvin) * t
            return "≈ \(Int((k / 50).rounded() * 50)) K"
        }
        return "Pure red"
    }
}

/// Applies the tint by scaling each display's gamma table. Same technique f.lux uses;
/// needs no permissions. macOS resets the tables automatically if the app exits or crashes.
final class GammaController {
    private struct Table { var r: [CGGammaValue]; var g: [CGGammaValue]; var b: [CGGammaValue] }
    private var base: [CGDirectDisplayID: Table] = [:]

    /// Reset to the system colour profile and remember each display's untinted table.
    func captureBase() {
        CGDisplayRestoreColorSyncSettings()
        base = [:]
        for id in onlineDisplays() {
            let cap = CGDisplayGammaTableCapacity(id)
            var r = [CGGammaValue](repeating: 0, count: Int(cap))
            var g = r, b = r
            var count: UInt32 = 0
            if cap > 0, CGGetDisplayTransferByTable(id, cap, &r, &g, &b, &count) == .success, count > 1 {
                let n = Int(count)
                base[id] = Table(r: Array(r[..<n]), g: Array(g[..<n]), b: Array(b[..<n]))
            } else {
                let ramp = (0..<256).map { CGGammaValue($0) / 255 }
                base[id] = Table(r: ramp, g: ramp, b: ramp)
            }
        }
    }

    func apply(level: Double) {
        let (rm, gm, bm) = Tint.rgb(level)
        for (id, t) in base {
            let r = t.r.map { $0 * CGGammaValue(rm) }
            let g = t.g.map { $0 * CGGammaValue(gm) }
            let b = t.b.map { $0 * CGGammaValue(bm) }
            CGSetDisplayTransferByTable(id, UInt32(r.count), r, g, b)
        }
    }

    func restore() {
        CGDisplayRestoreColorSyncSettings()
    }

    private func onlineDisplays() -> [CGDirectDisplayID] {
        var count: UInt32 = 0
        CGGetOnlineDisplayList(0, nil, &count)
        var ids = [CGDirectDisplayID](repeating: 0, count: Int(count))
        CGGetOnlineDisplayList(count, &ids, &count)
        return Array(ids.prefix(Int(count)))
    }
}
