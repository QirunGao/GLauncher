/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Runtime.InteropServices;
using Windows.Foundation.Metadata;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.System.WinRT.Graphics.Capture;
using WinRT;

namespace GLauncher.Core.Tools;

/// <summary>Saves one frame of a window as PNG using Windows.Graphics.Capture.</summary>
internal static class WindowCapture
{
    private static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(3);

    public static async Task SaveAsync(HWND window, string path)
    {
        if (!GraphicsCaptureSession.IsSupported()) throw new LauncherException("当前 Windows 不支持窗口捕获。");
        var item = CreateItem(window);
        using var device = CreateDevice();
        using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device,
            DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
        using var session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        // Without this property (before Windows 11) the system briefly draws a border around the window.
        if (ApiInformation.IsPropertyPresent(typeof(GraphicsCaptureSession).FullName!, "IsBorderRequired"))
            session.IsBorderRequired = false;

        var arrived = new TaskCompletionSource<Direct3D11CaptureFrame>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        pool.FrameArrived += (sender, _) =>
        {
            if (sender.TryGetNextFrame() is { } next && !arrived.TrySetResult(next)) next.Dispose();
        };
        session.StartCapture();

        Direct3D11CaptureFrame frame;
        try
        {
            frame = await arrived.Task.WaitAsync(FrameTimeout);
        }
        catch (TimeoutException e)
        {
            throw new LauncherException("没有收到游戏画面。", e);
        }

        using (frame)
        {
            using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Ignore);
            await SaveAsync(bitmap, path);
        }
    }

    private static async Task SaveAsync(SoftwareBitmap bitmap, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite))
            {
                using var stream = file.AsRandomAccessStream();
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetSoftwareBitmap(bitmap);
                await encoder.FlushAsync();
            }
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static unsafe GraphicsCaptureItem CreateItem(HWND window)
    {
        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        var id = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"); // IGraphicsCaptureItem
        interop.CreateForWindow(window, &id, out var item);
        try
        {
            return GraphicsCaptureItem.FromAbi((nint)item);
        }
        finally
        {
            Marshal.Release((nint)item);
        }
    }

    private static unsafe IDirect3DDevice CreateDevice()
    {
        PInvoke.D3D11CreateDevice(null, D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, HMODULE.Null,
            D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT, null, 0, PInvoke.D3D11_SDK_VERSION,
            out var device, null, out _).ThrowOnFailure();
        PInvoke.CreateDirect3D11DeviceFromDXGIDevice((IDXGIDevice)device, out var inspectable).ThrowOnFailure();
        var pointer = Marshal.GetIUnknownForObject(inspectable);
        try
        {
            return MarshalInterface<IDirect3DDevice>.FromAbi(pointer);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }
}
