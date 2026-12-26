// Diturunkan dari Advanced Packet Editor (AppSec Labs), GPL v3. Lihat PacketEditor/LICENSE.md.
using System;
using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace RFTool.PacketEditor;

public sealed record Packet(DateTime Time, byte Function, int Socket, byte[] Data, bool Changed);

public sealed record FilterRule(byte[] Find, byte[] Replace);

/// <summary>Memuat WSPE.dat ke proses 32-bit dan berbicara dengannya lewat named pipe.</summary>
public sealed class PacketSession : IDisposable
{
    private const byte CMD_DATA = 1, CMD_STRUCTDATA = 2, CMD_NODATA = 5,
        CMD_DNS_DATA = 6, CMD_DNS_STRUCTDATA = 7, CMD_INIT = 8,
        CMD_UNLOAD = 255, CMD_ENABLE_MONITOR = 254, CMD_ENABLE_FILTER = 252,
        CMD_DISABLE_FILTER = 251, CMD_INJECT = 250, CMD_FILTER = 248;
    private const byte FUNC_SEND = 3;
    private const int HeaderSize = 14;

    private readonly object writeLock = new();
    private readonly ManualResetEventSlim ready = new();
    private NamedPipeServerStream? input;
    private NamedPipeClientStream? output;
    private volatile bool stopped;
    private volatile FilterRule[] rules = Array.Empty<FilterRule>();
    private string? initError;

    /// <summary>Dipanggil dari thread pipe.</summary>
    public event Action<Packet>? PacketReceived;
    public event Action<string>? Closed;

    public void Start(Process process)
    {
        string dll = Path.Combine(AppContext.BaseDirectory, "WSPE.dat");
        if (!File.Exists(dll))
            throw new FileNotFoundException("WSPE.dat tidak ada di folder Muiz Tool.");

        string id = process.Id.ToString("X8");
        try
        {
            // Harus sudah ada sebelum DLL dimuat.
            input = new NamedPipeServerStream("wspe.recv." + id, PipeDirection.In, 1,
                PipeTransmissionMode.Message, PipeOptions.Asynchronous);

            RemoteLoader.LoadInto32BitProcess(process.Id, dll);

            if (!input.WaitForConnectionAsync().Wait(5000))
                throw new TimeoutException(
                    "DLL termuat, tetapi tidak menghubungi balik (WSPE.dat gagal di Windows ini).");

            output = new NamedPipeClientStream(".", "wspe.send." + id,
                PipeDirection.Out, PipeOptions.Asynchronous);
            output.Connect(5000);

            // Salam pembuka yang diwajibkan WSPE.dat (sama dengan aplikasi asli).
            const string name = "PacketEditor.com";
            const string key = "7007C8466C99901EF555008BF90D0C0F11C2005CE042C84B7C1E2C0050DF305647026513";
            output.Write(new[] { (byte)name.Length });
            output.Write(Encoding.ASCII.GetBytes(name));
            output.Write(Encoding.ASCII.GetBytes(key));

            new Thread(ReadLoop) { IsBackground = true }.Start();

            if (!ready.Wait(5000) || initError != null)
                throw new InvalidOperationException(initError ?? "WSPE.dat tidak merespons.");
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void SetFilters(FilterRule[] value)
    {
        rules = value;
        Send(value.Length > 0 ? CMD_ENABLE_FILTER : CMD_DISABLE_FILTER);
    }

    public void Inject(int socket, byte[] data) => Send(CMD_INJECT, FUNC_SEND, socket, data);

    private void Send(byte command, byte function = 0, int socket = 0,
        byte[]? data = null, int extra = 0)
    {
        var header = new byte[HeaderSize];
        header[0] = command;
        header[1] = function;
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(2), socket);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(6), data?.Length ?? 0);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(10), extra);

        lock (writeLock)
        {
            if (output is not { IsConnected: true })
                return;

            try
            {
                output.Write(header);
                if (data is { Length: > 0 })
                    output.Write(data);
            }
            catch (IOException) { }
        }
    }

    private bool Read(byte[] buffer)
    {
        int done = 0;
        while (done < buffer.Length)
        {
            int count = input!.Read(buffer, done, buffer.Length - done);
            if (count == 0)
                return false;
            done += count;
        }
        return true;
    }

    private void ReadLoop()
    {
        string reason = "Koneksi ke game terputus.";
        try
        {
            var header = new byte[HeaderSize];
            while (!stopped && Read(header))
            {
                byte command = header[0], function = header[1];
                int socket = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(2));
                int size = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(6));
                int extra = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(10));

                if (size < 0 || size > 1 << 20)
                    throw new InvalidDataException("Ukuran paket tidak wajar.");

                var data = new byte[size];
                if (size > 0 && !Read(data))
                    break;

                if (command == CMD_INIT)
                {
                    if (extra == 0)
                        initError = "WSPE.dat menolak inisialisasi.";
                    else
                        Send(CMD_ENABLE_MONITOR);
                    ready.Set();
                    continue;
                }

                // Fungsi 1-10 = kirim/terima data.
                bool isData = size > 0 && function is >= 1 and <= 10;
                // Hanya CMD_DATA yang bisa diubah; lainnya sekadar laporan.
                bool changed = isData && command == CMD_DATA && ApplyFilters(data);

                // Saat filter aktif DLL menunggu balasan untuk setiap event.
                if (command is CMD_DATA or CMD_STRUCTDATA or CMD_NODATA
                    or CMD_DNS_DATA or CMD_DNS_STRUCTDATA)
                {
                    Send(CMD_FILTER, function, socket, changed ? data : null);
                }

                if (isData)
                    PacketReceived?.Invoke(new Packet(DateTime.Now, function, socket, data, changed));
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException
                                       or InvalidDataException or OperationCanceledException)
        {
            reason = ex.Message;
        }

        if (!stopped)
            Closed?.Invoke(reason);
    }

    // Ganti byte di tempat; panjang cari dan ganti selalu sama.
    private bool ApplyFilters(byte[] data)
    {
        bool changed = false;
        foreach (FilterRule rule in rules)
        {
            int start = 0;
            while (start <= data.Length - rule.Find.Length)
            {
                int index = data.AsSpan(start).IndexOf(rule.Find);
                if (index < 0)
                    break;
                rule.Replace.CopyTo(data, start + index);
                start += index + rule.Find.Length;
                changed = true;
            }
        }
        return changed;
    }

    public void Stop()
    {
        if (stopped)
            return;

        Send(CMD_UNLOAD);
        stopped = true;

        lock (writeLock)
        {
            output?.Dispose();
            output = null;
        }
        input?.Dispose();
    }

    public void Dispose() => Stop();
}
