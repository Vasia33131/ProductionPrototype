using System.Collections.Generic;
using System.Linq;

namespace Production.Core
{
    /// <summary>
    /// Статическая проверка графа рецептов, не зависящая от инвентаря и конкретного запроса.
    /// Позволяет сообщить о циклах сразу при загрузке данных, не дожидаясь попытки планирования.
    /// </summary>
    public static class CatalogValidator
    {
        private enum VisitState
        {
            NotVisited = 0,
            InProgress = 1,
            Done = 2
        }

        /// <summary>
        /// Обход графа «ресурс -> входы его рецепта» в глубину с трёхцветной пометкой.
        /// Повторная встреча вершины со статусом InProgress означает ребро назад, то есть цикл.
        /// </summary>
        public static IReadOnlyList<CatalogError> FindCycleWarnings(ProductionCatalog catalog)
        {
            var warnings = new List<CatalogError>();
            if (catalog == null)
            {
                return warnings;
            }

            var state = new Dictionary<ResourceId, VisitState>();
            var path = new List<ResourceId>();
            var reported = new HashSet<ResourceId>();

            foreach (var resource in catalog.Resources)
            {
                Visit(catalog, resource.Id, state, path, reported, warnings);
            }

            return warnings;
        }

        /// <summary>Возвращает цикл в виде пути ресурсов, либо пустой список, если циклов нет.</summary>
        public static IReadOnlyList<ResourceId> FindFirstCycle(ProductionCatalog catalog)
        {
            var state = new Dictionary<ResourceId, VisitState>();
            var path = new List<ResourceId>();
            var reported = new HashSet<ResourceId>();
            var warnings = new List<CatalogError>();

            if (catalog == null)
            {
                return new List<ResourceId>();
            }

            foreach (var resource in catalog.Resources)
            {
                var cycle = Visit(catalog, resource.Id, state, path, reported, warnings);
                if (cycle != null)
                {
                    return cycle;
                }
            }

            return new List<ResourceId>();
        }

        private static List<ResourceId> Visit(
            ProductionCatalog catalog,
            ResourceId resource,
            Dictionary<ResourceId, VisitState> state,
            List<ResourceId> path,
            HashSet<ResourceId> reported,
            List<CatalogError> warnings)
        {
            if (state.TryGetValue(resource, out var current))
            {
                if (current == VisitState.Done)
                {
                    return null;
                }

                if (current == VisitState.InProgress)
                {
                    var start = path.IndexOf(resource);
                    var cycle = path.GetRange(start, path.Count - start);
                    cycle.Add(resource);

                    if (reported.Add(resource))
                    {
                        var names = string.Join(" -> ", cycle.Select(catalog.DisplayNameOf));
                        warnings.Add(new CatalogError(CatalogErrorCode.CyclicDependency,
                            $"Циклическая зависимость рецептов: {names}."));
                    }

                    return cycle;
                }
            }

            if (!catalog.TryGetRecipeFor(resource, out var recipe))
            {
                state[resource] = VisitState.Done;
                return null;
            }

            state[resource] = VisitState.InProgress;
            path.Add(resource);

            foreach (var input in recipe.Inputs)
            {
                var cycle = Visit(catalog, input.Resource, state, path, reported, warnings);
                if (cycle != null)
                {
                    path.RemoveAt(path.Count - 1);
                    state[resource] = VisitState.Done;
                    return cycle;
                }
            }

            path.RemoveAt(path.Count - 1);
            state[resource] = VisitState.Done;
            return null;
        }
    }
}
