import ServiceManagement
import SwiftUI

struct SettingsView: View {
    @ObservedObject var settings: Settings
    var onStrengthChange: () -> Void

    @State private var launchAtLogin = SMAppService.mainApp.status == .enabled
    @State private var loginError: String?

    var body: some View {
        Form {
            Section("Schedule") {
                DatePicker("Start fading at", selection: time(\.fadeStart), displayedComponents: .hourAndMinute)
                DatePicker("Full strength by", selection: time(\.fullAt), displayedComponents: .hourAndMinute)
                DatePicker("Back to normal at", selection: time(\.morning), displayedComponents: .hourAndMinute)
                if !Schedule.isValid(settings) {
                    Text("Times should go in order: start → full → back to normal.")
                        .font(.caption).foregroundStyle(.red)
                }
            }

            Section("Strength at night") {
                HStack {
                    Text("Warm").font(.caption).foregroundStyle(.secondary)
                    Slider(value: $settings.strength, in: 0.1...1)
                    Text("Red").font(.caption).foregroundStyle(.secondary)
                }
                HStack {
                    let c = Tint.rgb(settings.strength)
                    RoundedRectangle(cornerRadius: 4)
                        .fill(Color(red: c.r, green: c.g, blue: c.b))
                        .frame(width: 36, height: 18)
                        .overlay(RoundedRectangle(cornerRadius: 4).stroke(.secondary.opacity(0.4)))
                    Text("White becomes this · \(Tint.label(settings.strength))")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }

            Section {
                Toggle("Launch at login", isOn: $launchAtLogin)
                if let loginError {
                    Text(loginError).font(.caption).foregroundStyle(.red)
                }
            }
        }
        .formStyle(.grouped)
        .frame(width: 380)
        .fixedSize(horizontal: false, vertical: true)
        .onChange(of: settings.strength) { _ in onStrengthChange() }
        .onChange(of: launchAtLogin) { setLaunchAtLogin($0) }
    }

    /// Bridges a "minutes since midnight" setting to a Date for DatePicker.
    private func time(_ key: ReferenceWritableKeyPath<Settings, Int>) -> Binding<Date> {
        Binding(
            get: {
                Calendar.current.startOfDay(for: Date()).addingTimeInterval(TimeInterval(settings[keyPath: key] * 60))
            },
            set: { date in
                let c = Calendar.current.dateComponents([.hour, .minute], from: date)
                settings[keyPath: key] = c.hour! * 60 + c.minute!
            }
        )
    }

    private func setLaunchAtLogin(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
            loginError = SMAppService.mainApp.status == .requiresApproval
                ? "Approve Glow in System Settings › General › Login Items." : nil
        } catch {
            loginError = "Couldn't change login item: \(error.localizedDescription)"
        }
    }
}
