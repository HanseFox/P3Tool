using System.IO;
using System.Runtime.InteropServices;

namespace WallBuildingReminder;

/// <summary>
/// Signalton der Mauerbau-Erinnerung. Er läuft über P3Tool selbst und nicht wie Console.Beep über die
/// Systemsounds, die viele im Lautstärkemixer von Windows stumm schalten.
/// </summary>
public static class ReminderTone
{
    private const int SampleRate = 44_100;
    private const uint NoDefaultSound = 0x2, FromMemory = 0x4;
    private static readonly (double Frequency, double Seconds)[] Notes = { (880, 0.25), (1175, 0.45) };

    /// <summary>Spielt den Ton und wartet auf sein Ende.</summary>
    public static void Play()
    {
        if (OperatingSystem.IsWindows())
            PlaySound(CreateWave(), IntPtr.Zero, FromMemory | NoDefaultSound);
    }

    [DllImport("winmm.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(byte[] sound, IntPtr module, uint flags);

    private static byte[] CreateWave()
    {
        var samples = new List<short>();
        foreach ((double frequency, double seconds) in Notes)
        {
            int count = (int)(SampleRate * seconds);
            for (int index = 0; index < count; index++)
            {
                double fadeIn = Math.Min(1, index / 400.0), fadeOut = 1 - (double)index / count;
                samples.Add((short)(16_000 * fadeIn * fadeOut * Math.Sin(2 * Math.PI * frequency * index / SampleRate)));
            }
        }

        int bytes = samples.Count * sizeof(short);
        var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // unkomprimiert
        writer.Write((short)1); // ein Kanal
        writer.Write(SampleRate);
        writer.Write(SampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        foreach (short sample in samples)
            writer.Write(sample);
        return stream.ToArray();
    }
}
