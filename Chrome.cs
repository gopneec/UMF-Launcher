using System.Runtime.InteropServices;
using System.Windows.Interop;

partial class Shell
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // Prevent Windows from presenting the unpainted client area before WPF's first frame.
    void ShowAfterFirstFrame(Action start)
    {
        const int DwmCloak = 13;
        var fallback = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        IntPtr hidden = IntPtr.Zero;
        void Prepare(object? sender, EventArgs args)
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (HwndSource.FromHwnd(handle)?.CompositionTarget is { } target)
                target.BackgroundColor = LaunchScene.ClearColor;
            int on = 1;
            if (OperatingSystem.IsWindowsVersionAtLeast(10) &&
                DwmSetWindowAttribute(handle, DwmCloak, ref on, sizeof(int)) == 0)
                hidden = handle;
            fallback.Start();
        }
        void Reveal(object? sender, EventArgs args)
        {
            fallback.Stop();
            fallback.Tick -= Reveal;
            SourceInitialized -= Prepare;
            ContentRendered -= Reveal;
            Closed -= Reveal;
            if (hidden != IntPtr.Zero)
            {
                int off = 0;
                DwmSetWindowAttribute(hidden, DwmCloak, ref off, sizeof(int));
                hidden = IntPtr.Zero;
            }
            if (IsVisible) start();
        }
        SourceInitialized += Prepare;
        ContentRendered += Reveal;
        Closed += Reveal;
        fallback.Tick += Reveal;
    }

    static (int result, int color) ColorCaption(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || SystemParameters.HighContrast) return (-1, 0);
        int enabled = 1;
        if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return (-1, 0);
        var tone = (Color)ColorConverter.ConvertFromString("#" + Tone(Dark));
        int background = tone.R | tone.G << 8 | tone.B << 16;
        int text = 0xF1EFE9;
        var hr = DwmSetWindowAttribute(handle, 35, ref background, sizeof(int));
        DwmSetWindowAttribute(handle, 36, ref text, sizeof(int)); return (hr, background);
    }

}
