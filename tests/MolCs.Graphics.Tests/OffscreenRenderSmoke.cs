using System.Numerics;
using System.Runtime.InteropServices;
using MolCs.Core;
using MolCs.Formats;
using MolCs.Graphics;
using MolCs.Representations;
using MolCs.Scene;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;

namespace MolCs.Graphics.Tests;

internal static class OffscreenRenderSmoke
{
    private const float ClearColorR = 0.12f;
    private const float ClearColorG = 0.12f;
    private const float ClearColorB = 0.14f;
    private const uint VertexStride = MeshVertexLayout.Stride;

    public sealed record SmokeResult(
        bool Success,
        string Message,
        int Atoms,
        int Bonds,
        int SphereIndices,
        int ViewportWidth,
        int ViewportHeight,
        byte CenterR,
        byte CenterG,
        byte CenterB,
        float CameraDistance);

    public static SmokeResult Run(string pdbPath, int width = 960, int height = 720)
    {
        if (!File.Exists(pdbPath))
        {
            return new SmokeResult(false, $"PDB not found: {pdbPath}", 0, 0, 0, width, height, 0, 0, 0, 0);
        }

        var molecule = PdbReader.Read(pdbPath);
        var scene = new SceneService();
        scene.Add(molecule, width / (float)height);
        var visual = scene.Objects[0];
        visual.Rebuild();

        var sphereMesh = visual.Spheres;
        if (sphereMesh is null || sphereMesh.Indices.Length == 0)
        {
            return new SmokeResult(false, "Sphere mesh empty", molecule.Atoms.Count, molecule.Bonds.Count, 0, width, height, 0, 0, 0, scene.Camera.Distance);
        }

        D3D11CreateDevice(
            null,
            DriverType.Hardware,
            DeviceCreationFlags.BgraSupport,
            new[] { FeatureLevel.Level_11_0 },
            out ID3D11Device device,
            out ID3D11DeviceContext context).CheckError();

        using (device)
        using (context)
        {
            var drawCache = new SceneDrawCache();
            drawCache.Upload(device, visual);

            if (!drawCache.TryGetMesh(visual, DrawKind.Sphere, out var sphere))
            {
                return new SmokeResult(false, "GPU sphere mesh upload failed", molecule.Atoms.Count, molecule.Bonds.Count, sphereMesh.Indices.Length, width, height, 0, 0, 0, scene.Camera.Distance);
            }

            var shaderPath = ResolveShaderPath("mesh.hlsl");
            var vertexBytecode = ShaderCompiler.Compile(shaderPath, "VSMain", "vs_5_0");
            var pixelBytecode = ShaderCompiler.Compile(shaderPath, "PSMain", "ps_5_0");

            using var vertexShader = device.CreateVertexShader(vertexBytecode.Span);
            using var pixelShader = device.CreatePixelShader(pixelBytecode.Span);
            using var inputLayout = device.CreateInputLayout(VertexInputLayout.Elements, vertexBytecode.Span);
            using var constantBuffer = device.CreateBuffer(new BufferDescription
            {
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ConstantBuffer,
                ByteWidth = (uint)(Marshal.SizeOf<SceneConstants>() + 15 & ~15)
            });
            using var depthState = device.CreateDepthStencilState(new DepthStencilDescription
            {
                DepthEnable = true,
                DepthWriteMask = DepthWriteMask.All,
                DepthFunc = ComparisonFunction.LessEqual
            });
            using var rasterState = device.CreateRasterizerState(new RasterizerDescription
            {
                CullMode = CullMode.Back,
                FillMode = FillMode.Solid,
                FrontCounterClockwise = false
            });

            var colorDesc = new Texture2DDescription
            {
                Width = (uint)width,
                Height = (uint)height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = SampleDescription.Default,
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource
            };
            using var colorTexture = device.CreateTexture2D(colorDesc);
            using var renderTargetView = device.CreateRenderTargetView(colorTexture);

            var depthDesc = colorDesc;
            depthDesc.Format = Format.D32_Float;
            depthDesc.BindFlags = BindFlags.DepthStencil;
            using var depthTexture = device.CreateTexture2D(depthDesc);
            using var depthStencilView = device.CreateDepthStencilView(depthTexture);

            var stagingDesc = colorDesc;
            stagingDesc.Usage = ResourceUsage.Staging;
            stagingDesc.BindFlags = BindFlags.None;
            stagingDesc.CPUAccessFlags = CpuAccessFlags.Read;
            using var staging = device.CreateTexture2D(stagingDesc);

            context.OMSetRenderTargets(renderTargetView, depthStencilView);
            context.ClearRenderTargetView(renderTargetView, new Color4(ClearColorR, ClearColorG, ClearColorB, 1f));
            context.ClearDepthStencilView(depthStencilView, DepthStencilClearFlags.Depth, 1f, 0);
            context.RSSetViewports([new Viewport(0, 0, width, height)]);

            var aspect = width / (float)height;
            var viewProjection = scene.Camera.ViewMatrix * scene.Camera.GetProjectionMatrix(aspect);
            var constants = new SceneConstants
            {
                ViewProjection = viewProjection,
                CameraPosition = scene.Camera.Position
            };
            context.UpdateSubresource(constants, constantBuffer);

            context.VSSetShader(vertexShader);
            context.PSSetShader(pixelShader);
            context.IASetInputLayout(inputLayout);
            context.VSSetConstantBuffer(0, constantBuffer);
            context.PSSetConstantBuffer(0, constantBuffer);
            context.OMSetDepthStencilState(depthState);
            context.RSSetState(rasterState);

            context.IASetPrimitiveTopology(global::Vortice.Direct3D.PrimitiveTopology.TriangleList);
            context.IASetVertexBuffer(0, sphere.VertexBuffer, VertexStride, 0);
            context.IASetIndexBuffer(sphere.IndexBuffer!, Format.R32_UInt, 0);
            context.DrawIndexed((uint)sphere.IndexCount, 0, 0);

            context.CopyResource(staging, colorTexture);
            var mapped = context.Map(staging, 0, MapMode.Read);
            try
            {
                var clearR = (byte)(ClearColorR * 255);
                var clearG = (byte)(ClearColorG * 255);
                var clearB = (byte)(ClearColorB * 255);

                byte centerR = 0, centerG = 0, centerB = 0;
                var maxDiff = 0;
                var litPixels = 0;

                unsafe
                {
                    for (var y = 0; y < height; y++)
                    {
                        for (var x = 0; x < width; x++)
                        {
                            var offset = y * mapped.RowPitch + x * 4;
                            var pixel = (byte*)mapped.DataPointer + offset;
                            var b = pixel[0];
                            var g = pixel[1];
                            var r = pixel[2];
                            var diff = Math.Max(Math.Abs(r - clearR), Math.Max(Math.Abs(g - clearG), Math.Abs(b - clearB)));
                            if (diff > maxDiff)
                            {
                                maxDiff = diff;
                            }

                            if (diff > 2)
                            {
                                litPixels++;
                            }

                            if (x == width / 2 && y == height / 2)
                            {
                                centerR = r;
                                centerG = g;
                                centerB = b;
                            }
                        }
                    }
                }

                var differsFromClear = litPixels > 0;
                var cornerClear = IsNearClear(mapped, 16, 16, width, height, clearR, clearG, clearB)
                    && IsNearClear(mapped, width - 17, 16, width, height, clearR, clearG, clearB)
                    && IsNearClear(mapped, 16, height - 17, width, height, clearR, clearG, clearB);
                var coverage = litPixels / (float)(width * height);
                var saneCoverage = coverage is > 0.001f and < 0.35f;
                var success = differsFromClear && cornerClear && saneCoverage;

                return new SmokeResult(
                    success,
                    success
                        ? $"Rendered {litPixels} pixels ({coverage:P1} coverage)"
                        : differsFromClear
                            ? $"Distorted render: coverage={coverage:P1}, cornersClear={cornerClear}"
                            : "Framebuffer still clear color (nothing drawn)",
                    molecule.Atoms.Count,
                    molecule.Bonds.Count,
                    sphereMesh.Indices.Length,
                    width,
                    height,
                    centerR,
                    centerG,
                    centerB,
                    scene.Camera.Distance);
            }
            finally
            {
                context.Unmap(staging, 0);
            }
        }
    }

