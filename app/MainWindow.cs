// EVA Control - main window: shows the HTML interface (ui folder) in WebView2 and passes messages
// between it and the tray app. Closing the window shuts the web view down completely, so the
// program uses little memory while it sits in the tray.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace EvaControl
{
    sealed class MainWindow : Form
    {
        const string Host = "app.eva";

        // Trims the embedded browser to what a settings window needs (fewer background services, less memory).
        const string BrowserArgs = "";   // virtual host name the ui folder is served under (never leaves the PC)

        readonly TrayApp app;
        readonly Settings cfg;
        readonly string startPage;
        readonly WebView2 web = new WebView2();
        MicMeter meter;
        bool ready;
        volatile bool minimized;      // read by the meter thread (WinForms properties are UI-thread only)

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            bool min = WindowState == FormWindowState.Minimized;
            if (min == minimized) return;
            minimized = min;
            Quiet(min, suspend: min);
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); Quiet(false, false); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Quiet(true, false); }

        /// When nobody is looking: pause animations, ask the browser to use little memory, and when
        /// minimized suspend it completely (it wakes up instantly when the window comes back).
        async void Quiet(bool quiet, bool suspend)
        {
            var cw = web.CoreWebView2; if (cw == null || IsDisposed) return;
            try
            {
                Post(new { type = "idle", idle = quiet });
                cw.MemoryUsageTargetLevel = quiet ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
                if (suspend) { web.Visible = false; await cw.TrySuspendAsync(); }
                else if (!web.Visible && !minimized) { web.Visible = true; cw.Resume(); }
            }
            catch (Exception ex) { Program.Log("quiet: " + ex.Message); }
        }

        static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public MainWindow(TrayApp app, Settings cfg, string page)
        {
            this.app = app; this.cfg = cfg; startPage = page;
            Text = "EVA Control";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Color.FromArgb(0x13, 0x14, 0x18);       // same as the page background: no white flash
            AutoScaleMode = AutoScaleMode.None;           // sizes are scaled by hand in OnLoad
            StartPosition = FormStartPosition.CenterScreen;
            if (cfg.WinMax) WindowState = FormWindowState.Maximized;
            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = BackColor;
            Controls.Add(web);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;
            DwmSetWindowAttribute(Handle, 20 /*DWMWA_USE_IMMERSIVE_DARK_MODE*/, ref dark, 4);   // dark title bar
        }

        protected override void OnLoad(EventArgs e)
        {
            float k = DeviceDpi / 96f;
            MinimumSize = new Size((int)(980 * k), (int)(660 * k));
            var wa = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(wa.Width, (int)((cfg.WinW >= 980 ? cfg.WinW : 1240) * k)),
                            Math.Min(wa.Height, (int)((cfg.WinH >= 660 ? cfg.WinH : 820) * k)));
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            base.OnLoad(e);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { await InitWeb(); }
            catch (WebView2RuntimeNotFoundException)
            {
                if (MessageBox.Show(this, L.S("webview_missing"), "EVA Control", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    OpenLink("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
                Close();
            }
            catch (Exception ex)
            {
                Program.Log("webview: " + ex);
                MessageBox.Show(this, L.S("webview_failed") + "\n\n" + ex.Message, "EVA Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        async Task InitWeb()
        {
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EVAControl", "WebView2");
            string args = Environment.GetEnvironmentVariable("EVA_WV2_ARGS") ?? BrowserArgs;
            var env = await CoreWebView2Environment.CreateAsync(null, data, new CoreWebView2EnvironmentOptions(args));
            await web.EnsureCoreWebView2Async(env);
            if (IsDisposed) return;
            var cw = web.CoreWebView2;
            var s = cw.Settings;
            s.AreDefaultContextMenusEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsStatusBarEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false;   // no F5 / Ctrl+P etc.: it's an app, not a browser
            s.IsPasswordAutosaveEnabled = false;
            s.IsGeneralAutofillEnabled = false;
            s.AreDevToolsEnabled = Environment.GetEnvironmentVariable("EVA_DEVTOOLS") == "1";
            cw.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "ui"), CoreWebView2HostResourceAccessKind.Deny);
            cw.WebMessageReceived += (o, a) => OnMessage(a);
            // Links open in the normal browser; the app window never navigates away from its own pages.
            cw.NewWindowRequested += (o, a) => { a.Handled = true; OpenLink(a.Uri); };
            cw.NavigationStarting += (o, a) =>
            {
                if (!a.Uri.StartsWith("https://" + Host + "/", StringComparison.OrdinalIgnoreCase)) { a.Cancel = true; OpenLink(a.Uri); }
            };
            cw.ProcessFailed += (o, a) => { Program.Log("webview process failed: " + a.ProcessFailedKind); if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke((Action)Close); };
            cw.Navigate("https://" + Host + "/index.html#" + startPage);
        }

        static void OpenLink(string uri)
        {
            if (uri == null || !(uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
        }

        void OnMessage(CoreWebView2WebMessageReceivedEventArgs a)
        {
            if (!a.Source.StartsWith("https://" + Host + "/", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                using (var doc = JsonDocument.Parse(a.WebMessageAsJson))
                {
                    var m = doc.RootElement;
                    if (m.ValueKind != JsonValueKind.Object || !m.TryGetProperty("type", out var t) || t.ValueKind != JsonValueKind.String) return;
                    string type = t.GetString();
                    if (type == "ready")
                    {
                        ready = true;
                        app.PageReady();
                        StartMeter();
                        return;
                    }
                    app.HandleUi(type, m, this);
                }
            }
            catch (Exception ex) { Program.Log("ui message: " + ex); }
        }

        /// Sends an object to the page as JSON (camelCase). Safe to call from the UI thread only.
        public void Post(object message)
        {
            if (!ready || IsDisposed || web.CoreWebView2 == null) return;
            try { web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json)); }
            catch (Exception ex) { Program.Log("post: " + ex.Message); }
        }

        void StartMeter()
        {
            if (meter != null) return;
            meter = new MicMeter(() => minimized ? null : app.CurrentMicId, v =>
            {
                try { if (!IsDisposed) BeginInvoke((Action)(() => Post(new { type = "level", value = Math.Round(v, 3) }))); } catch { }
            });
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            cfg.WinMax = WindowState == FormWindowState.Maximized;
            var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            // Saved in DPI-independent size so the window looks the same after a scaling change.
            float scale = DeviceDpi / 96f;
            cfg.WinW = (int)(b.Width / scale); cfg.WinH = (int)(b.Height / scale);
            cfg.Save();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (meter != null) { meter.Dispose(); meter = null; }
            ready = false;
            web.Dispose();        // ends the WebView2 processes: memory goes back to Windows
            base.OnFormClosed(e);
        }
    }
}
