# MolCs

Native C# molecular viewer inspired by [PyMOL](https://github.com/schrodinger/pymol-open-source) architecture. WinUI 3 desktop shell with Direct3D 11 rendering (DirectX on Windows).

## Features (MVP)

- Load **PDB** and **mmCIF** structures
- Representations: **spheres**, **sticks**, **lines**
- Orbit / pan / zoom camera
- Object list with visibility toggles
- CPK element coloring
- Fit-to-molecule on load

## Requirements

- Windows 10 1809+ (x64)
- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Windows App SDK 1.7 runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) (usually installed with Visual Studio 2022)

## Build

```powershell
dotnet build MolCs.sln -c Release
dotnet test MolCs.sln -c Release
```

## Run

```powershell
dotnet run --project src/MolCs.App/MolCs.App.csproj -c Release
```

## Project layout

| Project | Role |
|---------|------|
| `MolCs.Core` | Atoms, bonds, molecules, colors |
| `MolCs.Formats` | PDB / mmCIF readers |
| `MolCs.Representations` | Mesh builders for sticks, spheres, lines |
| `MolCs.Graphics` | D3D11 renderer |
| `MolCs.Scene` | Camera and scene graph |
| `MolCs.App` | WinUI 3 application |

## Controls

| Input | Action |
|-------|--------|
| Left drag | Rotate |
| Right drag | Pan |
| Mouse wheel | Zoom |
| Double-click viewport | Fit all |
| Toolbar | Open file, toggle reps, reset/fit view |

## Attribution

Design and data-model concepts are inspired by PyMOL open-source. This is a clean-room C# implementation.

## License

See [LICENSE](LICENSE).
