using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

internal static class Delta
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        internal IntPtr Data;
        internal UIntPtr Size;
        internal int Editable;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Output
    {
        internal IntPtr Data;
        internal UIntPtr Size;
    }

    [DllImport("msdelta.dll", SetLastError = true)]
    private static extern bool CreateDeltaB(long type, long setFlags, long resetFlags,
        Input source, Input target, Input sourceOptions, Input targetOptions, Input globalOptions,
        IntPtr targetTime, uint hashAlgorithm, out Output delta);

    [DllImport("msdelta.dll", SetLastError = true)]
    private static extern bool ApplyDeltaB(long flags, Input source, Input delta, out Output target);

    [DllImport("msdelta.dll")]
    private static extern bool DeltaFree(IntPtr output);

    internal static byte[] Create(byte[] source, byte[] target)
    {
        return Convert(source, target, true);
    }

    internal static byte[] Apply(byte[] source, byte[] patch)
    {
        return Convert(source, patch, false);
    }

    private static byte[] Convert(byte[] source, byte[] other, bool create)
    {
        GCHandle sourceHandle = GCHandle.Alloc(source, GCHandleType.Pinned);
        GCHandle otherHandle = default(GCHandle);
        Output output = default(Output);
        try
        {
            otherHandle = GCHandle.Alloc(other, GCHandleType.Pinned);
            Input first = new Input { Data = sourceHandle.AddrOfPinnedObject(), Size = (UIntPtr)source.Length };
            Input second = new Input { Data = otherHandle.AddrOfPinnedObject(), Size = (UIntPtr)other.Length };
            Input empty = default(Input);
            bool success = create
                ? CreateDeltaB(1, 0, 0, first, second, empty, empty, empty, IntPtr.Zero, 32, out output)
                : ApplyDeltaB(0, first, second, out output);
            if (!success)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            byte[] data = new byte[checked((int)output.Size.ToUInt64())];
            Marshal.Copy(output.Data, data, 0, data.Length);
            return data;
        }
        finally
        {
            if (output.Data != IntPtr.Zero) DeltaFree(output.Data);
            if (otherHandle.IsAllocated) otherHandle.Free();
            sourceHandle.Free();
        }
    }
}
