// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "Glow",
    platforms: [.macOS(.v13)],
    targets: [
        .executableTarget(name: "Glow", path: "Sources/Glow")
    ]
)
