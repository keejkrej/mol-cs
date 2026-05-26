using System.Numerics;
using System.Runtime.InteropServices;
using MolCs.Representations;
using MolCs.Scene;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;

namespace MolCs.Graphics;

public sealed class D3D11Renderer : IDisposable
{
    private const float ClearColorR = 0.12f;
    private const float ClearColorG = 0.12f;
    private const float ClearColorB = 0.14f;
    private const uint VertexStride = MeshVertexLayout.Stride;

    private readonly SceneService _scene;
    private readonly object _gate = new();

    private ID3D11Device? _device;
    private ID3D11DeviceContext? _context;
    private IDXGISwapChain1? _swapChain;
    private ID3D11RenderTargetView? _renderTargetView;
    private ID3D11Texture2D? _depthTexture;
    private ID3D11DepthStencilView? _depthStencilView;
    private ID3D11VertexShader? _vertexShader;
    private ID3D11PixelShader? _pixelShader;
    private ID3D11InputLayout? _inputLayout;
    private ID3D11Buffer? _constantBuffer;
    private ID3D11DepthStencilState? _depthStencilState;
    private ID3D11RasterizerState? _rasterizerState;
    private int _width = 1;
    private int _height = 1;
    private float _projectionAspect = 1.333f;
    private bool _initialized;
    private SceneDrawCache _drawCache = new();

    public D3D11Renderer(SceneService scene)
    {
        _scene = scene;
        _scene.Changed += OnSceneChanged;
    }

    public bool IsInitialized => _initialized;

    public IDXGISwapChain1? SwapChain => _swapChain;

    public float AspectRatio => _projectionAspect;

    public void Initialize(int width, int height, float projectionAspect, Action<IDXGISwapChain1> bindSwapChain)
    {
        lock (_gate)
        {
            DisposeDeviceResources();
            _width = Math.Max(1, width);
            _height = Math.Max(1, height);
            _projectionAspect = projectionAspect > 0 ? projectionAspect : _width / (float)_height;

            D3D11CreateDevice(
                null,
                DriverType.Hardware,
                DeviceCreationFlags.BgraSupport,
                [FeatureLevel.Level_11_0],
                out _device,
                out _context).CheckError();

            using var factory = CreateDXGIFactory2<IDXGIFactory2>(false);
            var swapChainDesc = new SwapChainDescription1
            {
                Width = (uint)_width,
                Height = (uint)_height,
                Format = Vortice.DXGI.Format.B8G8R8A8_UNorm,
                BufferUsage = Usage.RenderTargetOutput,
                BufferCount = 2,
                SampleDescription = SampleDescription.Default,
                SwapEffect = SwapEffect.FlipSequential,
                AlphaMode = AlphaMode.Premultiplied,
                Scaling = Scaling.Stretch
            };

            _swapChain = factory.CreateSwapChainForComposition(_device, swapChainDesc);
            bindSwapChain(_swapChain);

            CreateRenderTargets();
            CreatePipeline();
            _initialized = true;
            RebuildDrawCache();
        }
    }

    public void Resize(int width, int height, float projectionAspect)
    {
        lock (_gate)
        {
            if (!_initialized || _swapChain is null || _context is null)
            {
                return;
            }

            if (width <= 0 || height <= 0)
            {
                return;
            }

            _width = width;
            _height = height;
            _projectionAspect = projectionAspect > 0 ? projectionAspect : _width / (float)_height;
            _context.OMSetRenderTargets(Array.Empty<ID3D11RenderTargetView>(), null);
            _renderTargetView?.Dispose();
            _depthStencilView?.Dispose();
            _depthTexture?.Dispose();
            _renderTargetView = null;
            _depthStencilView = null;
            _depthTexture = null;

            _swapChain.ResizeBuffers(2, (uint)_width, (uint)_height, Vortice.DXGI.Format.B8G8R8A8_UNorm, SwapChainFlags.None);
            CreateRenderTargets();
        }
    }

    public void Render()
    {
        lock (_gate)
        {
            if (!_initialized || _context is null || _renderTargetView is null || _depthStencilView is null)
            {
                return;
            }

            RenderFrame();
        }
    }

    private void RenderFrame()
    {
        if (_context is null || _renderTargetView is null || _depthStencilView is null || _swapChain is null)
        {
            return;
        }

        _context.OMSetRenderTargets(_renderTargetView, _depthStencilView);
        _context.ClearRenderTargetView(_renderTargetView, new Color4(ClearColorR, ClearColorG, ClearColorB, 1f));
        _context.ClearDepthStencilView(_depthStencilView, DepthStencilClearFlags.Depth, 1f, 0);

        _context.RSSetViewports([new Viewport(0, 0, _width, _height)]);

        var aspect = _projectionAspect;
        var viewProjection = _scene.Camera.ViewMatrix * _scene.Camera.GetProjectionMatrix(aspect);
        UpdateConstants(viewProjection);

        _context.VSSetShader(_vertexShader);
        _context.PSSetShader(_pixelShader);
        _context.IASetInputLayout(_inputLayout);
        _context.VSSetConstantBuffer(0, _constantBuffer);
        _context.PSSetConstantBuffer(0, _constantBuffer);
        _context.OMSetDepthStencilState(_depthStencilState);
        _context.RSSetState(_rasterizerState);

        foreach (var visual in _scene.Objects)
        {
            if (!visual.SceneObject.IsVisible)
            {
                continue;
            }

            var reps = visual.SceneObject.EnabledRepresentations;
            if (reps.HasFlag(Core.RepresentationFlags.Spheres) &&
                _drawCache.TryGetMesh(visual, DrawKind.Sphere, out var sphere))
            {
                DrawMesh(sphere);
            }

            if (reps.HasFlag(Core.RepresentationFlags.Sticks) &&
                _drawCache.TryGetMesh(visual, DrawKind.Stick, out var stick))
            {
                DrawMesh(stick);
            }

            if (reps.HasFlag(Core.RepresentationFlags.Lines) &&
                _drawCache.TryGetMesh(visual, DrawKind.Line, out var line))
            {
                DrawLines(line);
            }
        }

        _swapChain.Present(1, PresentFlags.None);
    }

