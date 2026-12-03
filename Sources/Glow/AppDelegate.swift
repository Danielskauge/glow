import AppKit
import Combine
import SwiftUI

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private let settings = Settings.shared
    private let gamma = GammaController()
    private var statusItem: NSStatusItem!
    private var statusLine: NSMenuItem!
    private var enabledItem: NSMenuItem!
    private var timer: Timer?
    private var previewUntil: Date?
    private var settingsWindow: NSWindow?
    private var cancellables = Set<AnyCancellable>()

    func applicationDidFinishLaunching(_ notification: Notification) {
        gamma.captureBase()
        setUpMenu()

        // Re-apply regularly: keeps the fade moving and undoes any reset by macOS.
        timer = Timer.scheduledTimer(withTimeInterval: 15, repeats: true) { [weak self] _ in self?.update() }

        // Displays plugged in/out or waking from sleep: re-read their base tables.
        let recapture: (Notification) -> Void = { [weak self] _ in
            self?.gamma.captureBase()
            self?.update()
        }
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification,
                                               object: nil, queue: .main, using: recapture)
        let ws = NSWorkspace.shared.notificationCenter
        ws.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main, using: recapture)
        ws.addObserver(forName: NSWorkspace.screensDidWakeNotification, object: nil, queue: .main, using: recapture)

        // Any settings change takes effect immediately.
        settings.objectWillChange
            .receive(on: DispatchQueue.main)
            .sink { [weak self] in self?.update() }
            .store(in: &cancellables)

        update()

        // First launch: show the settings so a new user sees Glow is running (it has no Dock icon).
        if !UserDefaults.standard.bool(forKey: "launchedBefore") {
            UserDefaults.standard.set(true, forKey: "launchedBefore")
            openSettings()
        }
    }

    func applicationWillTerminate(_ notification: Notification) {
        gamma.restore()
    }

    // MARK: - Core

    private func currentLevel() -> Double {
        if let until = previewUntil, until > Date() { return settings.strength }
        guard settings.enabled else { return 0 }
        return Schedule.progress(at: Date(), settings) * settings.strength
    }

    private func update() {
        gamma.apply(level: currentLevel())
        updateIcon()
    }

    /// Show full strength briefly while the strength slider is being moved.
    func previewStrength() {
        previewUntil = Date().addingTimeInterval(2)
        update()
        DispatchQueue.main.asyncAfter(deadline: .now() + 2.1) { [weak self] in self?.update() }
    }

    // MARK: - Menu bar

    private func setUpMenu() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        let menu = NSMenu()
        menu.delegate = self

        statusLine = NSMenuItem(title: "", action: nil, keyEquivalent: "")
        statusLine.isEnabled = false
        menu.addItem(statusLine)
        menu.addItem(.separator())

        enabledItem = NSMenuItem(title: "Enabled", action: #selector(toggleEnabled), keyEquivalent: "")
        enabledItem.target = self
        menu.addItem(enabledItem)

        let settingsItem = NSMenuItem(title: "Settings…", action: #selector(openSettings), keyEquivalent: ",")
        settingsItem.target = self
        menu.addItem(settingsItem)
        menu.addItem(.separator())

        menu.addItem(NSMenuItem(title: "Quit Glow", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"))
        statusItem.menu = menu
    }

    func menuWillOpen(_ menu: NSMenu) {
        enabledItem.state = settings.enabled ? .on : .off
        statusLine.title = statusText()
    }

    private func statusText() -> String {
        guard settings.enabled else { return "Disabled" }
        switch Schedule.phase(at: Date(), settings) {
        case .off(let next):
            return "Normal — fade starts at \(Schedule.format(next))"
        case .fading(let p, let full):
            return "Fading \(Int(p * 100))% — full at \(Schedule.format(full))"
        case .full(let until):
            return "Full strength until \(Schedule.format(until))"
        }
    }

    private func updateIcon() {
        let symbol: String
        if !settings.enabled {
            symbol = "sun.max"
        } else {
            switch Schedule.phase(at: Date(), settings) {
            case .off: symbol = "sun.max"
            case .fading: symbol = "sunset.fill"
            case .full: symbol = "moon.fill"
            }
        }
        let image = NSImage(systemSymbolName: symbol, accessibilityDescription: "Glow")
        image?.isTemplate = true
        statusItem.button?.image = image
    }

    @objc private func toggleEnabled() {
        settings.enabled.toggle()
    }

    @objc private func openSettings() {
        if settingsWindow == nil {
            let view = SettingsView(settings: settings, onStrengthChange: { [weak self] in self?.previewStrength() })
            let window = NSWindow(contentViewController: NSHostingController(rootView: view))
            window.title = "Glow Settings"
            window.styleMask = [.titled, .closable]
            window.isReleasedWhenClosed = false
            window.center()
            settingsWindow = window
        }
        NSApp.activate(ignoringOtherApps: true)
        settingsWindow?.makeKeyAndOrderFront(nil)
    }
}
