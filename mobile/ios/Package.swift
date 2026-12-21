// swift-tools-version: 6.0
import PackageDescription

let package = Package(
    name: "DoudiTracker",
    platforms: [.iOS(.v17)],
    products: [
        .library(name: "DoudiTracker", targets: ["DoudiTracker"]),
    ],
    targets: [
        .target(
            name: "DoudiTracker",
            path: "Sources/DoudiTracker",
            swiftSettings: [.swiftLanguageMode(.v5)]
        ),
    ]
)