    public static SmokeResult RunSticks(string pdbPath, int width = 960, int height = 720)
    {
        if (!File.Exists(pdbPath))
        {
            return new SmokeResult(false, $"PDB not found: {pdbPath}", 0, 0, 0, width, height, 0, 0, 0, 0);
        }

        var molecule = PdbReader.Read(pdbPath);
        var scene = new SceneService();
        var sceneObject = scene.Add(molecule, width / (float)height);
        sceneObject.EnabledRepresentations = RepresentationFlags.Sticks;
        var visual = scene.Objects[0];
        visual.Rebuild();

        var stickMesh = visual.Sticks;
        if (stickMesh is null || stickMesh.Indices.Length == 0)
        {
            return new SmokeResult(false, "Stick mesh empty", molecule.Atoms.Count, molecule.Bonds.Count, 0, width, height, 0, 0, 0, scene.Camera.Distance);
        }

        return RenderIndexedMesh(
            scene,
            visual,
            stickMesh,
            DrawKind.Stick,
            molecule.Atoms.Count,
            molecule.Bonds.Count,
            width,
            height,
            requireBrightCenter: false);
    }

    private static SmokeResult RenderIndexedMesh(
        SceneService scene,
        MoleculeVisual visual,
        Representations.MeshBatch mesh,
        DrawKind kind,
        int atoms,
        int bonds,
        int width,
        int height,
        bool requireBrightCenter)
    {
        D3D11CreateDevice(
            null,
            DriverType.Hardware,
            DeviceCreationFlags.BgraSupport,
            new[] { FeatureLevel.Level_11_0 },
            out ID3D11Device device,
            out ID3D11DeviceContext context).CheckError();

        using (device)
        using (context)
        {
            var drawCache = new SceneDrawCache();
            drawCache.Upload(device, visual);

            if (!drawCache.TryGetMesh(visual, kind, out var gpuMesh))
            {
                return new SmokeResult(false, $"GPU {kind} mesh upload failed", atoms, bonds, mesh.Indices.Length, width, height, 0, 0, 0, scene.Camera.Distance);
            }

            var shaderPath = ResolveShaderPath("mesh.hlsl");
            var vertexBytecode = ShaderCompiler.Compile(shaderPath, "VSMain", "vs_5_0");
            var pixelBytecode = ShaderCompiler.Compile(shaderPath, "PSMain", "ps_5_0");

            using var vertexShader = device.CreateVertexShader(vertexBytecode.Span);
            using var pixelShader = device.CreatePixelShader(pixelBytecode.Span);
            using var inputLayout = device.CreateInputLayout(VertexInputLayout.Elements, vertexBytecode.Span);
            using var constantBuffer = device.CreateBuffer(new BufferDescription
            {
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ConstantBuffer,
                ByteWidth = (uint)(Marshal.SizeOf<SceneConstants>() + 15 & ~15)
            });
            using var depthState = device.CreateDepthStencilState(new DepthStencilDescription
            {
                DepthEnable = true,
                DepthWriteMask = DepthWriteMask.All,
                DepthFunc = ComparisonFunction.LessEqual
            });
            using var rasterState = device.CreateRasterizerState(new RasterizerDescription
            {
                CullMode = CullMode.Back,
                FillMode = FillMode.Solid,
                FrontCounterClockwise = false
            });

            var colorDesc = new Texture2DDescription
            {
                Width = (uint)width,
                Height = (uint)height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = SampleDescription.Default,
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource
            };
            using var colorTexture = device.CreateTexture2D(colorDesc);
            using var renderTargetView = device.CreateRenderTargetView(colorTexture);

            var depthDesc = colorDesc;
            depthDesc.Format = Format.D32_Float;
            depthDesc.BindFlags = BindFlags.DepthStencil;
            using var depthTexture = device.CreateTexture2D(depthDesc);
            using var depthStencilView = device.CreateDepthStencilView(depthTexture);

            var stagingDesc = colorDesc;
            stagingDesc.Usage = ResourceUsage.Staging;
            stagingDesc.BindFlags = BindFlags.None;
            stagingDesc.CPUAccessFlags = CpuAccessFlags.Read;
            using var staging = device.CreateTexture2D(stagingDesc);

            context.OMSetRenderTargets(renderTargetView, depthStencilView);
            context.ClearRenderTargetView(renderTargetView, new Color4(ClearColorR, ClearColorG, ClearColorB, 1f));
            context.ClearDepthStencilView(depthStencilView, DepthStencilClearFlags.Depth, 1f, 0);
            context.RSSetViewports([new Viewport(0, 0, width, height)]);

            var aspect = width / (float)height;
            var viewProjection = scene.Camera.ViewMatrix * scene.Camera.GetProjectionMatrix(aspect);
            var constants = new SceneConstants
            {
                ViewProjection = viewProjection,
                CameraPosition = scene.Camera.Position
            };
            context.UpdateSubresource(constants, constantBuffer);

            context.VSSetShader(vertexShader);
            context.PSSetShader(pixelShader);
            context.IASetInputLayout(inputLayout);
            context.VSSetConstantBuffer(0, constantBuffer);
            context.PSSetConstantBuffer(0, constantBuffer);
            context.OMSetDepthStencilState(depthState);
            context.RSSetState(rasterState);
            context.IASetPrimitiveTopology(global::Vortice.Direct3D.PrimitiveTopology.TriangleList);
            context.IASetVertexBuffer(0, gpuMesh.VertexBuffer, VertexStride, 0);
            context.IASetIndexBuffer(gpuMesh.IndexBuffer!, Format.R32_UInt, 0);
            context.DrawIndexed((uint)gpuMesh.IndexCount, 0, 0);

            context.CopyResource(staging, colorTexture);
            var mapped = context.Map(staging, 0, MapMode.Read);
            try
            {
                return EvaluateFramebuffer(mapped, width, height, mesh.Indices.Length, atoms, bonds, scene.Camera.Distance, requireBrightCenter);
            }
            finally
            {
                context.Unmap(staging, 0);
            }
        }
    }

