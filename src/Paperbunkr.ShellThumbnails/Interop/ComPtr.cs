using System.Runtime.InteropServices;

namespace Paperbunkr.ShellThumbnails.Interop;

internal unsafe struct ComPtr : IDisposable
{
    public nint Pointer;

    public ComPtr(nint pointer)
    {
        Pointer = pointer;
    }

    public readonly bool IsNull => Pointer == 0;

    public readonly void* Slot(int slot) => (*(void***)Pointer)[slot];

    public void Dispose()
    {
        if (Pointer != 0)
        {
            ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(2))(Pointer);
            Pointer = 0;
        }
    }

    public static void Check(int hr)
    {
        if (hr < 0)
        {
            Marshal.ThrowExceptionForHR(hr);
        }
    }
}
