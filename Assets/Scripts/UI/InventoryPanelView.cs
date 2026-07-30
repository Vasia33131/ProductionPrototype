using System;
using System.Collections.Generic;
using Production.Core;
using UnityEngine;

namespace Production.UI
{
    /// <summary>
    /// Показывает инвентарь и передаёт команды пользователя наверх.
    /// Собственного состояния количеств не хранит — источником истины остаётся <see cref="Inventory"/>.
    /// </summary>
    public sealed class InventoryPanelView : MonoBehaviour
    {
        [SerializeField] private Transform _content;
        [SerializeField] private ResourceRowView _rowPrefab;

        private readonly List<ResourceRowView> _rows = new List<ResourceRowView>();

        public event Action<ResourceId> AddRequested;

        public event Action<ResourceId> RemoveRequested;

        public void Build(ProductionCatalog catalog)
        {
            foreach (var row in _rows)
            {
                if (row != null)
                {
                    Destroy(row.gameObject);
                }
            }

            _rows.Clear();

            if (_content == null || _rowPrefab == null)
            {
                Debug.LogError("InventoryPanelView: не назначены контейнер строк или префаб.", this);
                return;
            }

            foreach (var definition in catalog.Resources)
            {
                var row = Instantiate(_rowPrefab, _content);
                row.gameObject.name = "ResourceRow_" + definition.Id;
                row.Bind(definition, id => AddRequested?.Invoke(id), id => RemoveRequested?.Invoke(id));
                _rows.Add(row);
            }
        }

        public void Refresh(Inventory inventory)
        {
            foreach (var row in _rows)
            {
                row.SetAmount(inventory.Get(row.Resource));
                row.SetInteractable(!inventory.IsLocked);
            }
        }

#if UNITY_EDITOR
        internal void AssignParts(Transform content, ResourceRowView rowPrefab)
        {
            _content = content;
            _rowPrefab = rowPrefab;
        }
#endif
    }
}
