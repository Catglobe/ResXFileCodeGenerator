using System.Collections.Immutable;
using Microsoft.CodeAnalysis.CSharp;

namespace Catglobe.ResXFileCodeGenerator.Tests.GithubIssues.Issue7;

/// <summary>
/// Regression test for https://github.com/Catglobe/ResXFileCodeGenerator/issues/7.
/// With ResourceManager mode ([ResxSettings] + UseResManager=false) the generated
/// typeof(...) must reference the declared partial class, not the resx file name.
/// </summary>
public class GeneratorTests
{
	private const string UserSource = """
using Catglobe.ResXFileCodeGenerator;

namespace MyNamespace;

[ResxSettings]
public partial class TimesetTypeResources
{
}
""";

	private const string ResxXml = """
<?xml version="1.0" encoding="utf-8"?>
<root>
  <data name="Hello" xml:space="preserve">
    <value>Hello</value>
  </data>
</root>
""";

	[Fact]
	public void ClassSpec_WithUseResManagerFalse_UsesDeclaredClassForResourceManagerAssembly()
	{
		var compilation = CSharpCompilation.Create(
			assemblyName: "Issue7TestAssembly",
			syntaxTrees: [CSharpSyntaxTree.ParseText(UserSource, path: "/Project/MyNamespace/TimesetEnumerations.cs")],
			references: CreateReferences(),
			options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

		GeneratorDriver driver = CSharpGeneratorDriver.Create(
			generators: [new SourceGenerator().AsSourceGenerator()],
			additionalTexts: [new AdditionalTextStub("/Project/MyNamespace/TimesetEnumerations.resx", ResxXml)],
			parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
			optionsProvider: new TestAnalyzerConfigOptionsProvider());

		driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);

		diagnostics.ShouldBeEmpty();

		var runResult = driver.GetRunResult();
		var generated = runResult.Results
			.SelectMany(x => x.GeneratedSources)
			.Single(x => x.HintName.EndsWith("TimesetEnumerations.g.cs", StringComparison.Ordinal));
		var generatedSource = generated.SourceText.ToString();

		generatedSource.ShouldContain("typeof(global::MyNamespace.TimesetTypeResources).Assembly");
		generatedSource.ShouldNotContain("typeof(TimesetEnumerations)");

		outputCompilation.GetDiagnostics()
			.Where(x => x.Severity == DiagnosticSeverity.Error)
			.ShouldBeEmpty();
	}

	private static ImmutableArray<MetadataReference> CreateReferences()
	{
		var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Select(path => MetadataReference.CreateFromFile(path))
			.ToImmutableArray<MetadataReference>();

		return trustedAssemblies.Add(
			MetadataReference.CreateFromFile(typeof(ResxSettingsAttribute).Assembly.Location));
	}

	private sealed class TestAnalyzerConfigOptionsProvider : AnalyzerConfigOptionsProvider
	{
		private static readonly AnalyzerConfigOptions s_fileOptions = new TestAnalyzerConfigOptions(new Dictionary<string, string>());

		public override AnalyzerConfigOptions GlobalOptions { get; } = new TestAnalyzerConfigOptions(new Dictionary<string, string>
		{
			["build_property.MSBuildProjectFullPath"] = "/Project/Project.csproj",
			["build_property.MSBuildProjectName"] = "Project",
			["build_property.RootNamespace"] = "MyNamespace",
			["build_property.ResXFileCodeGenerator_UseResManager"] = "false",
		});

		public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => s_fileOptions;

		public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => s_fileOptions;
	}

	private sealed class TestAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
	{
		public override bool TryGetValue(string key, [NotNullWhen(true)] out string value)
		{
			if (values.TryGetValue(key, out var result))
			{
				value = result;
				return true;
			}

			value = null!;
			return false;
		}
	}
}
