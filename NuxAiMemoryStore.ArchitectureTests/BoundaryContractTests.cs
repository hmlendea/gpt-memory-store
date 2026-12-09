using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace NuxAiMemoryStore.ArchitectureTests
{
    [TestFixture]
    public sealed class BoundaryContractTests
    {
        [Test]
        public void GivenProductionSources_WhenCheckingLayerNamespaces_ThenEverySourceHasARecognisedRole()
        {
            HashSet<string> recognisedRoles = ["Api", "Composition", "Configuration", "DataAccess", "Logging", "Mcp", "Service"];
            string[] files = [.. ArchitectureTestSources.GetTrees("NuxAiMemoryStore")
                .Select(tree => tree.FilePath)
                .Where(filePath => !string.Equals(ArchitectureTestSources.GetRole(filePath), "Test", StringComparison.Ordinal))];
            string[] violations = [.. files
                .Where(filePath => !recognisedRoles.Contains(ArchitectureTestSources.GetRole(filePath)))
                .Select(filePath => $"{filePath}: production source has no recognised architectural role.")];

            Assert.That(files, Is.Not.Empty);
            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [Test]
        public void GivenApiSources_WhenCheckingPublicTypes_ThenOnlyDocumentedApiContractsAreExposed()
        {
            string[] violations = [.. GetPublicTypes("Api")
                .Where(candidate => !IsDocumentedApiType(candidate.Symbol))
                .Select(candidate => SourceConventionRules.Describe(candidate.Declaration,
                    $"Public API type {candidate.Symbol.Name} is outside the documented boundary."))];

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [Test]
        public void GivenServiceSources_WhenCheckingPublicTypes_ThenPersistenceAndTransportContractsAreAbsent()
        {
            string[] forbiddenSuffixes = ["Controller", "DataObject", "Repository", "Request", "Response"];
            string[] violations = [.. GetPublicTypes("Service")
                .Where(candidate => forbiddenSuffixes.Any(suffix => candidate.Symbol.Name.EndsWith(suffix, StringComparison.Ordinal)))
                .Select(candidate => SourceConventionRules.Describe(candidate.Declaration,
                    $"Public service type {candidate.Symbol.Name} crosses the application boundary."))];

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        [Test]
        public void GivenDataAccessSources_WhenCheckingPublicTypes_ThenPersistenceTypesUseTheDataObjectSuffix()
        {
            string[] violations = [.. GetPublicTypes("DataAccess")
                .Where(candidate => !candidate.Symbol.Name.EndsWith("DataObject", StringComparison.Ordinal))
                .Select(candidate => SourceConventionRules.Describe(candidate.Declaration,
                    $"Persisted type {candidate.Symbol.Name} requires the DataObject suffix."))];

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
        }

        private static IEnumerable<PublicTypeCandidate> GetPublicTypes(string role)
        {
            CSharpCompilation compilation = ArchitectureTestSources.Compilations["NuxAiMemoryStore"];
            foreach (SyntaxTree tree in compilation.SyntaxTrees.Where(tree =>
                string.Equals(ArchitectureTestSources.GetRole(tree.FilePath), role, StringComparison.Ordinal)))
            {
                SemanticModel model = compilation.GetSemanticModel(tree);
                foreach (TypeDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    INamedTypeSymbol? symbol = model.GetDeclaredSymbol(declaration);
                    if (symbol?.DeclaredAccessibility == Accessibility.Public)
                    {
                        yield return new PublicTypeCandidate(declaration, symbol);
                    }
                }
            }
        }

        private static bool IsDocumentedApiType(INamedTypeSymbol symbol)
            => symbol.Name.EndsWith("Controller", StringComparison.Ordinal) ||
                symbol.Name.EndsWith("Request", StringComparison.Ordinal) ||
                symbol.Name.EndsWith("Response", StringComparison.Ordinal);
    }
}
