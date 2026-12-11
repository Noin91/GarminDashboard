// Erzeugt icon.icns, nur nach einer Änderung am Icon nötig: swift scripts/app/icon.swift scripts/app
import AppKit

let folder = CommandLine.arguments[1]
let set = NSTemporaryDirectory() + "GarminDashboard.iconset"
try? FileManager.default.createDirectory(atPath: set, withIntermediateDirectories: true)

// Farben wie in wwwroot/app.css.
func color(_ hex: Int) -> NSColor {
    NSColor(srgbRed: CGFloat(hex >> 16 & 255) / 255, green: CGFloat(hex >> 8 & 255) / 255, blue: CGFloat(hex & 255) / 255, alpha: 1)
}

func draw(_ pixels: Int) -> Data {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels, bitsPerSample: 8,
        samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    let context = NSGraphicsContext(bitmapImageRep: rep)!
    NSGraphicsContext.current = context
    context.cgContext.scaleBy(x: CGFloat(pixels) / 1024, y: CGFloat(pixels) / 1024)

    color(0x0F1218).setFill()
    NSBezierPath(roundedRect: NSRect(x: 100, y: 100, width: 824, height: 824), xRadius: 186, yRadius: 186).fill()

    // Balken wie im Nachtdiagramm, der letzte hervorgehoben.
    for (i, height) in [200, 280, 230, 330].enumerated() {
        color(i == 3 ? 0x6EA8FE : 0x262D38).setFill()
        NSBezierPath(roundedRect: NSRect(x: 272 + i * 130, y: 250, width: 90, height: height), xRadius: 22, yRadius: 22).fill()
    }
    let line = NSBezierPath()
    for (i, y) in [560, 690, 620, 770].enumerated() {
        let point = NSPoint(x: 317 + i * 130, y: y)
        i == 0 ? line.move(to: point) : line.line(to: point)
    }
    line.lineWidth = 34
    line.lineCapStyle = .round
    line.lineJoinStyle = .round
    color(0xF3F4F6).setStroke()
    line.stroke()
    context.flushGraphics()
    return rep.representation(using: .png, properties: [:])!
}

for size in [16, 32, 128, 256, 512] {
    try draw(size).write(to: URL(fileURLWithPath: "\(set)/icon_\(size)x\(size).png"))
    try draw(size * 2).write(to: URL(fileURLWithPath: "\(set)/icon_\(size)x\(size)@2x.png"))
}
let iconutil = try Process.run(URL(fileURLWithPath: "/usr/bin/iconutil"), arguments: ["-c", "icns", set, "-o", folder + "/icon.icns"])
iconutil.waitUntilExit()
try FileManager.default.removeItem(atPath: set)
