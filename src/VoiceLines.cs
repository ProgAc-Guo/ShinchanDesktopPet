using System.Media;
using System.Reflection;

internal sealed class VoiceLines : IDisposable
{
    private const string ResourcePrefix = "Pet.Voice.";
    private const string FarewellPrefix = "Pet.Farewell.";
    private readonly SoundPlayer player = new();
    private readonly byte[][] clips;
    private readonly byte[][] farewells;
    private readonly ShuffleBag order;
    private MemoryStream? playing;

    public VoiceLines()
    {
        clips = Load(ResourcePrefix);
        farewells = Load(FarewellPrefix);
        order = new ShuffleBag(clips.Length);
    }

    private static byte[][] Load(string prefix)
    {
        var assembly = Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .Select(name =>
            {
                using var resource = assembly.GetManifestResourceStream(name)!;
                using var buffer = new MemoryStream();
                resource.CopyTo(buffer);
                return buffer.ToArray();
            }).ToArray();
    }

    private bool Available => clips.Length > 0;

    public void PlayNext()
    {
        if (Available) TryPlay(clips[order.Next()]);
    }

    public int PlayFarewell()
    {
        if (farewells.Length == 0) return 0;
        var clip = farewells[Program.AnimationRandom.Next(farewells.Length)];
        if (!TryPlay(clip)) return 0;
        int bytesPerSecond = BitConverter.ToInt32(clip, 28);
        return (int)Math.Ceiling((clip.Length - 44) * 1000.0 / bytesPerSecond) + 100;
    }

    private bool TryPlay(byte[] clip)
    {
        try
        {
            Stop();
            playing = new MemoryStream(clip, writable: false);
            player.Stream = playing;
            player.Play();
            return true;
        }
        catch
        {
            Stop();
            return false;
        }
    }

    public void Stop()
    {
        if (playing is null) return;
        try { player.Stop(); } catch { }
        player.Stream = null;
        playing.Dispose();
        playing = null;
    }

    public void Dispose()
    {
        Stop();
        player.Dispose();
    }
}

internal sealed class ShuffleBag(int count)
{
    private int[] order = [];
    private int next;
    private int last = -1;

    public int Next()
    {
        if (next == order.Length)
        {
            order = Enumerable.Range(0, count).ToArray();
            for (int i = order.Length - 1; i > 0; i--)
            {
                int swap = Program.AnimationRandom.Next(i + 1);
                (order[i], order[swap]) = (order[swap], order[i]);
            }
            if (count > 1 && order[0] == last) (order[0], order[1]) = (order[1], order[0]);
            next = 0;
        }
        return last = order[next++];
    }
}
