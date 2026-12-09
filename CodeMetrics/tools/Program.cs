using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CodeMetrics;
using System.Text.Json;
using System.Xml.Linq;

if (args.Length != 2)
    throw new ArgumentException("Usage: GenerateMetrics <repository-root> <output.csv>");

string root = Path.GetFullPath(args[0]);
string packageRoot = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
string FindPackageDirectory(string name, string pattern) => Directory.GetDirectories(Path.Combine(packageRoot, name), pattern)
    .OrderByDescending(path => Version.Parse(Path.GetFileName(path))).First();
string referenceDirectory = Path.Combine(FindPackageDirectory("microsoft.netcore.app.ref", "9.*"), "ref", "net9.0");
var frameworkAssemblies = Directory.GetFiles(referenceDirectory, "*.dll");
var frameworkNames = frameworkAssemblies.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp13,
    preprocessorSymbols: new[] { "DEBUG", "TRACE", "NET", "NET9_0", "NETCOREAPP" });
var compilationOptions = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
var rows = new List<string[]>();

IEnumerable<MetadataReference> PackageReferences(string projectDirectory)
{
    string assetsPath = Path.Combine(projectDirectory, "obj", "project.assets.json");
    if (!File.Exists(assetsPath))
        throw new FileNotFoundException($"Run dotnet restore for {projectDirectory} before generating metrics.", assetsPath);

    using var assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
    var libraries = assets.RootElement.GetProperty("libraries");
    var packageFolders = assets.RootElement.GetProperty("packageFolders").EnumerateObject()
        .Select(folder => folder.Name).ToArray();
    var packages = assets.RootElement.GetProperty("targets").GetProperty("net9.0");
    foreach (var package in packages.EnumerateObject())
    {
        var library = libraries.GetProperty(package.Name);
        if (library.GetProperty("type").GetString() != "package" ||
            !package.Value.TryGetProperty("compile", out var assemblies))
            continue;

        foreach (var assembly in assemblies.EnumerateObject())
        {
            if (!assembly.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                frameworkNames.Contains(Path.GetFileName(assembly.Name)))
                continue;

            string relativePath = Path.Combine(library.GetProperty("path").GetString()!, assembly.Name);
            string path = packageFolders.Select(folder => Path.Combine(folder, relativePath)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException($"Restore the package containing {relativePath}.");
            yield return MetadataReference.CreateFromFile(path);
        }
    }
}

CSharpCompilation LoadProject(string name, params MetadataReference[] projectReferences)
{
    string projectDirectory = Path.Combine(root, name);
    var project = XDocument.Load(Path.Combine(projectDirectory, name + ".csproj"));
    var linkedSources = project.Descendants("Compile").Where(item => item.Attribute("Link") != null)
        .Select(item => Path.GetFullPath(Path.Combine(projectDirectory, item.Attribute("Include")!.Value)));
    var sources = Directory.EnumerateFiles(projectDirectory, "*.cs", SearchOption.AllDirectories)
        .Where(path => !Path.GetRelativePath(projectDirectory, path).Split(Path.DirectorySeparatorChar)
            .Any(part => part is "bin" or "obj"))
        .Concat(linkedSources)
        .Distinct(StringComparer.Ordinal)
        .OrderBy(path => path, StringComparer.Ordinal)
        .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), parseOptions, path));
    var references = frameworkAssemblies.Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .Concat(PackageReferences(projectDirectory)).Concat(projectReferences);
    var compilation = CSharpCompilation.Create(name, sources, references, compilationOptions.WithOutputKind(name == "terraria" ? OutputKind.WindowsApplication : OutputKind.DynamicallyLinkedLibrary));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length > 0)
        throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Select(d => d.ToString())));
    return compilation;
}

void Collect(CodeAnalysisMetricData data, string project)
{
    ISymbol symbol = data.Symbol;
    if (symbol is INamedTypeSymbol || (symbol.ContainingType != null && symbol is not INamespaceSymbol))
    {
        bool isType = symbol is INamedTypeSymbol;
        var type = isType ? (INamedTypeSymbol)symbol : symbol.ContainingType;
        string ns = type.ContainingNamespace.IsGlobalNamespace ? "<global namespace>" : type.ContainingNamespace.ToDisplayString();
        string member = isType ? "" : symbol is IMethodSymbol method && method.MethodKind is MethodKind.Constructor or MethodKind.StaticConstructor
            ? type.Name : symbol.Name;
        rows.Add(new[] { isType ? "Type" : "Member", project, ns, type.Name, member,
            data.MaintainabilityIndex.ToString(), data.CyclomaticComplexity.ToString(),
            (data.DepthOfInheritance ?? 0).ToString(), data.CoupledNamedTypes.Count.ToString(),
            data.SourceLines.ToString(), data.ExecutableLines.ToString() });
    }
    foreach (var child in data.Children) Collect(child, project);
}

var library = LoadProject("MonoGameLibrary");
Collect(await CodeAnalysisMetricData.ComputeAsync(new CodeMetricsAnalysisContext(library, CancellationToken.None)), "MonoGameLibrary");
var game = LoadProject("terraria", library.ToMetadataReference());
Collect(await CodeAnalysisMetricData.ComputeAsync(new CodeMetricsAnalysisContext(game, CancellationToken.None)), "terraria");

string Escape(string value) => value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
    ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
using var output = new StreamWriter(args[1], false, new System.Text.UTF8Encoding(false));
output.WriteLine("Scope,Project,Namespace,Type,Member,Maintainability Index,Cyclomatic Complexity,Depth of Inheritance,Class Coupling,Lines of Source code,Lines of Executable code");
foreach (var row in rows) output.WriteLine(string.Join(",", row.Select(Escape)));
Console.WriteLine($"Wrote {rows.Count} metric rows to {args[1]}.");
