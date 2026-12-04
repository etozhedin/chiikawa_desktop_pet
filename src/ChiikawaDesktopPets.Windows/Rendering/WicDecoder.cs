using System.Runtime.InteropServices;
using ChiikawaDesktopPets.Windows.Native;

namespace ChiikawaDesktopPets.Windows.Rendering;

internal sealed record PixelImage(int Width, int Height, byte[] Pixels);

// The small, explicitly indexed WIC ABI surface avoids any third-party interop/runtime dependency.
// All native references are released in reverse order, including on malformed input.
internal static unsafe class WicDecoder
{
    private static nint Method(nint obj, int slot) => (*(nint**)obj)[slot];
    private static void Release(nint obj) { if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Method(obj, 2))(obj); }
    private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);
    public static PixelImage Decode(byte[] png)
    {
        nint factory = 0, stream = 0, decoder = 0, frame = 0, converter = 0;
        try
        {
            var clsid = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
            var iid = new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
            Check(Win32.CoCreateInstance(ref clsid, 0, 1, ref iid, out factory));
            stream = Win32.SHCreateMemStream(png, (uint)png.Length);
            if (stream == 0) throw new OutOfMemoryException("Could not create WIC stream.");
            Check(((delegate* unmanaged[Stdcall]<nint, nint, nint, uint, nint*, int>)Method(factory, 4))(factory, stream, 0, 1, &decoder));
            Check(((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(decoder, 13))(decoder, 0, &frame));
            uint width = 0, height = 0;
            Check(((delegate* unmanaged[Stdcall]<nint, uint*, uint*, int>)Method(frame, 3))(frame, &width, &height));
            if (width == 0 || height == 0 || width > 4096 || height > 4096 || (long)width * height > 8_388_608)
                throw new InvalidDataException("Sprite sheet must be at most 4096px per side and 8 megapixels.");
            Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(factory, 10))(factory, &converter));
            var format = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910"); // 32bppPBGRA
            Check(((delegate* unmanaged[Stdcall]<nint, nint, Guid*, uint, nint, double, uint, int>)Method(converter, 8))(converter, frame, &format, 0, 0, 0, 0));
            var pixels = new byte[checked((int)(width * height * 4))];
            fixed (byte* buffer = pixels)
                Check(((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, byte*, int>)Method(converter, 7))(converter, 0, width * 4, (uint)pixels.Length, buffer));
            return new((int)width, (int)height, pixels);
        }
        finally { Release(converter); Release(frame); Release(decoder); Release(stream); Release(factory); }
    }
}
