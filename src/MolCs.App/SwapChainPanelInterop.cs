using Microsoft.UI.Xaml.Controls;
using Vortice.DXGI;
using WinRT;

namespace MolCs.App;

internal static class SwapChainPanelInterop
{
    public static void Bind(SwapChainPanel panel, IDXGISwapChain1 swapChain)
    {
        var native = panel.As<ISwapChainPanelNativeWinUI>();
        var hr = native.SetSwapChain(swapChain.NativePointer);
        if (hr < 0)
        {
            throw new InvalidOperationException($"SetSwapChain failed: 0x{hr:X8}");
        }
    }
}
