using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using MolCs.Core;
using MolCs.Formats;
using MolCs.Graphics;
using MolCs.Scene;
using Windows.Graphics;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace MolCs.App;

public sealed partial class MainWindow : Window
{
    private readonly SceneService _scene = new();
    private readonly D3D11Renderer _renderer;
    private readonly DispatcherTimer _renderTimer;
    private SceneObjectViewModel? _selectedObject;
    private bool _isDragging;
    private bool _isPanning;
    private Windows.Foundation.Point _lastPointer;
    private string? _pendingLoadPath;
    private bool _autoLoadAttempted;
    private bool _pendingStartupFit;

    public MainWindow()
    {
        InitializeComponent();
        Title = "MolCs — Molecular Viewer";
        ConfigureWindowSize();

        _renderer = new D3D11Renderer(_scene);
        _scene.Changed += RefreshObjectList;

        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _renderTimer.Tick += (_, _) =>
        {
            if (_renderer.IsInitialized)
            {
                _renderer.Render();
            }
        };

        ViewportPanel.Loaded += (_, _) => EnsureViewportGraphics();
        ViewportPanel.SizeChanged += (_, _) => EnsureViewportGraphics();
        ViewportPanel.CompositionScaleChanged += (_, _) => EnsureViewportGraphics();
        ViewportPanel.PointerPressed += ViewportPanel_PointerPressed;
        ViewportPanel.PointerMoved += ViewportPanel_PointerMoved;
        ViewportPanel.PointerReleased += ViewportPanel_PointerReleased;
        ViewportPanel.PointerWheelChanged += ViewportPanel_PointerWheelChanged;
        ViewportPanel.DoubleTapped += ViewportPanel_DoubleTapped;

        Closed += (_, _) =>
        {
            _renderTimer.Stop();
            _renderer.Dispose();
        };

        _pendingLoadPath = StartupOptions.ResolveAutoLoadPath();
        DebugLog.Write($"pendingLoad={_pendingLoadPath ?? "(none)"}");
    }

