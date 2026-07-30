using System.Linq;
using NUnit.Framework;
using Production.Core;

namespace Production.Tests
{
    [TestFixture]
    public sealed class CatalogTests
    {
        private static bool HasError(CatalogBuildResult result, CatalogErrorCode code) =>
            result.Errors.Any(e => e.Code == code);

        private static bool HasWarning(CatalogBuildResult result, CatalogErrorCode code) =>
            result.Warnings.Any(e => e.Code == code);

        [Test]
        public void DuplicateResourceId_IsRejected()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Basic("wood") },
                new RecipeDefinition[0]);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(HasError(result, CatalogErrorCode.DuplicateResourceId));
        }

        [Test]
        public void RecipeProducingBasicResource_IsRejected()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Basic("stone") },
                new[] { TestData.Recipe("bad", "wood", 1, 1f, ("stone", 1)) });

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(HasError(result, CatalogErrorCode.RecipeForBasicResource));
        }

        [Test]
        public void RecipeWithUnknownInput_IsRejected()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("plank") },
                new[] { TestData.Recipe("bad", "plank", 1, 1f, ("ghost", 1)) });

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(HasError(result, CatalogErrorCode.UnknownRecipeInput));
        }

        [Test]
        public void NonPositiveOutputAmount_IsRejected()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("plank") },
                new[] { TestData.Recipe("bad", "plank", 0, 1f, ("wood", 1)) });

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(HasError(result, CatalogErrorCode.NonPositiveOutputAmount));
        }

        [Test]
        public void RecipeConsumingItsOwnOutput_IsRejected()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("plank") },
                new[] { TestData.Recipe("bad", "plank", 1, 1f, ("wood", 1), ("plank", 1)) });

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(HasError(result, CatalogErrorCode.RecipeConsumesOwnOutput));
        }

        [Test]
        public void TwoRecipesForSameOutput_AreRejected()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("plank") },
                new[]
                {
                    TestData.Recipe("a", "plank", 1, 1f, ("wood", 1)),
                    TestData.Recipe("b", "plank", 2, 1f, ("wood", 2))
                });

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(HasError(result, CatalogErrorCode.DuplicateRecipeForOutput));
        }

        [Test]
        public void CraftableWithoutRecipe_IsWarningNotError()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("gizmo") },
                new RecipeDefinition[0]);

            Assert.IsTrue(result.IsValid, "каталог остаётся рабочим, проблема всплывёт при планировании");
            Assert.IsTrue(HasWarning(result, CatalogErrorCode.CraftableWithoutRecipe));
        }

        [Test]
        public void CyclicRecipes_AreReportedAsWarningAtLoadTime()
        {
            var result = ProductionCatalog.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("alpha"), TestData.Craftable("beta") },
                new[]
                {
                    TestData.Recipe("alpha_from_beta", "alpha", 1, 1f, ("beta", 1)),
                    TestData.Recipe("beta_from_alpha", "beta", 1, 1f, ("alpha", 1))
                });

            Assert.IsTrue(result.IsValid);
            Assert.IsTrue(HasWarning(result, CatalogErrorCode.CyclicDependency));

            var cycle = CatalogValidator.FindFirstCycle(result.Catalog);
            CollectionAssert.IsNotEmpty(cycle);
        }

        [Test]
        public void AcyclicCatalog_ProducesNoCycleWarnings()
        {
            var catalog = TestData.ChainCatalog();

            CollectionAssert.IsEmpty(CatalogValidator.FindFirstCycle(catalog));
        }

        [Test]
        public void ResourceOrder_FollowsDeclarationOrder()
        {
            var catalog = TestData.ChainCatalog();

            CollectionAssert.AreEqual(
                new[] { "wood", "ore", "plank", "charcoal", "ingot", "nails", "box" },
                catalog.Resources.Select(r => r.Id.Value).ToArray());
        }
    }
}