    private void DrawMesh(GpuMesh mesh)
    {
        if (_context is null)
        {
            return;
        }

        _context.IASetPrimitiveTopology(global::Vortice.Direct3D.PrimitiveTopology.TriangleList);
        _context.IASetVertexBuffer(0, mesh.VertexBuffer, VertexStride, 0);
        _context.IASetIndexBuffer(mesh.IndexBuffer!, Vortice.DXGI.Format.R32_UInt, 0);
        _context.DrawIndexed((uint)mesh.IndexCount, 0, 0);
    }

    private void DrawLines(GpuMesh mesh)
    {
        if (_context is null)
        {
            return;
        }

        _context.IASetPrimitiveTopology(global::Vortice.Direct3D.PrimitiveTopology.LineList);
        _context.IASetVertexBuffer(0, mesh.VertexBuffer, VertexStride, 0);
        _context.Draw((uint)mesh.VertexCount, 0);
    }

    private void UpdateConstants(Matrix4x4 viewProjection)
    {
        if (_context is null || _constantBuffer is null)
        {
            return;
        }

        var constants = new SceneConstants
        {
            ViewProjection = viewProjection,
            CameraPosition = _scene.Camera.Position
        };

        _context.UpdateSubresource(constants, _constantBuffer);
    }

    private void OnSceneChanged() => RebuildDrawCache();

    private void RebuildDrawCache()
    {
        lock (_gate)
        {
            _drawCache.Dispose();
            _drawCache = new SceneDrawCache();
            if (_device is null)
            {
                return;
            }

            foreach (var visual in _scene.Objects)
            {
                visual.Rebuild();
                _drawCache.Upload(_device, visual);
            }
        }
    }

    private void CreateRenderTargets()
    {
        if (_swapChain is null || _device is null)
        {
            return;
        }

        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _renderTargetView = _device.CreateRenderTargetView(backBuffer);

        var depthDesc = new Texture2DDescription
        {
            Width = (uint)_width,
            Height = (uint)_height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Vortice.DXGI.Format.D32_Float,
            SampleDescription = SampleDescription.Default,
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.DepthStencil
        };
        _depthTexture = _device.CreateTexture2D(depthDesc);
        _depthStencilView = _device.CreateDepthStencilView(_depthTexture);
    }

    private void CreatePipeline()
    {
        if (_device is null)
        {
            return;
        }

        var shaderPath = ResolveShaderPath("mesh.hlsl");
        var vertexBytecode = ShaderCompiler.Compile(shaderPath, "VSMain", "vs_5_0");
        var pixelBytecode = ShaderCompiler.Compile(shaderPath, "PSMain", "ps_5_0");

        _vertexShader = _device.CreateVertexShader(vertexBytecode.Span);
        _pixelShader = _device.CreatePixelShader(pixelBytecode.Span);
        _inputLayout = _device.CreateInputLayout(
            VertexInputLayout.Elements,
            vertexBytecode.Span);

        _constantBuffer = _device.CreateBuffer(new BufferDescription
        {
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.ConstantBuffer,
            ByteWidth = (uint)(Marshal.SizeOf<SceneConstants>() + 15 & ~15)
        });

        _depthStencilState = _device.CreateDepthStencilState(new DepthStencilDescription
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunction.LessEqual
        });

        _rasterizerState = _device.CreateRasterizerState(new RasterizerDescription
        {
            CullMode = CullMode.Back,
            FillMode = FillMode.Solid,
            FrontCounterClockwise = false
        });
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

    private void DisposeDeviceResources()
    {
        _drawCache.Dispose();
        _depthStencilState?.Dispose();
        _rasterizerState?.Dispose();
        _constantBuffer?.Dispose();
        _inputLayout?.Dispose();
        _pixelShader?.Dispose();
        _vertexShader?.Dispose();
        _depthStencilView?.Dispose();
        _depthTexture?.Dispose();
        _renderTargetView?.Dispose();
        _swapChain?.Dispose();
        _context?.Dispose();
        _device?.Dispose();
        _initialized = false;
    }

    public void Dispose()
    {
        _scene.Changed -= OnSceneChanged;
        lock (_gate)
        {
            DisposeDeviceResources();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SceneConstants
    {
        public Matrix4x4 ViewProjection;
        public Vector3 CameraPosition;
        public float Padding;
    }
}

internal static class VertexInputLayout
{
    public static readonly InputElementDescription[] Elements =
    [
        new("POSITION", 0, Vortice.DXGI.Format.R32G32B32_Float, 0, 0),
        new("NORMAL", 0, Vortice.DXGI.Format.R32G32B32_Float, 12, 0),
        new("COLOR", 0, Vortice.DXGI.Format.R32G32B32_Float, 24, 0)
    ];
}
