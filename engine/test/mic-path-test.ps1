# Checks that EvaApo processes the EVA microphone in normal, communications (Discord) and raw capture modes.
# Temporarily sets the mic section to -20 dB (quieter = safe), measures, then restores engine.cfg.
$src = @"
using System; using System.Runtime.InteropServices; using System.Threading;
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDE { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDE { int EnumAudioEndpoints(int f, int m, out IntPtr c); int GetDefaultAudioEndpoint(int f, int r, out IMMD d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMD { int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); int OpenPropertyStore(int a, out IntPtr s); int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
[StructLayout(LayoutKind.Sequential)] struct ACP { public uint cbSize; public int bIsOffload; public int eCategory; public int Options; }
[ComImport, Guid("726778CD-F60A-4eda-82DE-E47610CD78AA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAC2 {
  int Initialize(int mode, uint flags, long buf, long period, IntPtr fmt, IntPtr session);
  int GetBufferSize(out uint n); int GetStreamLatency(out long l); int GetCurrentPadding(out uint p);
  int IsFormatSupported(int mode, IntPtr fmt, out IntPtr closest); int GetMixFormat(out IntPtr fmt);
  int GetDevicePeriod(out long d, out long m); int Start(); int Stop(); int Reset(); int SetEventHandle(IntPtr h);
  int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
  int IsOffloadCapable(int cat, out int cap); int SetClientProperties(ref ACP p); }
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IACC { int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong pos, out ulong qpc); int ReleaseBuffer(uint n); int GetNextPacketSize(out uint n); }
public static class Cap {
  // category: 0 = other (normal), 3 = communications;  raw: AUDCLNT_STREAMOPTIONS_RAW
  public static string Measure(int category, bool raw, int ms) {
    var en = (IMMDE)new MMDE(); IMMD dev;
    int hr = en.GetDefaultAudioEndpoint(1, category == 3 ? 2 : 0, out dev); if (hr != 0) return "no device " + hr;
    string id; dev.GetId(out id);
    Guid iid = typeof(IAC2).GUID; object o; hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o); if (hr != 0) return "activate " + hr;
    var ac = (IAC2)o;
    var p = new ACP { cbSize = 16, eCategory = category, Options = raw ? 1 : 0 };
    hr = ac.SetClientProperties(ref p); if (hr != 0) return "props 0x" + hr.ToString("x8");
    IntPtr fmt; ac.GetMixFormat(out fmt);
    int ch = Marshal.ReadInt16(fmt, 2), bits = Marshal.ReadInt16(fmt, 14);
    hr = ac.Initialize(0, 0, 10000000, 0, fmt, IntPtr.Zero); if (hr != 0) return "init 0x" + hr.ToString("x8");
    Guid ci = typeof(IACC).GUID; object co; ac.GetService(ref ci, out co); var cc = (IACC)co;
    ac.Start();
    double sum = 0; long n = 0; var t0 = DateTime.UtcNow;
    while ((DateTime.UtcNow - t0).TotalMilliseconds < ms) {
      Thread.Sleep(10); uint pk; cc.GetNextPacketSize(out pk);
      while (pk > 0) {
        IntPtr d; uint fr, fl; ulong a, b; cc.GetBuffer(out d, out fr, out fl, out a, out b);
        if ((DateTime.UtcNow - t0).TotalMilliseconds > 300 && bits == 32 && (fl & 2) == 0) {
          var f = new float[fr * ch]; Marshal.Copy(d, f, 0, f.Length);
          foreach (var v in f) { sum += v * v; n++; }
        }
        cc.ReleaseBuffer(fr); cc.GetNextPacketSize(out pk);
      }
    }
    ac.Stop();
    double rms = n > 0 ? Math.Sqrt(sum / n) : 0;
    return String.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}|{1}", rms > 0 ? 20 * Math.Log10(rms) : -999, id);
  }
}
"@
Add-Type -TypeDefinition $src
$cfgPath = 'C:\ProgramData\EVAControl\engine.cfg'
$original = [IO.File]::ReadAllText($cfgPath)
$modes = @(@{ n = 'normal'; c = 0; r = $false }, @{ n = 'communications (Discord)'; c = 3; r = $false }, @{ n = 'raw'; c = 3; r = $true })
function MeasureAll { $res = @{}; foreach ($m in $modes) { $res[$m.n] = [Cap]::Measure($m.c, $m.r, 1800) }; $res }
try {
    $test = [regex]::Replace($original, '(?s)\[mic\].*', '') + "[mic]`r`nstage=efx`r`n" +
            ([regex]::Match($original, '(?m)^devices=.*$', 'RightToLeft').Value) + "`r`nenabled=1`r`npreamp=-20`r`n"
    $before = MeasureAll
    [IO.File]::WriteAllText($cfgPath, $test); Start-Sleep -Milliseconds 700
    $after = MeasureAll
} finally {
    [IO.File]::WriteAllText($cfgPath, $original)
}
foreach ($m in $modes) {
    $b = $before[$m.n].Split('|'); $a = $after[$m.n].Split('|')
    if ($b.Count -lt 2 -or $a.Count -lt 2) { "{0,-26} error: {1} / {2}" -f $m.n, $before[$m.n], $after[$m.n]; continue }
    $diff = [double]::Parse($a[0], [Globalization.CultureInfo]::InvariantCulture) - [double]::Parse($b[0], [Globalization.CultureInfo]::InvariantCulture)
    "{0,-26} before {1,7} dB   with -20 dB setting {2,7} dB   change {3,6:0.0} dB   {4}" -f $m.n, $b[0], $a[0], $diff, $(if ($diff -lt -12) { 'MODULE ACTIVE' } else { 'not affected' })
}
"device: " + $before['normal'].Split('|')[1]
"engine.cfg restored: " + ([IO.File]::ReadAllText($cfgPath) -eq $original)
