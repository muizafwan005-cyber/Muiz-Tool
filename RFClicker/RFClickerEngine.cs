using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace RFTool.RFClicker;

/// <summary>Satu langkah macro: tekan tombol, atau jeda (ms).</summary>
public sealed class MacroStep
{
    public bool IsDelay { get; init; }
    public int Value { get; set; }

    public static MacroStep Key(int virtualKey) => new() { Value = virtualKey };
    public static MacroStep Delay(int ms) => new() { IsDelay = true, Value = ms };
}

/// <summary>
/// Memutar beberapa macro secara paralel dan berulang ke satu jendela.
/// Urutan pesan sama dengan RFClicker asli (bekerja tanpa memfokuskan jendela).
/// </summary>
public sealed class RFClickerEngine : IDisposable
{
    private const uint WM_ACTIVATE = 0x0006;
    private const uint WM_NCACTIVATE = 0x0086;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const uint SMTO_ABORTIFHUNG = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam,
        uint flags, uint timeoutMs, out IntPtr result);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    private readonly object sendLock = new();
    private CancellationTokenSource? cancellation;

    public bool IsRunning => cancellation is { IsCancellationRequested: false };

    /// <summary>Dipanggil dari thread worker: (nomor sequence, nomor langkah).</summary>
    public event Action<int, int>? StepStarted;

    /// <summary>Dipanggil dari thread worker jika jendela target hilang.</summary>
    public event Action? TargetLost;

    public void Start(IntPtr target, IReadOnlyList<IReadOnlyList<MacroStep>> sequences)
    {
        if (IsRunning)
            throw new InvalidOperationException("RF Clicker sedang berjalan.");

        if (target == IntPtr.Zero || !IsWindow(target))
            throw new InvalidOperationException("Jendela target tidak valid.");

        if (sequences.Count == 0)
            throw new InvalidOperationException("Belum ada macro yang diatur.");

        var source = new CancellationTokenSource();
        CancellationToken token = source.Token;
        cancellation = source;

        for (int i = 0; i < sequences.Count; i++)
        {
            int index = i;
            MacroStep[] steps = sequences[i].ToArray();

            new Thread(() => Run(target, index, steps, token))
            {
                IsBackground = true
            }.Start();
        }
    }

    private void Run(IntPtr target, int index, MacroStep[] steps, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            int waited = 0;

            for (int i = 0; i < steps.Length; i++)
            {
                if (token.IsCancellationRequested)
                    return;

                if (!IsWindow(target))
                {
                    TargetLost?.Invoke();
                    return;
                }

                StepStarted?.Invoke(index, i);

                if (steps[i].IsDelay)
                {
                    waited += Math.Min(steps[i].Value, 1);

                    if (token.WaitHandle.WaitOne(Math.Max(steps[i].Value, 0)))
                        return;
                }
                else
                {
                    SendKey(target, steps[i].Value);
                }
            }

            // Cegah loop tanpa jeda memakai CPU 100%.
            if (waited == 0 && token.WaitHandle.WaitOne(10))
                return;
        }
    }

    private void SendKey(IntPtr target, int key)
    {
        lock (sendLock)
        {
            Send(target, WM_ACTIVATE, 1);
            Send(target, WM_KEYDOWN, key);
            Send(target, WM_KEYUP, key);
            Send(target, WM_NCACTIVATE, 0);
        }
    }

    private static void Send(IntPtr target, uint message, int wParam) =>
        SendMessageTimeout(target, message, (IntPtr)wParam, IntPtr.Zero,
            SMTO_ABORTIFHUNG, 1000, out _);

    public void Stop()
    {
        // Tidak di-Dispose: thread worker masih bisa membaca token-nya.
        cancellation?.Cancel();
        cancellation = null;
    }

    public void Dispose() => Stop();
}
