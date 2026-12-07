using System;
using System.IO;
using System.Runtime.InteropServices;

namespace PresenciaBiometricAgent.utils
{
    public static class BitmapFormat
    {
        private const ushort BmpSignature = 0x4D42; // "BM"
        private const int BmpFileHeaderSize = 14;
        private const ushort BitsPerPixel = 8;
        private const int PaletteEntries = 256;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BITMAPFILEHEADER
        {
            public ushort bfType;
            public int bfSize;
            public ushort bfReserved1;
            public ushort bfReserved2;
            public int bfOffBits;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct MASK
        {
            public byte redmask;
            public byte greenmask;
            public byte bluemask;
            public byte rgbReserved;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        /// <summary>
        /// Invierte verticalmente el buffer crudo de la huella para alinearlo con el formato BMP.
        /// </summary>
        public static byte[] RotatePic(byte[] rawBuffer, int width, int height)
        {
            ValidateImageDimensions(rawBuffer, width, height);

            int totalPixels = checked(width * height);
            byte[] rotated = new byte[totalPixels];

            for (int row = 0; row < height; row++)
            {
                int srcRowStart = (height - 1 - row) * width;
                int dstRowStart = row * width;
                Buffer.BlockCopy(rawBuffer, srcRowStart, rotated, dstRowStart, width);
            }

            return rotated;
        }

        /// <summary>
        /// Serializa una estructura no administrada a un arreglo de bytes.
        /// </summary>
        public static byte[] StructToBytes<T>(T structure, int? expectedSize = null) where T : struct
        {
            try
            {
                int structSize = Marshal.SizeOf<T>();
                byte[] buffer = new byte[structSize];

                nint ptr = Marshal.AllocHGlobal(structSize);
                try
                {
                    Marshal.StructureToPtr(structure, ptr, fDeleteOld: false);
                    Marshal.Copy(ptr, buffer, 0, structSize);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }

                if (expectedSize.HasValue && expectedSize.Value != structSize)
                {
                    if (expectedSize.Value < 0 || expectedSize.Value > structSize)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(expectedSize),
                            $"Tamaño inválido ({expectedSize.Value}) para {typeof(T).Name} ({structSize} bytes).");
                    }

                    byte[] resized = new byte[expectedSize.Value];
                    Buffer.BlockCopy(buffer, 0, resized, 0, expectedSize.Value);
                    return resized;
                }

                return buffer;
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new InvalidOperationException($"Error al serializar la estructura {typeof(T).Name}.", ex);
            }
        }

        /// <summary>
        /// Genera un mapa de bits de 8 bits en escala de grises dentro del MemoryStream indicado.
        /// </summary>
        public static void GetBitmap(byte[] buffer, int nWidth, int nHeight, ref MemoryStream ms)
        {
            if (ms is null)
            {
                throw new ArgumentNullException(nameof(ms), "El MemoryStream de destino no puede ser nulo.");
            }

            byte[] bmpBytes = BuildBmpBytes(buffer, nWidth, nHeight);
            ms.Write(bmpBytes, 0, bmpBytes.Length);
            ms.Flush();
        }

        /// <summary>
        /// Guarda el buffer de la huella como un archivo BMP en disco.
        /// </summary>
        public static void WriteBitmap(byte[] buffer, int nWidth, int nHeight, string filePath = "finger.bmp")
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("La ruta del archivo BMP no puede estar vacía.", nameof(filePath));
            }

            try
            {
                byte[] bmpBytes = BuildBmpBytes(buffer, nWidth, nHeight);
                string? directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllBytes(filePath, bmpBytes);
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new IOException($"No se pudo escribir el archivo BMP en '{filePath}'.", ex);
            }
        }

        private static byte[] BuildBmpBytes(byte[] buffer, int width, int height)
        {
            byte[] rotatedPixels = RotatePic(buffer, width, height);

            int alignedRowStride = (width + 3) / 4 * 4;
            int paddingBytesCount = alignedRowStride - width;
            int pixelDataSize = checked(alignedRowStride * height);

            var infoHeader = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = height,
                biPlanes = 1,
                biBitCount = BitsPerPixel,
                biCompression = 0, // BI_RGB
                biSizeImage = pixelDataSize,
                biXPelsPerMeter = 0,
                biYPelsPerMeter = 0,
                biClrUsed = PaletteEntries,
                biClrImportant = PaletteEntries
            };

            int paletteSize = checked(PaletteEntries * Marshal.SizeOf<MASK>());
            int dataOffset = checked(BmpFileHeaderSize + infoHeader.biSize + paletteSize);
            int totalFileSize = checked(dataOffset + pixelDataSize);

            var fileHeader = new BITMAPFILEHEADER
            {
                bfType = BmpSignature,
                bfSize = totalFileSize,
                bfReserved1 = 0,
                bfReserved2 = 0,
                bfOffBits = dataOffset
            };

            using var stream = new MemoryStream(totalFileSize);
            using var writer = new BinaryWriter(stream);

            writer.Write(StructToBytes(fileHeader));
            writer.Write(StructToBytes(infoHeader));

            for (int i = 0; i < PaletteEntries; i++)
            {
                byte level = (byte)i;
                var entry = new MASK
                {
                    redmask = level,
                    greenmask = level,
                    bluemask = level,
                    rgbReserved = 0
                };
                writer.Write(StructToBytes(entry));
            }

            byte[] padding = paddingBytesCount > 0 ? new byte[paddingBytesCount] : Array.Empty<byte>();

            for (int row = 0; row < height; row++)
            {
                writer.Write(rotatedPixels, row * width, width);
                if (paddingBytesCount > 0)
                {
                    writer.Write(padding, 0, paddingBytesCount);
                }
            }

            writer.Flush();
            return stream.ToArray();
        }

        private static void ValidateImageDimensions(byte[] buffer, int width, int height)
        {
            if (buffer is null || buffer.Length == 0)
            {
                throw new ArgumentException("El buffer de imagen está vacío o es nulo.", nameof(buffer));
            }

            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    $"Las dimensiones ({width}x{height}) deben ser mayores que cero.");
            }

            long requiredBytes = (long)width * height;
            if (buffer.LongLength < requiredBytes)
            {
                throw new ArgumentException(
                    $"El buffer tiene {buffer.LongLength} bytes, pero se requieren al menos {requiredBytes} para {width}x{height}.",
                    nameof(buffer));
            }
        }
    }
}