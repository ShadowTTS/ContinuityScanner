# ContinuityScanner

ContinuityScanner is a .NET solution for analyzing codebases, mining Git history, building knowledge graphs, and generating architectural/intelligence insights across source files and documentation.

## What It Does

- **Static & Polyglot Analysis**: Analyzes C# solutions/projects via Roslyn (`RoslynAnalyzer`) and general multi-language repositories (`PolyglotAnalyzer`).
- **Git History Mining**: Enriches file metrics with commit metadata using `LibGit2Sharp` (`GitService`).
- **Pattern & Causal Insights**: Detects structural patterns and generates causal insights (`PatternEngine`, `CausalEngine`, `Oracle`).
- **Local AI Integration**: Connects to a local Ollama instance (`OllamaService`) with an automatic offline fallback (`MockIntelligenceService`).
- **Scan History & Caching**: Stores scan snapshots locally under `.continuity/history/` (`HistoryService`).
- **Reporting & Visualization**: Exports knowledge graphs (`GraphExporter`), generates PDF reports (`QuestPDF`), extracts text from PDFs (`PdfPig`), and visualizes results in the WPF desktop app (`GraphWindow`, `IntelligenceReportWindow`).

## Architecture & Stack

- **Language / Runtime**: C# on .NET 9 (`net9.0`, `net9.0-windows` for WPF)
- **Solution**: `ContinuityScanner.sln`
  - **`Continuity.Core`** (`net9.0` class library): Core analysis engine, Roslyn/polyglot analyzers, Git integration, knowledge graph & schema models, pattern/causal engines, local AI services, history persistence, and report/graph exporters.
  - **`Continuity.CLI`** (`net9.0` console app): Headless polyglot scanner and documentation ingestor that runs against a target directory or repository root.
  - **`ContinuityScanner`** (`net9.0-windows` WPF desktop app): Interactive GUI featuring main scan dashboard (`MainWindow`), graph visualization (`GraphWindow`), and intelligence report view (`IntelligenceReportWindow`).
- **Key NuGet Packages**:
  - `Microsoft.CodeAnalysis.CSharp.Workspaces` & `Microsoft.CodeAnalysis.Workspaces.MSBuild` (`4.11.0`)
  - `Microsoft.Build.Locator` (`1.7.8`)
  - `LibGit2Sharp` (`0.31.0`)
  - `PdfPig` (`0.1.13`)
  - `QuestPDF` (`2024.12.1`)

## Prerequisites

- .NET 9 SDK (`net9.0` / `net9.0-windows` for the WPF app)
- Windows (required to build and run the `ContinuityScanner` WPF project)
- Optional: [Ollama](https://ollama.com/) running locally for live AI-powered insights (falls back to mock service if offline)

## Build & Run

### Build the entire solution

```powershell
dotnet build ContinuityScanner.sln
```

For a Release build:

```powershell
dotnet build ContinuityScanner.sln -c Release
```

### Run the CLI

```powershell
# Scan a target directory or repository
dotnet run --project Continuity.CLI -- "<path-to-repo>"

# Or scan the current working directory (auto-detects repo root if run from bin/)
dotnet run --project Continuity.CLI
```

### Run the WPF Desktop App

```powershell
dotnet run --project ContinuityScanner
```
