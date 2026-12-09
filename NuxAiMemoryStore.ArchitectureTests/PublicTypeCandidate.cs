using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NuxAiMemoryStore.ArchitectureTests
{
    internal sealed class PublicTypeCandidate(
        TypeDeclarationSyntax declaration,
        INamedTypeSymbol symbol)
    {
        internal TypeDeclarationSyntax Declaration { get; } = declaration;

        internal INamedTypeSymbol Symbol { get; } = symbol;
    }
}
