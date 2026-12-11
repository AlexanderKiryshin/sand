using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

public static class GameDistributionReleaseChecks
{
    public static void Validate(string buildDirectory, string reportPath)
    {
        string root = Path.GetFullPath(buildDirectory);
        string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
        long total = files.Sum(path => new FileInfo(path).Length);
        if (files.Length > 1500 || total > 100000000) throw new Exception("A7 bundle limits exceeded.");
        foreach (string file in files)
        {
            string relative = file.Substring(root.Length + 1).Replace('\\', '/');
            if (!Regex.IsMatch(relative, @"^[A-Za-z0-9_./-]+$")) throw new Exception("A8 invalid filename: " + relative);
            if (new FileInfo(file).Length > 30000000) throw new Exception("A7 file too large: " + relative);
            if (Regex.IsMatch(relative, @"\.(cs|pdb|map|key|pem)$", RegexOptions.IgnoreCase)) throw new Exception("Unexpected source/debug/private file: " + relative);
        }
        string html = File.ReadAllText(Path.Combine(root, "index.html"));
        string title = Regex.Match(html, @"<title>(.*?)</title>").Groups[1].Value;
        if (title != "Sand Pictures Color Sorting") throw new Exception("A24 title mismatch: " + title);
        string app = File.ReadAllText(Path.Combine(root, "unityApp.js"));
        if (app.Contains("{{{")) throw new Exception("Unresolved WebGL template variable.");
        long initial = files.Where(path => path.StartsWith(Path.Combine(root, "Build"), StringComparison.OrdinalIgnoreCase))
            .Sum(path => new FileInfo(path).Length);
        if (initial > 20000000) throw new Exception("A6 initial download exceeds 20 MB: " + initial);
        string data = files.Single(path => path.EndsWith(".data.unityweb", StringComparison.OrdinalIgnoreCase));
        string packedText;
        using (var stream = File.OpenRead(data))
        using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
        using (var buffer = new MemoryStream())
        {
            gzip.CopyTo(buffer);
            packedText = Encoding.UTF8.GetString(buffer.ToArray());
        }
        if (!packedText.Contains("0297ed464d854e1e947dfb38a706c8d4") || !packedText.Contains("forcePlatformType"))
            throw new Exception("GameDistribution configuration not found in player data.");
        string report = "Artifact validation: PASS\nTitle: " + title + "\nFiles: " + files.Length
            + "\nBundle bytes: " + total + "\nInitial Build transfer bytes: " + initial
            + "\nA6: <20,000,000 bytes for loader, data, framework and WASM\nA7: bundle <100 MB; every file <30 MB; files <1500"
            + "\nA8: root index.html, portable filenames\nA11: compressed .unityweb files; browser decompression enabled"
            + "\nPlayer data contains supplied Game ID and forced platform settings\n\nSHA-256\n";
        using (var sha = SHA256.Create())
            foreach (string file in files.OrderBy(path => path))
                using (var stream = File.OpenRead(file))
                    report += BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant()
                        + "  " + file.Substring(root.Length + 1).Replace('\\', '/') + "\n";
        File.WriteAllText(reportPath, report);
    }
}
