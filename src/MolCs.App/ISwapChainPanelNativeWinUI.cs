using System.Runtime.InteropServices;

namespace MolCs.App;

/// <summary>
/// WinUI 3 SwapChainPanel native interop (microsoft.ui.xaml.media.dxinterop).
/// </summary>
[ComImport]
[Guid("63aad0b8-7c24-40ff-85a8-640d944cc325")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISwapChainPanelNativeWinUI
{
    [PreserveSig]
    int SetSwapChain(IntPtr swapChain);
}
