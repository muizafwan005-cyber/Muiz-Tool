using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RFTool.PacketEditor;

/// <summary>LoadLibraryW di proses 32-bit, bisa dipanggil dari Muiz Tool 64-bit.</summary>
internal static class RemoteLoader
{
    private const uint PROCESS_ACCESS = 0x0002 | 0x0008 | 0x0010 | 0x0020 | 0x0400;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsWow64Process(IntPtr process, out bool wow64);
    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EnumProcessModulesEx(IntPtr process, IntPtr[] modules, int size, out int needed, int filter);
    [DllImport("psapi.dll", CharSet = CharSet.Unicode)]
    private static extern int GetModuleBaseName(IntPtr process, IntPtr module, StringBuilder name, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, out IntPtr read);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAllocEx(IntPtr process, IntPtr address, IntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll")]
    private static extern bool VirtualFreeEx(IntPtr process, IntPtr address, IntPtr size, uint type);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, out IntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateRemoteThread(IntPtr process, IntPtr attributes, IntPtr stack, IntPtr start, IntPtr parameter, uint flags, IntPtr id);
    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32.dll")]
    private static extern bool GetExitCodeThread(IntPtr thread, out uint code);

    public static void LoadInto32BitProcess(int pid, string dllPath)
    {
        IntPtr process = OpenProcess(PROCESS_ACCESS, false, pid);
        if (process == IntPtr.Zero)
            throw Fail("Gagal membuka proses (coba Run as administrator)");

        IntPtr path = IntPtr.Zero;
        try
        {
            if (!IsWow64Process(process, out bool wow64) || !wow64)
                throw new InvalidOperationException("Packet Editor hanya untuk proses 32-bit.");

            if (FindModule(process, "WSPE.dat") != IntPtr.Zero)
                throw new InvalidOperationException("WSPE.dat masih termuat. Restart game dulu.");

            IntPtr kernel = FindModule(process, "kernel32.dll");
            if (kernel == IntPtr.Zero)
                throw new InvalidOperationException("kernel32 milik proses tidak ditemukan.");

            IntPtr loadLibrary = FindExport(process, kernel, "LoadLibraryW");

            byte[] bytes = Encoding.Unicode.GetBytes(dllPath + "\0");
            path = VirtualAllocEx(process, IntPtr.Zero, (IntPtr)bytes.Length, 0x3000, 0x04);
            if (path == IntPtr.Zero ||
                !WriteProcessMemory(process, path, bytes, (IntPtr)bytes.Length, out _))
                throw Fail("Gagal menulis ke memori proses");

            IntPtr thread = CreateRemoteThread(process, IntPtr.Zero, IntPtr.Zero,
                loadLibrary, path, 0, IntPtr.Zero);
            if (thread == IntPtr.Zero)
                throw Fail("Gagal membuat remote thread");

            try
            {
                if (WaitForSingleObject(thread, 10000) != 0)
                {
                    path = IntPtr.Zero; // Masih dipakai thread.
                    throw new TimeoutException("Pemuatan WSPE.dat tidak selesai.");
                }

                if (!GetExitCodeThread(thread, out uint module) || module == 0)
                    throw new InvalidOperationException("Game menolak memuat WSPE.dat.");
            }
            finally
            {
                CloseHandle(thread);
            }
        }
        finally
        {
            if (path != IntPtr.Zero)
                VirtualFreeEx(process, path, IntPtr.Zero, 0x8000);
            CloseHandle(process);
        }
    }

    private static Win32Exception Fail(string message)
    {
        int code = Marshal.GetLastWin32Error();
        return new Win32Exception(code, $"{message} (error {code}).");
    }

    private static IntPtr FindModule(IntPtr process, string name)
    {
        var modules = new IntPtr[1024];
        // 1 = LIST_MODULES_32BIT
        if (!EnumProcessModulesEx(process, modules, modules.Length * IntPtr.Size, out int needed, 1))
            throw Fail("Gagal membaca daftar module");

        for (int i = 0; i < Math.Min(needed / IntPtr.Size, modules.Length); i++)
        {
            var text = new StringBuilder(260);
            GetModuleBaseName(process, modules[i], text, text.Capacity);
            if (string.Equals(text.ToString(), name, StringComparison.OrdinalIgnoreCase))
                return modules[i];
        }
        return IntPtr.Zero;
    }

    // Membaca tabel export PE32 langsung dari memori proses target.
    private static IntPtr FindExport(IntPtr process, IntPtr module, string name)
    {
        byte[] Bytes(long rva, int count)
        {
            var buffer = new byte[count];
            if (!ReadProcessMemory(process, (IntPtr)(module.ToInt64() + rva), buffer, (IntPtr)count, out _))
                throw Fail("Gagal membaca kernel32");
            return buffer;
        }
        uint U32(long rva) => BitConverter.ToUInt32(Bytes(rva, 4));

        uint pe = U32(0x3C);
        uint exports = U32(pe + 0x78);
        uint count = U32(exports + 0x18);
        uint functions = U32(exports + 0x1C);
        uint names = U32(exports + 0x20);
        uint ordinals = U32(exports + 0x24);
        byte[] wanted = Encoding.ASCII.GetBytes(name + "\0");

        for (uint i = 0; i < count; i++)
        {
            if (!Bytes(U32(names + i * 4), wanted.Length).AsSpan().SequenceEqual(wanted))
                continue;

            ushort ordinal = BitConverter.ToUInt16(Bytes(ordinals + i * 2, 2));
            return (IntPtr)(module.ToInt64() + U32(functions + (uint)ordinal * 4));
        }
        throw new InvalidOperationException(name + " tidak ditemukan.");
    }
}