    private static unsafe SmokeResult EvaluateFramebuffer(
        MappedSubresource mapped,
        int width,
        int height,
        int indexCount,
        int atoms,
        int bonds,
        float cameraDistance,
        bool requireBrightCenter)
    {
        var clearR = (byte)(ClearColorR * 255);
        var clearG = (byte)(ClearColorG * 255);
        var clearB = (byte)(ClearColorB * 255);

        byte centerR = 0, centerG = 0, centerB = 0;
        var litPixels = 0;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = y * mapped.RowPitch + x * 4;
                var pixel = (byte*)mapped.DataPointer + offset;
                var b = pixel[0];
                var g = pixel[1];
                var r = pixel[2];
                var diff = Math.Max(Math.Abs(r - clearR), Math.Max(Math.Abs(g - clearG), Math.Abs(b - clearB)));

                if (diff > 2)
                {
                    litPixels++;
                }

                if (x == width / 2 && y == height / 2)
                {
                    centerR = r;
                    centerG = g;
                    centerB = b;
                }
            }
        }

        var differsFromClear = litPixels > 0;
        var cornerClear = IsNearClear(mapped, 16, 16, width, height, clearR, clearG, clearB)
            && IsNearClear(mapped, width - 17, 16, width, height, clearR, clearG, clearB)
            && IsNearClear(mapped, 16, height - 17, width, height, clearR, clearG, clearB);
        var coverage = litPixels / (float)(width * height);
        var saneCoverage = coverage is > 0.001f and < 0.35f;
        var centerBrightEnough = !requireBrightCenter || centerR > clearR + 8 || centerG > clearG + 8 || centerB > clearB + 8;
        var success = differsFromClear && cornerClear && saneCoverage && centerBrightEnough;

        return new SmokeResult(
            success,
            success
                ? $"Rendered {litPixels} pixels ({coverage:P1} coverage)"
                : differsFromClear && !centerBrightEnough
                    ? $"Center too dark RGB=({centerR},{centerG},{centerB})"
                    : differsFromClear
                        ? $"Distorted render: coverage={coverage:P1}, cornersClear={cornerClear}"
                        : "Framebuffer still clear color (nothing drawn)",
            atoms,
            bonds,
            indexCount,
            width,
            height,
            centerR,
            centerG,
            centerB,
            cameraDistance);
    }

    private static string ResolveShaderPath(string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "assets", "shaders", fileName),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets", "shaders", fileName))
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Shader not found: {fileName}");
    }

    private static unsafe bool IsNearClear(
        MappedSubresource mapped,
        int x,
        int y,
        int width,
        int height,
        byte clearR,
        byte clearG,
        byte clearB)
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
        {
            return false;
        }

        var offset = y * mapped.RowPitch + x * 4;
        var pixel = (byte*)mapped.DataPointer + offset;
        return Math.Abs(pixel[2] - clearR) <= 3
            && Math.Abs(pixel[1] - clearG) <= 3
            && Math.Abs(pixel[0] - clearB) <= 3;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SceneConstants
    {
        public Matrix4x4 ViewProjection;
        public Vector3 CameraPosition;
        public float Padding;
    }
}
