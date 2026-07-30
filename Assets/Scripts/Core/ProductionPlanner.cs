using System;
using System.Collections.Generic;
using System.Linq;

namespace Production.Core
{
    /// <summary>
    /// Строит план производства по каталогу, снимку инвентаря, целевому ресурсу и количеству.
    ///
    /// Работает только со снимком и локальной копией количеств, поэтому фактический инвентарь
    /// во время расчёта не меняется. Никаких зависимостей от Unity: обычный C#-класс.
    /// </summary>
    public sealed class ProductionPlanner
    {
        /// <summary>Ограничение на запрос, чтобы абсурдные числа отсекались понятной ошибкой, а не переполнением.</summary>
        public const int MaxRequestedAmount = 1_000_000;

        /// <summary>Верхняя граница числа операций в плане — защита от комбинаторного взрыва.</summary>
        public const long MaxTotalRuns = 1_000_000;

        private readonly ProductionCatalog _catalog;

        public ProductionPlanner(ProductionCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public PlanResult CreatePlan(InventorySnapshot snapshot, ResourceId target, int amount)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (amount <= 0)
            {
                return PlanResult.Fail(new PlanError(PlanErrorCode.InvalidAmount,
                    "Количество должно быть больше нуля."));
            }

            if (amount > MaxRequestedAmount)
            {
                return PlanResult.Fail(new PlanError(PlanErrorCode.InvalidAmount,
                    $"Количество не должно превышать {MaxRequestedAmount}."));
            }

            if (target.IsEmpty || !_catalog.TryGetResource(target, out var definition))
            {
                return PlanResult.Fail(new PlanError(PlanErrorCode.UnknownResource,
                    $"Ресурс «{target}» отсутствует в каталоге."));
            }

            if (definition.Kind == ResourceKind.Basic)
            {
                return PlanResult.Fail(new PlanError(PlanErrorCode.TargetIsBasic,
                    $"«{definition.DisplayName}» — базовый ресурс, он не производится по рецепту."));
            }

            var context = new PlanningContext(_catalog, snapshot);

            // Запрос означает производство новых единиц цели, поэтому уже лежащий в инвентаре
            // целевой ресурс в счёт запроса не идёт. Промежуточные и базовые ресурсы, наоборот,
            // расходуются из имеющихся запасов — этим занимается рекурсия ниже по дереву.
            var failure = context.Resolve(target, amount, 0, useExistingStock: false);
            if (failure != null)
            {
                return PlanResult.Fail(failure);
            }

            if (context.HasMissing)
            {
                var missing = context.BuildMissingList();
                var text = string.Join(", ", missing.Select(m => $"{_catalog.DisplayNameOf(m.Resource)} x{m.Amount}"));
                return PlanResult.Fail(new PlanError(PlanErrorCode.InsufficientBasicResources,
                    $"Не хватает базовых ресурсов: {text}.", missing));
            }

            // Самопроверка: построенный план проигрывается тем же симулятором, который считает дельту.
            // Так гарантируется, что показанный прогноз совпадёт с фактическим результатом выполнения.
            var simulation = PlanSimulator.Simulate(_catalog, snapshot, context.Steps);
            if (!simulation.Feasible)
            {
                return PlanResult.Fail(new PlanError(PlanErrorCode.PlanVerificationFailed,
                    $"Внутренняя ошибка планирования: на шаге {simulation.FailedStepIndex + 1} не хватает " +
                    $"«{_catalog.DisplayNameOf(simulation.Shortage.Resource)}» x{simulation.Shortage.Amount}."));
            }

            var plan = new ProductionPlan(
                target,
                amount,
                context.Steps,
                simulation.Consumed,
                simulation.Produced,
                snapshot.Version);

            return PlanResult.Ok(plan);
        }

        private sealed class PlanningContext
        {
            private readonly ProductionCatalog _catalog;
            private readonly Dictionary<ResourceId, long> _available;
            private readonly Dictionary<ResourceId, long> _missing = new Dictionary<ResourceId, long>();
            private readonly List<ResourceId> _missingOrder = new List<ResourceId>();
            private readonly List<ResourceId> _path = new List<ResourceId>();
            private readonly HashSet<ResourceId> _onPath = new HashSet<ResourceId>();
            private readonly int _maxDepth;

            private long _runsBudget = MaxTotalRuns;

            public PlanningContext(ProductionCatalog catalog, InventorySnapshot snapshot)
            {
                _catalog = catalog;
                _available = new Dictionary<ResourceId, long>();
                foreach (var pair in snapshot.Amounts)
                {
                    _available[pair.Key] = pair.Value;
                }

                // Без цикла глубина рекурсии не может превысить число различных ресурсов.
                _maxDepth = catalog.Resources.Count + 8;
            }

