using System.Drawing.Imaging;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

internal sealed class FrameBank : IDisposable
{
    private const int DecodedBudget = 3 * 1024 * 1024;
    private readonly Stream resource;
    private readonly ZipArchive archive;
    private readonly Dictionary<string, Bitmap> frames = [];
    private readonly Queue<string> loaded = [];
    private readonly Dictionary<string, KeyLocation> keys;
    private int decodedBytes;

    public FrameBank()
    {
        resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pet.Frames")!;
        archive = new ZipArchive(resource, ZipArchiveMode.Read);
        using var keyStream = archive.GetEntry("keys.json")!.Open();
        var reader = new DataContractJsonSerializer(typeof(Dictionary<string, KeyLocation>),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
        keys = (Dictionary<string, KeyLocation>)reader.ReadObject(keyStream);
    }

    public (string Code, KeyLocation? Key) FindKey(string code)
    {
        if (code.StartsWith("Numpad", StringComparison.Ordinal))
        {
            var suffix = code.Substring(6);
            code = suffix switch
            {
                "Enter" => "Enter", "Add" or "Equal" => "Equal", "Subtract" => "Minus",
                "Multiply" => "Digit8", "Decimal" => "Period", "Divide" => "Slash",
                { Length: 1 } => "Digit" + suffix, _ => code
            };
        }
        if (code == "ControlRight") code = "ControlLeft";
        if (code == "MetaRight") code = "MetaLeft";
        return (code, keys.TryGetValue(code, out var key) ? key : null);
    }

    public (string Code, KeyLocation? Key) KeyAt(PointF point)
    {
        foreach (var pair in keys)
        {
            var key = pair.Value;
            int[][] p = key.Polygon;
            if (point.Y < p[0][1] || point.Y > p[2][1]) continue;
            float row = (point.Y - p[0][1]) / (p[2][1] - p[0][1]);
            if (point.X >= p[0][0] + (p[3][0] - p[0][0]) * row &&
                point.X <= p[1][0] + (p[2][0] - p[1][0]) * row)
                return (pair.Key, key);
        }
        return ("", null);
    }

    public Bitmap Get(string path)
    {
        if (frames.TryGetValue(path, out var frame)) return frame;
        using var stream = archive.GetEntry(path + ".png")!.Open();
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        bytes.Position = 0;
        using var image = new Bitmap(bytes);
        int decoded = image.Width * image.Height * 4;
        while (loaded.Count > 0 && decodedBytes + decoded > DecodedBudget)
        {
            var oldest = loaded.Dequeue();
            var discarded = frames[oldest];
            decodedBytes -= discarded.Width * discarded.Height * 4;
            discarded.Dispose();
            frames.Remove(oldest);
        }
        frame = image.Clone(new Rectangle(0, 0, image.Width, image.Height), PixelFormat.Format32bppPArgb);
        frames[path] = frame;
        loaded.Enqueue(path);
        decodedBytes += decoded;
        return frame;
    }

    public void Dispose()
    {
        foreach (var bitmap in frames.Values) bitmap.Dispose();
        archive.Dispose();
        resource.Dispose();
    }

    [DataContract]
    public sealed class KeyLocation
    {
        [DataMember] public int X { get; private set; }
        [DataMember] public int Y { get; private set; }
        [DataMember] public string Label { get; private set; } = "";
        [DataMember] public int[][] Polygon { get; private set; } = [];
        [DataMember] public int PatchX { get; private set; }
        [DataMember] public int PatchY { get; private set; }
    }
}
