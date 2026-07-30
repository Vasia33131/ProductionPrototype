using System;
using System.Collections.Generic;

namespace Production.Core
{
    /// <summary>
    /// Явный результат сборки каталога: либо готовый каталог, либо список причин отказа.
    /// Исключения не используются — некорректные данные это ожидаемая ситуация, а не сбой.
    /// </summary>
    public sealed class CatalogBuildResult
    {
        private static readonly CatalogError[] Empty = Array.Empty<CatalogError>();

        private CatalogBuildResult(
            ProductionCatalog catalog,
            IReadOnlyList<CatalogError> errors,
            IReadOnlyList<CatalogError> warnings)
        {
            Catalog = catalog;
            Errors = errors ?? Empty;
            Warnings = warnings ?? Empty;
        }

        public bool IsValid => Catalog != null;

        public ProductionCatalog Catalog { get; }

        public IReadOnlyList<CatalogError> Errors { get; }

        public IReadOnlyList<CatalogError> Warnings { get; }

        public static CatalogBuildResult Succeeded(ProductionCatalog catalog, IReadOnlyList<CatalogError> warnings) =>
            new CatalogBuildResult(catalog, Empty, warnings);

        public static CatalogBuildResult Failed(IReadOnlyList<CatalogError> errors, IReadOnlyList<CatalogError> warnings) =>
            new CatalogBuildResult(null, errors, warnings);
    }
}
