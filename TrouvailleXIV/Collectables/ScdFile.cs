using System;
using System.Buffers.Binary;

namespace TrouvailleXIV.Collectables;

/// <summary>
/// Reads how long the sound of an SCD file lasts: the format the game keeps its music in. Only
/// the header and the end of the sound are read: nothing is decoded.
///
/// The layout of the file and the key the Ogg streams are scrambled with are those vgmstream
/// documents (https://github.com/vgmstream/vgmstream, src/meta/sqex_scd.c, ISC licence).
/// </summary>
internal static class ScdFile
{
    // The codecs of the music of the game: Ogg Vorbis, and HCA for the latest tracks.
    private const int OggCodec = 0x06;
    private const int HcaCodec = 0x1A;

    /// <summary>An Ogg stream scrambled as a whole, with <see cref="OggKey"/>: every track since Heavensward.</summary>
    private const int OggScrambled = 3;

    /// <summary>The name of the chunk that may come before the data of the sound: "MARK".</summary>
    private const int MarkChunk = 0x4B52414D;

    /// <summary>How far from the end of an Ogg stream its last page starts, at most: a page is 65,307 bytes at most.</summary>
    private const int OggTail = 70000;

    /// <summary>How many samples a frame of HCA holds.</summary>
    private const int HcaFrame = 1024;

    /// <summary>How long the sound of the file lasts, in seconds. 0 when the file is not one this reads.</summary>
    public static double Seconds(byte[] file)
    {
        try
        {
            return Read(file);
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException)
        {
            // A header that points outside the file: not a file this reads.
            return 0;
        }
    }

