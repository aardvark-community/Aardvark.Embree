using Aardvark.Base;
using Aardvark.Embree;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

Aardvark.Base.Aardvark.Init();
using var device = new Device(1);
if (device.Version != new Version(4, 5, 0)) throw new Exception($"Wrong native version: {device.Version}");
using var geometry = new TriangleGeometry(device,
    new[] { V3f.Zero, V3f.XAxis, V3f.YAxis }, new[] { 0, 1, 2 }, RTCBuildQuality.High);
using var scene = new Scene(device, RTCBuildQuality.High, false);
scene.AttachGeometry(geometry);
scene.Commit();
var hit = new RayHit();
if (!scene.Intersect(new V3f(.25f, .25f, 1), -V3f.ZAxis, ref hit) || Math.Abs(hit.T - 1) > 1e-5)
    throw new Exception("Packaged intersection failed.");
if (!scene.Occluded(new V3f(.25f, .25f, 1), -V3f.ZAxis)) throw new Exception("Packaged occlusion failed.");
using var manifest = JsonDocument.Parse(File.ReadAllText("native-hashes.json"));
var hashes = manifest.RootElement.EnumerateArray().ToDictionary(
    e => e.GetProperty("path").GetString()!, e => e.GetProperty("sha256").GetString()!, StringComparer.Ordinal);
using var stream = typeof(Device).Assembly.GetManifestResourceStream("native.zip")!;
using var native = new ZipArchive(stream);
var files = native.Entries.Where(e => e.Length != 0).ToArray();
if (files.Length != 21 || files.Length != hashes.Count) throw new Exception("Native archive file count differs.");
foreach (var entry in files)
{
    using var data = entry.Open();
    if (!hashes.Remove(entry.FullName, out var expected) ||
        !Convert.ToHexString(SHA256.HashData(data)).Equals(expected, StringComparison.OrdinalIgnoreCase))
        throw new Exception($"Native file differs: {entry.FullName}");
}
if (hashes.Count != 0) throw new Exception("Native archive files are missing.");
device.CheckError("package consumer");
Console.WriteLine($"PACKAGE PASSED: Embree {device.Version}, intersection/occlusion, 21 native SHA-256 matches.");