            public List<PlanStep> Steps { get; } = new List<PlanStep>();

            public bool HasMissing => _missingOrder.Count > 0;

            /// <summary>
            /// Разрешает потребность в ресурсе, дописывая нужные операции в <see cref="Steps"/>.
            /// Возвращает описание ошибки либо null.
            /// </summary>
            public PlanError Resolve(ResourceId resource, long needed, int depth, bool useExistingStock = true)
            {
                if (depth > _maxDepth)
                {
                    return new PlanError(PlanErrorCode.CyclicDependency,
                        $"Превышена допустимая глубина зависимостей при разборе «{_catalog.DisplayNameOf(resource)}».",
                        cyclePath: new List<ResourceId>(_path));
                }

                // 1. Сначала расходуется то, что уже есть, — на любом уровне вложенности.
                if (useExistingStock)
                {
                    var have = GetAvailable(resource);
                    if (have > 0)
                    {
                        var take = Math.Min(have, needed);
                        _available[resource] = have - take;
                        needed -= take;
                    }

                    if (needed == 0)
                    {
                        return null;
                    }
                }

                // 2. Базовый ресурс взять неоткуда — копим дефицит и продолжаем,
                //    чтобы показать пользователю полную нехватку, а не первую попавшуюся.
                if (_catalog.TryGetResource(resource, out var definition) && definition.Kind == ResourceKind.Basic)
                {
                    AddMissing(resource, needed);
                    return null;
                }

                if (!_catalog.TryGetRecipeFor(resource, out var recipe))
                {
                    return new PlanError(PlanErrorCode.MissingRecipe,
                        $"Для ресурса «{_catalog.DisplayNameOf(resource)}» не задан рецепт, " +
                        "поэтому цепочку производства построить нельзя.");
                }

                // 3. Повтор ресурса именно на текущем пути рекурсии — это цикл.
                //    Повтор в соседней ветке циклом не является, это обычное переиспользование.
                if (_onPath.Contains(resource))
                {
                    var start = _path.IndexOf(resource);
                    var cycle = _path.GetRange(start, _path.Count - start);
                    cycle.Add(resource);

                    var text = string.Join(" -> ", cycle.Select(_catalog.DisplayNameOf));
                    return new PlanError(PlanErrorCode.CyclicDependency,
                        $"Обнаружена циклическая зависимость рецептов: {text}.",
                        cyclePath: cycle);
                }

                // 4. Один запуск рецепта даёт OutputAmount единиц, поэтому округление вверх.
                var runs = (needed + recipe.OutputAmount - 1) / recipe.OutputAmount;

                _runsBudget -= runs;
                if (_runsBudget < 0)
                {
                    return new PlanError(PlanErrorCode.InvalidAmount,
                        $"План получается слишком большим: требуется более {MaxTotalRuns} операций.");
                }

                _onPath.Add(resource);
                _path.Add(resource);

                foreach (var input in recipe.Inputs)
                {
                    var error = Resolve(input.Resource, input.Amount * runs, depth + 1);
                    if (error != null)
                    {
                        return error;
                    }
                }

                _path.RemoveAt(_path.Count - 1);
                _onPath.Remove(resource);

                // 5. Шаг добавляется только после разбора всех входов.
                //    Такой обратный порядок сразу даёт корректную последовательность операций.
                Steps.Add(new PlanStep(recipe, (int)runs));

                // 6. Излишек от округления возвращается в оборот и может быть израсходован дальше.
                var surplus = runs * recipe.OutputAmount - needed;
                if (surplus > 0)
                {
                    _available[resource] = GetAvailable(resource) + surplus;
                }

                return null;
            }

            public List<ResourceAmount> BuildMissingList()
            {
                var result = new List<ResourceAmount>(_missingOrder.Count);
                foreach (var resource in _missingOrder)
                {
                    result.Add(new ResourceAmount(resource, (int)Math.Min(_missing[resource], int.MaxValue)));
                }

                return result;
            }

            private long GetAvailable(ResourceId resource) =>
                _available.TryGetValue(resource, out var value) ? value : 0;

            private void AddMissing(ResourceId resource, long amount)
            {
                if (!_missing.ContainsKey(resource))
                {
                    _missing[resource] = 0;
                    _missingOrder.Add(resource);
                }

                _missing[resource] += amount;
            }
        }
    }
}
