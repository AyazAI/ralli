# Ralli

Turn the fabric scraps you already have into a patchwork quilt you can really cut and sew.

**[Try it in your browser](https://ayazai.github.io/ralli/)**. The first visit takes a moment to load.

![Ralli finding scraps in a picture and planning the quilt on a computer, and the cutting layouts and a sewing step at phone size](docs/screens.jpg)

Ralli is named after the patchwork quilts made in Sindh, Pakistan. Take a photo of your leftover cloth beside a sheet of paper, or list it by hand, choose a pattern, and the app decides which scrap each patch comes from. A plan is only shown as complete when every patch, seam allowance included, fits on a real scrap.

- **Scraps**: the app finds each piece in your photo, measures the largest clean rectangle you can cut from it, and uses the real cloth in the pictures. The photo stays on your device. You can also type scraps in.
- **Quilt**: five patterns, your choice of size, and "Biggest my scraps can fill". Tap a patch to swap its cloth.
- **Cut**: a layout for each scrap, in straight strips you can cut with a ruler.
- **Sew**: one step at a time, with your place saved.

Built with C#, XAML and [Uno Platform](https://platform.uno) 7 from one codebase. Tested so far in Chromium (WebAssembly) at computer and phone sizes, not yet on a real phone. Finding scraps in a photo has only been tested on computer-drawn pictures, and nobody has sewn from a plan yet. On Linux desktop it has only been opened. Windows and macOS use the same desktop target but have not been tested.

## Run it

You need the .NET 10 SDK and, for the web version, `dotnet workload install wasm-tools`.

```
dotnet run --project Ralli -f net10.0-desktop
dotnet run --project Ralli -f net10.0-browserwasm
dotnet test Ralli.Tests
```

## How the planner works

`Ralli/Core` has no UI code. `CutPacker` lays squares out in strips. `Planner` uses simulated annealing to balance contrast, light and dark, and symmetry, and rejects any choice that cannot be cut. It runs in short slices, so the quilt rearranges itself on screen while it is being planned.

## AI tools used

Claude Code wrote the code, with the Uno Platform documentation MCP as a reference.

The typeface is Bricolage Grotesque, under the SIL Open Font License (`Ralli/Assets/Fonts/OFL.txt`).
