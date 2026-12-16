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

	private const string NestedUserSource = """
using Catglobe.ResXFileCodeGenerator;

namespace MyNamespace;

public partial class Outer
{
    [ResxSettings]
    public partial class Inner
    {
    }
}
""";

	private const string MultipleTypesUserSource = """
using Catglobe.ResXFileCodeGenerator;

namespace MyNamespace;

public class FirstType
{
}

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
		var (generatedSource, outputCompilation) = Run(UserSource);

		generatedSource.ShouldContain("typeof(global::MyNamespace.TimesetTypeResources).Assembly");
		generatedSource.ShouldNotContain("typeof(TimesetEnumerations)");
		generatedSource.ShouldContain("new ResourceManager(\"MyNamespace.TimesetEnumerations\", ");

		AssertCompiles(outputCompilation);
	}

	[Fact]
	public void ClassSpec_WithDependentUponConvention_UsesDeclaredClassForResourceManagerBaseName()
	{
		var (generatedSource, outputCompilation) = Run(UserSource, dependentUponConvention: "true");

		generatedSource.ShouldContain("new ResourceManager(\"MyNamespace.TimesetTypeResources\", typeof(global::MyNamespace.TimesetTypeResources).Assembly)");
		generatedSource.ShouldNotContain("MyNamespace.TimesetEnumerations");

		AssertCompiles(outputCompilation);
	}

	[Fact]
	public void ClassSpec_WithDependentUponConvention_AndNestedClass_UsesOutermostTypeName()
	{
		var (generatedSource, outputCompilation) = Run(NestedUserSource, dependentUponConvention: "true");

		generatedSource.ShouldContain("new ResourceManager(\"MyNamespace.Outer\", typeof(global::MyNamespace.Outer.Inner).Assembly)");

		AssertCompiles(outputCompilation);
	}

	[Fact]
	public void ClassSpec_WithDependentUponConvention_UsesFirstTypeInMatchingFile()
	{
		var (generatedSource, outputCompilation) = Run(MultipleTypesUserSource, dependentUponConvention: "true");

		generatedSource.ShouldContain("new ResourceManager(\"MyNamespace.FirstType\", typeof(global::MyNamespace.TimesetTypeResources).Assembly)");

		AssertCompiles(outputCompilation);
	}

	[Fact]
	public void ClassSpec_WithoutDependentUponConvention_KeepsResxFileName()
	{
		var (generatedSource, outputCompilation) = Run(UserSource, dependentUponConvention: "false");

		generatedSource.ShouldContain("new ResourceManager(\"MyNamespace.TimesetEnumerations\", typeof(global::MyNamespace.TimesetTypeResources).Assembly)");

		AssertCompiles(outputCompilation);
	}

	private static (string GeneratedSource, Compilation OutputCompilation) Run(
		string userSource,
		string? dependentUponConvention = null)
	{
		var compilation = CSharpCompilation.Create(
			assemblyName: "Issue7TestAssembly",
			syntaxTrees: [CSharpSyntaxTree.ParseText(userSource, path: "/Project/MyNamespace/TimesetEnumerations.cs")],
			references: CreateReferences(),
			options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

		var globalOptions = new Dictionary<string, string>
		{
			["build_property.MSBuildProjectFullPath"] = "/Project/Project.csproj",
			["build_property.MSBuildProjectName"] = "Project",
			["build_property.ResXFileCodeGenerator_UseResManager"] = "false",
		};
		if (dependentUponConvention is not null)
		{
			globalOptions["build_property.EmbeddedResourceUseDependentUponConvention"] = dependentUponConvention;
		}

		GeneratorDriver driver = CSharpGeneratorDriver.Create(
			generators: [new SourceGenerator().AsSourceGenerator()],
			additionalTexts: [new AdditionalTextStub("/Project/MyNamespace/TimesetEnumerations.resx", ResxXml)],
			parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
			optionsProvider: new TestAnalyzerConfigOptionsProvider(globalOptions));

		driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);
		diagnostics.ShouldBeEmpty();

		var runResult = driver.GetRunResult();
		var generated = runResult.Results
			.SelectMany(x => x.GeneratedSources)
			.Single(x => x.HintName.EndsWith("TimesetEnumerations.g.cs", StringComparison.Ordinal));

		return (generated.SourceText.ToString(), outputCompilation);
	}

	private static void AssertCompiles(Compilation outputCompilation) =>
		outputCompilation.GetDiagnostics()
			.Where(x => x.Severity == DiagnosticSeverity.Error)
			.ShouldBeEmpty();

	private static ImmutableArray<MetadataReference> CreateReferences()
	{
		var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Select(path => MetadataReference.CreateFromFile(path))
			.ToImmutableArray<MetadataReference>();

		return trustedAssemblies.Add(
			MetadataReference.CreateFromFile(typeof(ResxSettingsAttribute).Assembly.Location));
	}

	private sealed class TestAnalyzerConfigOptionsProvider(IReadOnlyDictionary<string, string> globalOptions) : AnalyzerConfigOptionsProvider
	{
		private static readonly AnalyzerConfigOptions s_fileOptions = new TestAnalyzerConfigOptions(new Dictionary<string, string>());

		public override AnalyzerConfigOptions GlobalOptions { get; } = new TestAnalyzerConfigOptions(globalOptions);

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
