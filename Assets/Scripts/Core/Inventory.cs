using System;
using System.Collections.Generic;

namespace Production.Core
{
    /// <summary>
    /// Единственный владелец текущих количеств ресурсов.
    /// UI только читает состояние и присылает команды, собственной копии не держит.
    /// </summary>
    public sealed class Inventory
    {
        private readonly Dictionary<ResourceId, int> _amounts = new Dictionary<ResourceId, int>();
        private readonly ProductionCatalog _catalog;

        public Inventory(ProductionCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        /// <summary>
        /// Увеличивается при каждом изменении. План запоминает версию,
        /// по которой затем определяется, не устарел ли он.
        /// </summary>
        public int Version { get; private set; }

        /// <summary>Во время выполнения плана ручные правки запрещены.</summary>
        public bool IsLocked { get; private set; }

        public event Action Changed;

        public int Get(ResourceId resource) => _amounts.TryGetValue(resource, out var amount) ? amount : 0;

        public InventorySnapshot CreateSnapshot() => new InventorySnapshot(_amounts, Version);

        public InventoryOperationResult AddBasic(ResourceId resource, int amount)
        {
            var check = ValidateManualChange(resource, amount);
            if (!check.Success)
            {
                return check;
            }

            ApplyChange(resource, amount);
            return InventoryOperationResult.Ok;
        }

        public InventoryOperationResult RemoveBasic(ResourceId resource, int amount)
        {
            var check = ValidateManualChange(resource, amount);
            if (!check.Success)
            {
                return check;
            }

            if (Get(resource) < amount)
            {
                return InventoryOperationResult.Fail(InventoryOperationStatus.NotEnough,
                    $"Нельзя списать {amount} «{_catalog.DisplayNameOf(resource)}»: в наличии {Get(resource)}.");
            }

            ApplyChange(resource, -amount);
            return InventoryOperationResult.Ok;
        }

        private InventoryOperationResult ValidateManualChange(ResourceId resource, int amount)
        {
            if (IsLocked)
            {
                return InventoryOperationResult.Fail(InventoryOperationStatus.Locked,
                    "Инвентарь заблокирован: идёт выполнение плана.");
            }

            if (amount <= 0)
            {
                return InventoryOperationResult.Fail(InventoryOperationStatus.InvalidAmount,
                    "Количество должно быть больше нуля.");
            }

            if (!_catalog.TryGetResource(resource, out var definition))
            {
                return InventoryOperationResult.Fail(InventoryOperationStatus.UnknownResource,
                    $"Ресурс «{resource}» отсутствует в каталоге.");
            }

            if (definition.Kind != ResourceKind.Basic)
            {
                return InventoryOperationResult.Fail(InventoryOperationStatus.NotBasicResource,
                    $"«{definition.DisplayName}» — производимый ресурс, вручную он не добавляется.");
            }

            return InventoryOperationResult.Ok;
        }

        /// <summary>
        /// Списание входов операции. Выполняется атомарно: либо хватает всего, либо не меняется ничего.
        /// Доступно только исполнителю плана внутри сборки.
        /// </summary>
        internal bool TryConsume(IReadOnlyList<ResourceAmount> inputs)
        {
            foreach (var input in inputs)
            {
                if (Get(input.Resource) < input.Amount)
                {
                    return false;
                }
            }

            foreach (var input in inputs)
            {
                ApplyChangeSilently(input.Resource, -input.Amount);
            }

            Version++;
            Changed?.Invoke();
            return true;
        }

        internal void Produce(ResourceId resource, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            ApplyChange(resource, amount);
        }

        internal void SetLocked(bool locked)
        {
            if (IsLocked == locked)
            {
                return;
            }

            IsLocked = locked;
            Changed?.Invoke();
        }

        private void ApplyChange(ResourceId resource, int delta)
        {
            ApplyChangeSilently(resource, delta);
            Version++;
            Changed?.Invoke();
        }

        private void ApplyChangeSilently(ResourceId resource, int delta)
        {
            var value = Get(resource) + delta;
            if (value < 0)
            {
                throw new InvalidOperationException(
                    $"Внутренняя ошибка: количество «{resource}» стало отрицательным ({value}).");
            }

            if (value == 0)
            {
                _amounts.Remove(resource);
            }
            else
            {
                _amounts[resource] = value;
            }
        }
    }
}