    private void ConfigureWindowSize()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        appWindow.Resize(new SizeInt32(1280, 800));
    }

    private void EnsureViewportGraphics()
    {
        var dipWidth = ViewportPanel.ActualWidth;
        var dipHeight = ViewportPanel.ActualHeight;
        if (dipWidth < 2 || dipHeight < 2)
        {
            return;
        }

        var scaleX = ViewportPanel.CompositionScaleX > 0 ? ViewportPanel.CompositionScaleX : 1.0;
        var scaleY = ViewportPanel.CompositionScaleY > 0 ? ViewportPanel.CompositionScaleY : 1.0;
        var width = Math.Max(1, (int)Math.Round(dipWidth * scaleX));
        var height = Math.Max(1, (int)Math.Round(dipHeight * scaleY));
        var aspect = (float)(dipWidth / dipHeight);

        try
        {
            if (!_renderer.IsInitialized)
            {
                _renderer.Initialize(width, height, aspect, swapChain => SwapChainPanelInterop.Bind(ViewportPanel, swapChain));
                _renderTimer.Start();
                DebugLog.Write($"graphics init buffer={width}x{height} aspect={aspect:F3} scale=({scaleX:F2},{scaleY:F2})");
                TryAutoLoad();
                TryStartupFit();
                return;
            }

            _renderer.Resize(width, height, aspect);

            TryAutoLoad();
            TryStartupFit();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"graphics error: {ex}");
            UpdateStatus($"Graphics init failed: {ex.Message}");
        }
    }

    private void TryStartupFit()
    {
        if (!_pendingStartupFit || !_renderer.IsInitialized || _scene.Objects.Count == 0)
        {
            return;
        }

        FitViewport();
        _pendingStartupFit = false;
    }

    private void ScheduleStartupFit()
    {
        _pendingStartupFit = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, TryStartupFit);
    }

    private void TryAutoLoad()
    {
        if (_autoLoadAttempted || _pendingLoadPath is null || !_renderer.IsInitialized)
        {
            return;
        }

        _autoLoadAttempted = true;
        LoadMoleculeFromPath(_pendingLoadPath);
    }

    private void LoadMoleculeFromPath(string path)
    {
        try
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            var molecule = extension switch
            {
                ".cif" or ".mmcif" => CifReader.Read(path),
                _ => PdbReader.Read(path)
            };

            var sceneObject = _scene.Add(molecule, _renderer.IsInitialized ? _renderer.AspectRatio : ViewportAspectFromPanel());
            _selectedObject = FindViewModel(sceneObject);
            RefreshObjectList();
            ScheduleStartupFit();
            var status = $"Loaded {Path.GetFileName(path)}: {molecule.Atoms.Count} atoms, {molecule.Bonds.Count} bonds";
            var buildTime = File.GetLastWriteTime(typeof(MainWindow).Assembly.Location);
            UpdateStatus($"{status}  ·  build {buildTime:yyyy-MM-dd HH:mm:ss}");
            DebugLog.Write(status);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"load failed: {ex}");
            UpdateStatus($"Failed to load {Path.GetFileName(path)}: {ex.Message}");
        }
    }

    private void ViewportPanel_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        ViewportPanel.CapturePointer(e.Pointer);
        _lastPointer = e.GetCurrentPoint(ViewportPanel).Position;
        var props = e.GetCurrentPoint(ViewportPanel).Properties;
        _isDragging = props.IsLeftButtonPressed;
        _isPanning = props.IsRightButtonPressed;
    }

    private void ViewportPanel_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging && !_isPanning)
        {
            return;
        }

        var current = e.GetCurrentPoint(ViewportPanel).Position;
        var deltaX = (float)(current.X - _lastPointer.X);
        var deltaY = (float)(current.Y - _lastPointer.Y);
        _lastPointer = current;

        if (_isDragging)
        {
            _scene.Camera.Rotate(deltaX, deltaY);
        }
        else if (_isPanning)
        {
            _scene.Camera.Pan(deltaX, deltaY);
        }
    }

    private void ViewportPanel_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        ViewportPanel.ReleasePointerCapture(e.Pointer);
        _isDragging = false;
        _isPanning = false;
    }

    private void ViewportPanel_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(ViewportPanel).Properties.MouseWheelDelta;
        _scene.Camera.Zoom(delta / 120f);
    }

    private void ViewportPanel_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => FitViewport();

    private void ResetViewButton_Click(object sender, RoutedEventArgs e) => _scene.Camera.Reset();

    private void FitViewButton_Click(object sender, RoutedEventArgs e) => FitViewport();

    private void FitViewport() =>
        _scene.FitToAll(_renderer.IsInitialized ? _renderer.AspectRatio : ViewportAspectFromPanel());

    private float ViewportAspectFromPanel()
    {
        var width = ViewportPanel.ActualWidth;
        var height = ViewportPanel.ActualHeight;
        return height > 0 ? (float)(width / height) : 1.333f;
    }

    private async void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.List,
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add(".pdb");
        picker.FileTypeFilter.Add(".cif");
        picker.FileTypeFilter.Add(".mmcif");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            var extension = Path.GetExtension(file.Path).ToLowerInvariant();
            var molecule = extension switch
            {
                ".cif" or ".mmcif" => CifReader.Read(file.Path),
                _ => PdbReader.Read(file.Path)
            };

            var sceneObject = _scene.Add(molecule, _renderer.IsInitialized ? _renderer.AspectRatio : ViewportAspectFromPanel());
            _selectedObject = FindViewModel(sceneObject);
            RefreshObjectList();
            ScheduleStartupFit();
            UpdateStatus($"Loaded {file.Name}: {molecule.Atoms.Count} atoms, {molecule.Bonds.Count} bonds");
        }
        catch (Exception ex)
        {
            UpdateStatus($"Failed to load {file.Name}: {ex.Message}");
        }
    }

    private void RepresentationToggle_Click(object sender, RoutedEventArgs e)
    {
        var target = _selectedObject?.SceneObject ?? _scene.Objects.LastOrDefault()?.SceneObject;
        if (target is null)
        {
            return;
        }

        var flags = RepresentationFlags.None;
        if (SpheresToggle.IsChecked == true)
        {
            flags |= RepresentationFlags.Spheres;
        }

        if (SticksToggle.IsChecked == true)
        {
            flags |= RepresentationFlags.Sticks;
        }

        if (LinesToggle.IsChecked == true)
        {
            flags |= RepresentationFlags.Lines;
        }

        target.EnabledRepresentations = flags == RepresentationFlags.None
            ? RepresentationFlags.Spheres
            : flags;
        _scene.NotifyChanged();
    }

    internal void OnObjectVisibilityChanged() => _scene.NotifyChanged();

    private void ObjectList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedObject = ObjectList.SelectedItem as SceneObjectViewModel;
        if (_selectedObject is null)
        {
            return;
        }

        SpheresToggle.IsChecked = _selectedObject.SceneObject.EnabledRepresentations.HasFlag(RepresentationFlags.Spheres);
        SticksToggle.IsChecked = _selectedObject.SceneObject.EnabledRepresentations.HasFlag(RepresentationFlags.Sticks);
        LinesToggle.IsChecked = _selectedObject.SceneObject.EnabledRepresentations.HasFlag(RepresentationFlags.Lines);
    }

    private void RefreshObjectList()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var selectedName = _selectedObject?.Name;
            ObjectList.ItemsSource = _scene.Objects
                .Select(v => new SceneObjectViewModel(v.SceneObject, this))
                .ToList();

            if (selectedName is not null)
            {
                ObjectList.SelectedItem = ObjectList.Items
                    .Cast<SceneObjectViewModel>()
                    .FirstOrDefault(item => item.Name == selectedName);
            }
        });
    }

    private SceneObjectViewModel? FindViewModel(SceneObject sceneObject) =>
        ObjectList.Items?.Cast<SceneObjectViewModel>().FirstOrDefault(item => item.SceneObject == sceneObject);

    private void UpdateStatus(string message) => StatusText.Text = message;
}

internal sealed class SceneObjectViewModel
{
    private readonly MainWindow _window;

    public SceneObjectViewModel(SceneObject sceneObject, MainWindow window)
    {
        SceneObject = sceneObject;
        _window = window;
    }

    public SceneObject SceneObject { get; }
    public string Name => SceneObject.Name;

    public bool IsVisible
    {
        get => SceneObject.IsVisible;
        set
        {
            SceneObject.IsVisible = value;
            _window.OnObjectVisibilityChanged();
        }
    }

    public override string ToString() => Name;
}
