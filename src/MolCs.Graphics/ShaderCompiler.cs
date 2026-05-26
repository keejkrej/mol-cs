using System.Text;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;

namespace MolCs.Graphics;

internal static class ShaderCompiler
{
    public static ReadOnlyMemory<byte> Compile(string filePath, string entryPoint, string profile)
    {
        var source = File.ReadAllText(filePath, Encoding.UTF8);
        return Compiler.Compile(source, entryPoint, Path.GetFileName(filePath), profile, ShaderFlags.OptimizationLevel3);
    }
}
