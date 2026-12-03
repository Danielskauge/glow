import Foundation

/// User settings, persisted in UserDefaults. Times are minutes since midnight.
final class Settings: ObservableObject {
    static let shared = Settings()
    private let defaults = UserDefaults.standard

    @Published var enabled: Bool { didSet { defaults.set(enabled, forKey: "enabled") } }
    /// When the fade towards red begins.
    @Published var fadeStart: Int { didSet { defaults.set(fadeStart, forKey: "fadeStart") } }
    /// When the screen reaches full strength.
    @Published var fullAt: Int { didSet { defaults.set(fullAt, forKey: "fullAt") } }
    /// When the screen snaps back to normal.
    @Published var morning: Int { didSet { defaults.set(morning, forKey: "morning") } }
    /// How strong the tint is at its peak, 0 (none) ... 1 (pure red).
    @Published var strength: Double { didSet { defaults.set(strength, forKey: "strength") } }

    private init() {
        defaults.register(defaults: [
            "enabled": true,
            "fadeStart": 20 * 60,
            "fullAt": 23 * 60,
            "morning": 7 * 60,
            "strength": 0.75,
        ])
        enabled = defaults.bool(forKey: "enabled")
        fadeStart = defaults.integer(forKey: "fadeStart")
        fullAt = defaults.integer(forKey: "fullAt")
        morning = defaults.integer(forKey: "morning")
        strength = defaults.double(forKey: "strength")
    }
}