    private static double Read(byte[] file)
    {
        int Int16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at));
        int Int32(int at) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));

        // The header names a table of sounds: the music files hold one, the first.
        var tables = Int16(0x0E);
        var sound = Int32(Int32(tables + 0x0C));
        var size = Int32(sound);
        var rate = Int32(sound + 0x08);
        var codec = Int32(sound + 0x0C);
        var marks = Int32(sound + 0x1C);
        if (rate <= 0 || size <= 0)
            return 0;

        // What the codec needs to know comes after the header of the sound, past the marks when there are some.
        var extra = sound + 0x20;
        if (marks > 0 && Int32(extra) == MarkChunk)
            extra += Int32(extra + 0x04);

        var samples = codec switch
        {
            OggCodec => OggSamples(file, extra, size),
            HcaCodec => HcaSamples(file, extra),
            _ => 0,
        };
        return samples <= 0 ? 0 : (double)samples / rate;
    }

    /// <summary>
    /// The samples of an Ogg stream: the position its last page ends at. The stream is not decoded:
    /// only its end is unscrambled, then searched backwards for the start of a page.
    /// </summary>
    private static long OggSamples(byte[] file, int extra, int size)
    {
        var version = file[extra];
        if (version == 0)
            return 0;

        // A seek table, then the Vorbis header, then the pages.
        var start = extra + 0x20 + BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(extra + 0x10));
        var end = Math.Min(file.Length, start + BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(extra + 0x14)) + size);
        var from = Math.Max(start, end - OggTail);
        var tail = file.AsSpan(from, end - from).ToArray();
        if (version == OggScrambled)
        {
            // Each byte is XORed with a byte of the key, picked by its place in the stream and the size of the sound.
            var (xor, first) = (size & 0x7F, (size & 0x3F) + (from - start));
            for (var i = 0; i < tail.Length; i++)
                tail[i] ^= (byte)(OggKey[(first + i) & 0xFF] ^ xor);
        }

        // A page starts with "OggS"; the position it ends at is 6 bytes further.
        for (var at = tail.Length - 14; at >= 0; at--)
        {
            if (tail[at] == 'O' && tail[at + 1] == 'g' && tail[at + 2] == 'g' && tail[at + 3] == 'S')
                return BinaryPrimitives.ReadInt64LittleEndian(tail.AsSpan(at + 6));
        }

        return 0;
    }

    /// <summary>The samples of an HCA stream, by its header, which is not scrambled: its frames, less the silence the encoder adds.</summary>
    private static long HcaSamples(byte[] file, int extra)
    {
        // The header starts with "HCA" then a "fmt" chunk, both with the high bit of each letter set or not.
        var header = extra + file[extra + 0x01];
        if ((file[header] & 0x7F) != 'H' || (file[header + 8] & 0x7F) != 'f')
            return 0;

        long frames = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(header + 16));
        var delay = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(header + 20));
        var padding = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(header + 22));
        return (frames * HcaFrame) - delay - padding;
    }

    /// <summary>The key the game scrambles its Ogg streams with, as vgmstream gives it.</summary>
    private static ReadOnlySpan<byte> OggKey =>
    [
        0x3A, 0x32, 0x32, 0x32, 0x03, 0x7E, 0x12, 0xF7, 0xB2, 0xE2, 0xA2, 0x67, 0x32, 0x32, 0x22, 0x32,
        0x32, 0x52, 0x16, 0x1B, 0x3C, 0xA1, 0x54, 0x7B, 0x1B, 0x97, 0xA6, 0x93, 0x1A, 0x4B, 0xAA, 0xA6,
        0x7A, 0x7B, 0x1B, 0x97, 0xA6, 0xF7, 0x02, 0xBB, 0xAA, 0xA6, 0xBB, 0xF7, 0x2A, 0x51, 0xBE, 0x03,
        0xF4, 0x2A, 0x51, 0xBE, 0x03, 0xF4, 0x2A, 0x51, 0xBE, 0x12, 0x06, 0x56, 0x27, 0x32, 0x32, 0x36,
        0x32, 0xB2, 0x1A, 0x3B, 0xBC, 0x91, 0xD4, 0x7B, 0x58, 0xFC, 0x0B, 0x55, 0x2A, 0x15, 0xBC, 0x40,
        0x92, 0x0B, 0x5B, 0x7C, 0x0A, 0x95, 0x12, 0x35, 0xB8, 0x63, 0xD2, 0x0B, 0x3B, 0xF0, 0xC7, 0x14,
        0x51, 0x5C, 0x94, 0x86, 0x94, 0x59, 0x5C, 0xFC, 0x1B, 0x17, 0x3A, 0x3F, 0x6B, 0x37, 0x32, 0x32,
        0x30, 0x32, 0x72, 0x7A, 0x13, 0xB7, 0x26, 0x60, 0x7A, 0x13, 0xB7, 0x26, 0x50, 0xBA, 0x13, 0xB4,
        0x2A, 0x50, 0xBA, 0x13, 0xB5, 0x2E, 0x40, 0xFA, 0x13, 0x95, 0xAE, 0x40, 0x38, 0x18, 0x9A, 0x92,
        0xB0, 0x38, 0x00, 0xFA, 0x12, 0xB1, 0x7E, 0x00, 0xDB, 0x96, 0xA1, 0x7C, 0x08, 0xDB, 0x9A, 0x91,
        0xBC, 0x08, 0xD8, 0x1A, 0x86, 0xE2, 0x70, 0x39, 0x1F, 0x86, 0xE0, 0x78, 0x7E, 0x03, 0xE7, 0x64,
        0x51, 0x9C, 0x8F, 0x34, 0x6F, 0x4E, 0x41, 0xFC, 0x0B, 0xD5, 0xAE, 0x41, 0xFC, 0x0B, 0xD5, 0xAE,
        0x41, 0xFC, 0x3B, 0x70, 0x71, 0x64, 0x33, 0x32, 0x12, 0x32, 0x32, 0x36, 0x70, 0x34, 0x2B, 0x56,
        0x22, 0x70, 0x3A, 0x13, 0xB7, 0x26, 0x60, 0xBA, 0x1B, 0x94, 0xAA, 0x40, 0x38, 0x00, 0xFA, 0xB2,
        0xE2, 0xA2, 0x67, 0x32, 0x32, 0x12, 0x32, 0xB2, 0x32, 0x32, 0x32, 0x32, 0x75, 0xA3, 0x26, 0x7B,
        0x83, 0x26, 0xF9, 0x83, 0x2E, 0xFF, 0xE3, 0x16, 0x7D, 0xC0, 0x1E, 0x63, 0x21, 0x07, 0xE3, 0x01,
    ];
}
