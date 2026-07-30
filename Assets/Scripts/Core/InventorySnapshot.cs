using System.Collections.Generic;

namespace Production.Core
{
    /// <summary>
    /// Неизменяемый срез инвентаря. Планировщик работает только со снимком,
    /// поэтому расчёт физически не может изменить фактическое состояние.
    /// </summary>
    public sealed class InventorySnapshot
    {
        private readonly Dictionary<ResourceId, int> _amounts;

        public InventorySnapshot(IReadOnlyDictionary<ResourceId, int> amounts, int version)
        {
            _amounts = new Dictionary<ResourceId, int>();
            if (amounts != null)
            {
                foreach (var pair in amounts)
                {
                    if (pair.Value != 0)
                    {
                        _amounts[pair.Key] = pair.Value;
                    }
                }
            }

            Version = version;
        }

        /// <summary>Версия инвентаря на момент снятия среза. Используется для проверки актуальности плана.</summary>
        public int Version { get; }

        public int Get(ResourceId resource) => _amounts.TryGetValue(resource, out var amount) ? amount : 0;

        public IReadOnlyDictionary<ResourceId, int> Amounts => _amounts;

        /// <summary>Изменяемая копия для локальных расчётов планировщика и симулятора.</summary>
        public Dictionary<ResourceId, int> ToMutableCopy() => new Dictionary<ResourceId, int>(_amounts);
    }
}
