import Foundation

/// Where we are in the evening cycle: start → (fade) → full → (hold) → morning → (off) → start.
enum Phase {
    case off(nextStart: Int)
    case fading(progress: Double, fullAt: Int)
    case full(until: Int)
}

enum Schedule {
    static let day = 24 * 60

    private static func wrap(_ x: Double) -> Double {
        let d = Double(day)
        return (x.truncatingRemainder(dividingBy: d) + d).truncatingRemainder(dividingBy: d)
    }

    static func minutesSinceMidnight(_ date: Date) -> Double {
        let c = Calendar.current.dateComponents([.hour, .minute, .second], from: date)
        return Double(c.hour! * 60 + c.minute!) + Double(c.second!) / 60
    }

    /// The three times must come in order start → full → morning going forward around the clock.
    static func isValid(_ s: Settings) -> Bool {
        let fadeLen = wrap(Double(s.fullAt - s.fadeStart))
        let holdLen = wrap(Double(s.morning - s.fullAt))
        return fadeLen + holdLen < Double(day)
    }

    static func phase(at date: Date, _ s: Settings) -> Phase {
        let fadeLen = wrap(Double(s.fullAt - s.fadeStart))
        let holdLen = wrap(Double(s.morning - s.fullAt))
        let sinceStart = wrap(minutesSinceMidnight(date) - Double(s.fadeStart))

        if sinceStart < fadeLen {
            return .fading(progress: sinceStart / fadeLen, fullAt: s.fullAt)
        } else if sinceStart < fadeLen + holdLen {
            return .full(until: s.morning)
        } else {
            return .off(nextStart: s.fadeStart)
        }
    }

    /// 0 = normal screen, 1 = full configured strength.
    static func progress(at date: Date, _ s: Settings) -> Double {
        switch phase(at: date, s) {
        case .off: return 0
        case .fading(let p, _): return p
        case .full: return 1
        }
    }

    static func format(_ minutes: Int) -> String {
        let f = DateFormatter()
        f.timeStyle = .short
        f.dateStyle = .none
        let date = Calendar.current.startOfDay(for: Date()).addingTimeInterval(TimeInterval(minutes * 60))
        return f.string(from: date)
    }
}
