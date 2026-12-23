# Ralli

Turn the fabric scraps you already have into a patchwork quilt you can really cut and sew.

**[Try it in your browser](https://ayazai.github.io/ralli/)**. The first visit takes a moment to load.

![Ralli on a computer and at phone size: scraps, quilt, cutting layouts and a sewing step](docs/screens.jpg)

Ralli is named after the patchwork quilts made in Sindh, Pakistan. You list your leftover cloth, choose a pattern, and the app decides which scrap each patch comes from. A plan is only shown as complete when every patch, seam allowance included, fits on a real scrap.

- **Scraps**: name, size, colour and print of each piece of cloth.
- **Quilt**: five patterns, your choice of size, and "Biggest my scraps can fill". Tap a patch to swap its cloth.
- **Cut**: a layout for each scrap, in straight strips you can cut with a ruler.
- **Sew**: one step at a time, with your place saved.

Built with C#, XAML and [Uno Platform](https://platform.uno) 7 from one codebase. Tested so far in Chromium (WebAssembly). On Linux desktop it has only been opened. Windows and macOS use the same desktop target but have not been tested.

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
