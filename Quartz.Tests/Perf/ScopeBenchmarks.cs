using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Quartz.Addons;
using Quartz.Features.PlayCount;
using Quartz.Features.Tuf;
using Quartz.Net;
using Quartz.Plugins;
using Quartz.Update;
using UnityEngine;
static class ScopeBenchmarks {
    public static void Report() {
        Console.WriteLine("Scope benchmarks (B/op | ns/op):");
        BenchAngleSignature();
        BenchTufInput();
        BenchTufLevelParse();
        BenchTufPackTreeParse();
        BenchTufChartInfo();
        BenchTufThumbnail();
        BenchTufArchiveAndIndex();
        BenchUpdateStageZip();
        BenchNetAndPlugins();
        BenchColorConverter();
        BenchXmlImporterLookup();
    }
    private static void Print(string label, Action body, int iterations = 256, int warmup = 16) {
        (long bytes, double ns) = Alloc.Measure(body, iterations, warmup);
        Console.WriteLine($"  {label,-42} {bytes,10:N0} B/op | {ns,12:N1} ns/op");
    }
    private static void BenchAngleSignature() {
        StringBuilder sb = new(32768);
        sb.Append("{\"angleData\":[");
        for(int i = 0; i < 4000; i++) {
            if(i > 0) sb.Append(',');
            sb.Append((i * 15) % 360);
            if((i & 3) == 1) sb.Append(".5");
        }
        sb.Append("],\"settings\":{\"song\":\"Bench\",\"artist\":\"Art\",\"author\":\"Auth\",\"bpm\":180},\"actions\":[]}");
        string chart = sb.ToString();
        Print("LevelAngleSignature.Extract (4k tiles)", () => Alloc.Consume(LevelAngleSignature.Extract(chart)), 64, 8);
    }
    private static void BenchTufInput() {
        Print("TufInput.CapDisplay (clean)", () => Alloc.Consume(TufInput.CapDisplay("Sample Level Name", "Unknown")), 4096, 64);
        Print("TufInput.CapDisplay (dirty)", () => Alloc.Consume(TufInput.CapDisplay("  Sample   Level\tName  ", "Unknown")), 4096, 64);
        Print("TufInput.NormalizeQuery (ascii)", () => Alloc.Consume(TufInput.NormalizeQuery("hello world 123")), 4096, 64);
        Print("TufInput.NormalizeColor (upper)", () => Alloc.Consume(TufInput.NormalizeColor("#00BBFF")), 4096, 64);
    }
    private static void BenchTufLevelParse() {
        StringBuilder sb = new(65536);
        sb.Append("{\"hasMore\":true,\"results\":[");
        for(int i = 0; i < 50; i++) {
            if(i > 0) sb.Append(',');
            sb.Append("{\"id\":").Append(1000 + i)
                .Append(",\"song\":\"Track ").Append(i)
                .Append("\",\"artist\":\"Artist ").Append(i)
                .Append("\",\"clears\":").Append(i * 3)
                .Append(",\"likes\":").Append(i * 2)
                .Append(",\"dlLink\":\"https://cdn.tuforums.com/levels/file").Append(i).Append(".zip\"")
                .Append(",\"videoLink\":\"https://youtu.be/dQw4w9WgXcQ\"")
                .Append(",\"suffix\":\"\",\"fileId\":\"f").Append(i).Append("abc\"")
                .Append(",\"updatedAt\":\"2025-05-01T12:00:00Z\"")
                .Append(",\"pguDiffNum\":12.5,\"baseScore\":1000,\"tags\":[\"fast\",\"tech\"]")
                .Append(",\"difficulty\":{\"name\":\"G9\",\"color\":\"#00BBFF\"}")
                .Append(",\"levelCredits\":[{\"role\":\"vfxer\",\"creator\":{\"name\":\"Vfx")
                .Append(i).Append("\"}},{\"role\":\"charter\",\"creator\":{\"name\":\"Chart").Append(i).Append("\"}}]}");
        }
        sb.Append("]}");
        byte[] payload = Encoding.UTF8.GetBytes(sb.ToString());
        Print("TufApiClient.Parse (50 levels)", () => Alloc.Consume(TufApiClient.Parse(payload)), 128, 16);
    }
    private static void BenchTufPackTreeParse() {
        Dictionary<int, (string, string, int)> diffMap = new();
        for(int i = 1; i <= 20; i++) diffMap[i] = ("G" + i, "#00BBFF", i);
        TufDifficultyDictionary diffs = new(diffMap);
        StringBuilder sb = new(131072);
        sb.Append("{\"id\":\"pack01\",\"items\":[");
        int seq = 0;
        for(int f = 0; f < 5; f++) {
            if(f > 0) sb.Append(',');
            sb.Append("{\"id\":").Append(10 + f).Append(",\"type\":\"folder\",\"sortOrder\":").Append(5 - f)
                .Append(",\"name\":\"Folder ").Append(f).Append("\",\"children\":[");
            for(int j = 0; j < 40; j++) {
                if(j > 0) sb.Append(',');
                int id = 2000 + seq++;
                sb.Append("{\"id\":").Append(10000 + seq).Append(",\"type\":\"level\",\"sortOrder\":").Append(40 - j)
                    .Append(",\"levelId\":").Append(id)
                    .Append(",\"referencedLevel\":{\"id\":").Append(id)
                    .Append(",\"song\":\"Song ").Append(id)
                    .Append("\",\"artist\":\"Art ").Append(j)
                    .Append("\",\"diffId\":").Append((j % 20) + 1)
                    .Append(",\"clears\":").Append(j).Append(",\"likes\":").Append(j)
                    .Append(",\"dlLink\":\"https://cdn.tuforums.com/p/").Append(id).Append(".zip\"")
                    .Append(",\"videoLink\":\"https://www.youtube.com/watch?v=abcdefghijk\"")
                    .Append(",\"extraBlob\":\"unused metadata payload string for skipping\"")
                    .Append(",\"levelCredits\":[{\"role\":\"charter\",\"creator\":{\"name\":\"Maker").Append(j).Append("\"}}]}}");
            }
            sb.Append("]}");
        }
        sb.Append("]}");
        byte[] payload = Encoding.UTF8.GetBytes(sb.ToString());
        Print("TufPackApiClient.ParsePackItems (200 lvls)", () => Alloc.Consume(TufPackApiClient.ParsePackItems(payload, diffs)), 64, 8);
        StringBuilder psb = new(32768);
        psb.Append("{\"total\":150,\"packs\":[");
        for(int i = 0; i < 30; i++) {
            if(i > 0) psb.Append(',');
            psb.Append("{\"id\":\"pack_").Append(i).Append("\",\"name\":\"Collection ").Append(i)
                .Append("\",\"levelCount\":20,\"favoritesCount\":").Append(i)
                .Append(",\"iconUrl\":\"https://cdn.tuforums.com/icons/").Append(i).Append("/original\"")
                .Append(",\"packOwner\":{\"nickname\":\"Owner").Append(i).Append("\",\"username\":\"u").Append(i).Append("\"}")
                .Append(",\"packItems\":[{\"referencedLevel\":{\"id\":").Append(100 + i).Append(",\"song\":\"Preview A\"}},{\"referencedLevel\":{\"id\":").Append(200 + i).Append(",\"song\":\"Preview B\"}}]}");
        }
        psb.Append("]}");
        byte[] packListPayload = Encoding.UTF8.GetBytes(psb.ToString());
        Print("TufPackApiClient.ParsePacks (30 packs)", () => Alloc.Consume(TufPackApiClient.ParsePacks(packListPayload)), 128, 16);
    }
    private static void BenchTufChartInfo() {
        string dir = Path.Combine(Path.GetTempPath(), "quartz-bench-chart-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string chartPath = Path.Combine(dir, "main.adofai");
        try {
            StringBuilder sb = new(16384);
            sb.Append("{\"angleData\":[");
            for(int i = 0; i < 1000; i++) {
                if(i > 0) sb.Append(',');
                sb.Append((i * 30) % 360);
            }
            sb.Append("],\"settings\":{\"version\":13,\"artist\":\"Bench Artist\",\"song\":\"Bench Song\",\"author\":\"Bench Author\",\"bpm\":200,\"volume\":100,\"offset\":0,\"pitch\":100,\"hitsound\":\"Kick\",\"bgColor\":\"000000\",\"bgImage\":\"\",\"zoom\":100},\"actions\":[]}");
            File.WriteAllText(chartPath, sb.ToString());
            Print("TufChartInfo.Read", () => Alloc.Consume(TufChartInfo.Read(chartPath)), 256, 16);
        } finally {
            try { Directory.Delete(dir, true); } catch(Exception e) { _ = e; }
        }
    }
    private static void BenchTufThumbnail() {
        Print("TufThumbnail.Resolve (YouTube)", () => Alloc.Consume(TufThumbnail.Resolve("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=12")), 4096, 64);
        Print("TufThumbnail.Resolve (Bilibili)", () => Alloc.Consume(TufThumbnail.Resolve("https://www.bilibili.com/video/BV1xx411c7mD/")), 4096, 64);
    }
    private static void BenchTufArchiveAndIndex() {
        string dir = Path.Combine(Path.GetTempPath(), "quartz-bench-zip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string zipPath = Path.Combine(dir, "level.zip");
        string extractRoot = Path.Combine(dir, "out");
        byte[] content = new byte[4096];
        for(int i = 0; i < content.Length; i++) content[i] = (byte)(i & 0xFF);
        try {
            using(ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create)) {
                ZipArchiveEntry main = archive.CreateEntry("wrapper/main.adofai");
                byte[] chartBytes = Encoding.UTF8.GetBytes("{\"angleData\":[0,90]}");
                using(Stream s = main.Open()) s.Write(chartBytes, 0, chartBytes.Length);
                for(int i = 0; i < 24; i++) {
                    ZipArchiveEntry entry = archive.CreateEntry($"wrapper/assets/img_{i}.bin");
                    using Stream s = entry.Open();
                    s.Write(content, 0, content.Length);
                }
            }
            int run = 0;
            Print("TufArchive.Extract (25 files)", () => {
                string dest = Path.Combine(extractRoot, "r" + (run++));
                Alloc.Consume(TufArchive.Extract(zipPath, dest));
            }, 32, 4);
            string sampleDir = Path.Combine(extractRoot, "r0");
            Print("TufArchive.SelectChart", () => Alloc.Consume(TufArchive.SelectChart(sampleDir)), 256, 16);
            Print("Play click: SelectChart+ListCharts (old)", () => {
                Alloc.Consume(TufArchive.SelectChart(sampleDir));
                Alloc.Consume(TufArchive.ListCharts(sampleDir));
            }, 256, 16);
            Print("Play click: ListCharts (new)", () => Alloc.Consume(TufArchive.ListCharts(sampleDir)), 256, 16);
            Print("TufInstallPaths.IsLevelFolderName", () => Alloc.Consume(TufInstallPaths.IsLevelFolderName("tuf-12345", out _)), 4096, 64);
            Print("TufDiskSpace.Describe", () => Alloc.Consume(TufDiskSpace.Describe(128L * 1024 * 1024)), 4096, 64);
            TufInstallIndex idx = new();
            for(int i = 1; i <= 200; i++) {
                idx.Record(new TufLevel(i, "Song " + i, "Artist " + i, "Creator " + i, "G5", "#00BBFF", i, i, null), sampleDir);
            }
            JToken serialized = idx.Serialize();
            Print("TufInstallIndex.Serialize (200)", () => Alloc.Consume(idx.Serialize()), 128, 16);
            Print("TufInstallIndex.Deserialize (200)", () => {
                TufInstallIndex copy = new();
                copy.Deserialize(serialized);
                Alloc.Consume(copy.Count);
            }, 128, 16);
        } finally {
            try { Directory.Delete(dir, true); } catch(Exception e) { _ = e; }
        }
    }
    private static void BenchUpdateStageZip() {
        string dir = Path.Combine(Path.GetTempPath(), "quartz-bench-upd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string zipPath = Path.Combine(dir, "update.zip");
        string installDir = Path.Combine(dir, "install");
        Directory.CreateDirectory(installDir);
        byte[] content = new byte[2048];
        try {
            using(ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create)) {
                for(int i = 0; i < 20; i++) {
                    ZipArchiveEntry entry = archive.CreateEntry($"Quartz/UserData/Lang/file_{i}.json");
                    using Stream s = entry.Open();
                    s.Write(content, 0, content.Length);
                }
            }
            int run = 0;
            Print("UpdateInstallTransaction.StageZip (20)", () => {
                string stage = Path.Combine(dir, "stage-" + (run++));
                Alloc.Consume(UpdateInstallTransaction.StageZip(zipPath, stage, installDir));
            }, 32, 4);
        } finally {
            try { Directory.Delete(dir, true); } catch(Exception e) { _ = e; }
        }
    }
    private static void BenchNetAndPlugins() {
        IPAddress ip4 = IPAddress.Parse("104.21.44.10");
        IPAddress ip6 = IPAddress.Parse("2606:4700:3030::6815:2c0a");
        Print("NetworkPolicy.IsNonPublic (IPv4)", () => Alloc.Consume(NetworkPolicy.IsNonPublic(ip4)), 4096, 64);
        Print("NetworkPolicy.IsNonPublic (IPv6)", () => Alloc.Consume(NetworkPolicy.IsNonPublic(ip6)), 4096, 64);
        AssemblyName b = typeof(JObject).Assembly.GetName();
        AssemblyName bCopy = new(b.FullName);
        Print("AssemblyIdentity.Same (token match)", () => Alloc.Consume(AssemblyIdentity.Same(b, bCopy)), 4096, 64);
    }
    private static void BenchColorConverter() {
        JsonSerializerSettings settings = new();
        settings.Converters.Add(new UnityColorJsonConverter());
        string json = "{\"r\":0.25,\"g\":0.5,\"b\":0.75,\"a\":1.0}";
        Print("UnityColorJsonConverter.ReadJson", () => Alloc.Consume(JsonConvert.DeserializeObject<Color>(json, settings)), 1024, 32);
    }
    private static void BenchXmlImporterLookup() {
        StringBuilder sb = new(8192);
        sb.Append("<Settings>");
        for(int i = 0; i < 120; i++) sb.Append("<Field").Append(i).Append(">").Append(i).Append("</Field").Append(i).Append('>');
        sb.Append("</Settings>");
        XDocument doc = XDocument.Parse(sb.ToString());
        string[] keys = new string[80];
        for(int i = 0; i < keys.Length; i++) keys[i] = "Field" + (i + 20);
        XElement root = doc.Root!;
        Print("XML Descendants linear scan (80 lookups)", () => {
            int found = 0;
            for(int i = 0; i < keys.Length; i++) {
                string key = keys[i];
                if(root.Descendants().FirstOrDefault(e => e.Name.LocalName == key) != null) found++;
            }
            Alloc.Consume(found);
        }, 256, 16);
    }
}