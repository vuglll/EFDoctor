using Microsoft.CodeAnalysis;

namespace Workspace.Net11.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class ContextFactoryGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterPostInitializationOutput(static output => output.AddSource(
            "GeneratedContextFactory.g.cs",
            """
            namespace Workspace.Net11;

            internal static class GeneratedContextFactory
            {
                public static ShopContext Create() => new();
            }
            """));
}
