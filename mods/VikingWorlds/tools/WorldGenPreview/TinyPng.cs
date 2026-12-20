using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace WorldGenPreview
{
    /// <summary>
    /// Minimal zero-dependency 24-bit RGB PNG encoder using System.IO.Compression.ZLibStream.
    /// </summary>
    internal static class TinyPng
    {
        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly uint[] CrcTable = BuildCrcTable();

        public static void WriteRgb24(string path, int width, int height, byte[] rgb)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            fs.Write(PngSignature, 0, PngSignature.Length);

            // IHDR
            Span<byte> ihdr = stackalloc byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr.Slice(0, 4), width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.Slice(4, 4), height);
            ihdr[8] = 8; // bit depth
            ihdr[9] = 2; // color type: RGB
            ihdr[10] = 0; // compression
            ihdr[11] = 0; // filter
            ihdr[12] = 0; // interlace
            WriteChunk(fs, "IHDR"u8, ihdr);

            // IDAT (zlib compressed scanlines with filter byte 0 per row)
            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                int stride = width * 3;
                byte[] scanline = new byte[stride + 1];
                scanline[0] = 0; // filter type None
                for (int y = 0; y < height; y++)
                {
                    Buffer.BlockCopy(rgb, y * stride, scanline, 1, stride);
                    zlib.Write(scanline, 0, scanline.Length);
                }
            }
            WriteChunk(fs, "IDAT"u8, compressed.ToArray());

            // IEND
            WriteChunk(fs, "IEND"u8, ReadOnlySpan<byte>.Empty);
        }

        private static void WriteChunk(Stream s, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            Span<byte> lenBuf = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
            s.Write(lenBuf);
            s.Write(type);
            if (!data.IsEmpty)
            {
                s.Write(data);
            }

            uint crc = 0xFFFFFFFFu;
            crc = UpdateCrc(crc, type);
            crc = UpdateCrc(crc, data);
            crc ^= 0xFFFFFFFFu;

            Span<byte> crcBuf = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
            s.Write(crcBuf);
        }

        private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            }
            return crc;
        }

        private static uint[] BuildCrcTable()
        {
            uint[] table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                }
                table[n] = c;
            }
            return table;
        }
    }
}
